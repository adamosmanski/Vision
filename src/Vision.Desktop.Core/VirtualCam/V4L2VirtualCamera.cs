using System.ComponentModel;
using System.Runtime.InteropServices;

using Vision.Desktop.Core.Video;

namespace Vision.Desktop.Core.VirtualCam;

public sealed partial class V4L2VirtualCamera : IVirtualCamera
{
    private const uint CapVideoOutput = 0x00000002;
    private const uint CapReadWrite = 0x00020000;
    private const uint BufferTypeVideoOutput = 2;
    private const uint FieldNone = 1;
    private const uint PixelFormatYuyv = 0x56595559;
    private const nuint IoctlQueryCap = 0x80685600;
    private const nuint IoctlSFmt = 0xC0D05605;
    private const int ORdWr = 0x0002;
    private const int OCloexec = 0x80000;
    private const int Eintr = 4;

    private readonly Lock _sync = new();
    private readonly int _width;
    private readonly int _height;
    private readonly byte[] _yuyv;
    private int _fd;
    private bool _disposed;

    public V4L2VirtualCamera(
        int width = 0,
        int height = 0,
        string? devicePath = null)
    {
        if (width == 0 && height == 0)
            (width, height) = (OutputFormat.Width, OutputFormat.Height);
        if (width <= 0 || height <= 0 || (width & 1) != 0)
            throw new ArgumentException("Virtual camera dimensions must be positive and width must be even.");

        _width = width;
        _height = height;
        _yuyv = new byte[Bgr24ToYuyv.FrameSize(width, height)];
        DevicePath = devicePath ?? V4L2DeviceLocator.FindVirtualCameraDevice();
        _fd = OpenDevice(DevicePath, width, height);
    }

    public string DevicePath { get; }

    public bool IsInUse => false;

    public void Send(byte[] frame)
    {
        lock (_sync)
        {
            if (_disposed) return;

            Bgr24ToYuyv.Convert(frame, _yuyv, _width, _height);
            WriteAll(_yuyv);
        }
    }

    internal static bool SupportsOutput(uint caps) =>
        (caps & CapVideoOutput) != 0 && (caps & CapReadWrite) != 0;

    private static unsafe int OpenDevice(string devicePath, int width, int height)
    {
        if (!File.Exists(devicePath))
            throw new VirtualCameraException(
                VirtualCameraError.MissingDevice,
                $"V4L2 device does not exist: {devicePath}");

        int fd = LibC.open(devicePath, ORdWr | OCloexec);
        if (fd < 0)
        {
            int errno = Marshal.GetLastPInvokeError();
            throw new VirtualCameraException(
                VirtualCameraError.OpenFailed,
                $"{devicePath}: {new Win32Exception(errno).Message}. Check permissions (video group) and that another writer is not using the device.");
        }

        try
        {
            var capability = new V4L2Capability();
            if (LibC.ioctlCap(fd, IoctlQueryCap, ref capability) < 0)
            {
                int errno = Marshal.GetLastPInvokeError();
                throw new VirtualCameraException(
                    VirtualCameraError.UnsupportedDevice,
                    $"{devicePath} is not a V4L2 device: {new Win32Exception(errno).Message}");
            }

            string driver = ReadCString(capability.Driver, 16);
            if (!driver.StartsWith("v4l2 loopback", StringComparison.OrdinalIgnoreCase))
            {
                throw new VirtualCameraException(
                    VirtualCameraError.UnsupportedDevice,
                    $"{devicePath} is not a v4l2loopback device (driver: {driver}).");
            }

            uint caps = capability.DeviceCaps != 0 ? capability.DeviceCaps : capability.Capabilities;
            if (!SupportsOutput(caps))
            {
                throw new VirtualCameraException(
                    VirtualCameraError.UnsupportedDevice,
                    $"{devicePath} does not expose video output/write capabilities.");
            }

            var format = new V4L2Format
            {
                Type = BufferTypeVideoOutput,
                Width = (uint)width,
                Height = (uint)height,
                PixelFormat = PixelFormatYuyv,
                Field = FieldNone,
                BytesPerLine = (uint)(width * 2),
                SizeImage = (uint)(width * height * 2),
            };

            if (LibC.ioctlFormat(fd, IoctlSFmt, ref format) < 0)
            {
                int errno = Marshal.GetLastPInvokeError();
                throw new VirtualCameraException(
                    VirtualCameraError.SetupFailed,
                    $"{devicePath}: couldn't set {width}x{height} YUYV: {new Win32Exception(errno).Message}");
            }

            if (format.Width != (uint)width || format.Height != (uint)height || format.PixelFormat != PixelFormatYuyv)
            {
                throw new VirtualCameraException(
                    VirtualCameraError.SetupFailed,
                    $"{devicePath}: driver adjusted format to {format.Width}x{format.Height} ({Fourcc(format.PixelFormat)}).");
            }

            return fd;
        }
        catch
        {
            LibC.close(fd);
            throw;
        }
    }

    private void WriteAll(byte[] data)
    {
        unsafe
        {
            fixed (byte* pointer = data)
            {
                int offset = 0;
                while (offset < data.Length)
                {
                    nint written = LibC.write(_fd, pointer + offset, (nuint)(data.Length - offset));
                    if (written < 0)
                    {
                        int errno = Marshal.GetLastPInvokeError();
                        if (errno == Eintr) continue;
                        throw new VirtualCameraException(
                            VirtualCameraError.WriteFailed,
                            $"{DevicePath}: V4L2 write failed: {new Win32Exception(errno).Message}");
                    }
                    if (written == 0)
                    {
                        throw new VirtualCameraException(
                            VirtualCameraError.WriteFailed,
                            $"{DevicePath}: V4L2 write returned 0 bytes.");
                    }
                    offset += (int)written;
                }
            }
        }
    }

    private static unsafe string ReadCString(byte* pointer, int maxLength)
    {
        int length = 0;
        while (length < maxLength && pointer[length] != 0)
            length++;
        return Marshal.PtrToStringUTF8((nint)pointer, length) ?? string.Empty;
    }

    private static string Fourcc(uint code) =>
        string.Create(4, code, static (span, value) =>
        {
            span[0] = (char)(value & 0xFF);
            span[1] = (char)((value >> 8) & 0xFF);
            span[2] = (char)((value >> 16) & 0xFF);
            span[3] = (char)((value >> 24) & 0xFF);
        });

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            int fd = _fd;
            _fd = -1;
            if (fd >= 0)
                LibC.close(fd);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct V4L2Capability
    {
        public fixed byte Driver[16];
        public fixed byte Card[32];
        public fixed byte BusInfo[32];
        public uint Version;
        public uint Capabilities;
        public uint DeviceCaps;
        public fixed uint Reserved[3];
    }

    [StructLayout(LayoutKind.Explicit, Size = 208)]
    private struct V4L2Format
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public uint Width;
        [FieldOffset(12)] public uint Height;
        [FieldOffset(16)] public uint PixelFormat;
        [FieldOffset(20)] public uint Field;
        [FieldOffset(24)] public uint BytesPerLine;
        [FieldOffset(28)] public uint SizeImage;
        [FieldOffset(32)] public uint Colorspace;
        [FieldOffset(36)] public uint Priv;
        [FieldOffset(40)] public uint Flags;
        [FieldOffset(44)] public uint YcbcrEnc;
        [FieldOffset(48)] public uint Quantization;
        [FieldOffset(52)] public uint XferFunc;
    }

    private static partial class LibC
    {
        [LibraryImport("libc", EntryPoint = "open", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
        internal static partial int open(string pathname, int flags);

        [LibraryImport("libc", EntryPoint = "close", SetLastError = true)]
        internal static partial int close(int fd);

        [LibraryImport("libc", EntryPoint = "write", SetLastError = true)]
        internal static unsafe partial nint write(int fd, byte* buffer, nuint count);

        [LibraryImport("libc", EntryPoint = "ioctl", SetLastError = true)]
        internal static partial int ioctlCap(int fd, nuint request, ref V4L2Capability arg);

        [LibraryImport("libc", EntryPoint = "ioctl", SetLastError = true)]
        internal static partial int ioctlFormat(int fd, nuint request, ref V4L2Format arg);
    }
}
