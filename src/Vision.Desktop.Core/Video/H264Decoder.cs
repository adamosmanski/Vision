using System.Runtime.InteropServices;

using OpenCvSharp;

using Vision.Protocol.Diagnostics;

namespace Vision.Desktop.Core.Video;

public sealed class H264DecodeException(string message) : Exception(message);

public sealed unsafe class H264Decoder : IDisposable
{
    private const int CodecIdH264 = 27;
    private const int PixelFormatYuv420P = 0;
    private const int PixelFormatYuvJ420P = 12;
    private const int ErrorEndOfFile = -541478725;
    private const int LogQuiet = -8;
    private const int FrameLinesizeOffset = 64;
    private const int FrameWidthOffset = 104;
    private const int FrameHeightOffset = 108;
    private const int FrameFormatOffset = 116;
    private const int PacketDataOffset = 24;
    private const int PacketSizeOffset = 32;

    private static readonly int ErrorAgain = OperatingSystem.IsMacOS() ? -35 : -11;
    private static readonly Lazy<Api?> Library = new(Api.Load);

    private readonly Api _api;
    private nint _context;
    private nint _packet;
    private nint _frame;
    private readonly Mat _i420 = new();

    private H264Decoder(Api api, nint context, nint packet, nint frame)
    {
        _api = api;
        _context = context;
        _packet = packet;
        _frame = frame;
    }

    public static bool IsAvailable => Library.Value is not null;

    public static H264Decoder? TryCreate()
    {
        if (Library.Value is not { } api) return null;

        nint codec = api.FindDecoder(CodecIdH264);
        if (codec == 0) return null;

        nint context = api.AllocContext(codec);
        if (context == 0) return null;

        SetOption(api, context, "flags", "+low_delay");
        SetOption(api, context, "thread_type", "slice");
        SetOption(api, context, "threads", "auto");

        if (api.Open(context, codec, 0) < 0)
        {
            api.FreeContext(&context);
            return null;
        }

        return new H264Decoder(api, context, api.PacketAlloc(), api.FrameAlloc());
    }

    public bool Decode(ReadOnlySpan<byte> data, Mat output)
    {
        ObjectDisposedException.ThrowIf(_context == 0, this);

        int sent;
        fixed (byte* bytes = data)
        {
            *(byte**)((byte*)_packet + PacketDataOffset) = bytes;
            *(int*)((byte*)_packet + PacketSizeOffset) = data.Length;
            sent = _api.SendPacket(_context, _packet);
            *(byte**)((byte*)_packet + PacketDataOffset) = null;
            *(int*)((byte*)_packet + PacketSizeOffset) = 0;
        }

        if (sent < 0 && sent != ErrorAgain)
            throw new H264DecodeException($"avcodec_send_packet failed ({sent})");

        bool produced = false;
        while (true)
        {
            int received = _api.ReceiveFrame(_context, _frame);
            if (received == ErrorAgain || received == ErrorEndOfFile) break;
            if (received < 0)
                throw new H264DecodeException($"avcodec_receive_frame failed ({received})");

            try
            {
                produced |= Convert(output);
            }
            finally
            {
                _api.FrameUnref(_frame);
            }
        }
        return produced;
    }

    public void Flush()
    {
        if (_context != 0)
            _api.Flush(_context);
    }

    private bool Convert(Mat output)
    {
        byte* frame = (byte*)_frame;
        int width = *(int*)(frame + FrameWidthOffset);
        int height = *(int*)(frame + FrameHeightOffset);
        int format = *(int*)(frame + FrameFormatOffset);
        if (width <= 0 || height <= 0 || (width & 1) != 0 || (height & 1) != 0) return false;
        if (format is not (PixelFormatYuv420P or PixelFormatYuvJ420P)) return false;

        var planes = (byte**)frame;
        var strides = (int*)(frame + FrameLinesizeOffset);

        _i420.Create(height * 3 / 2, width, MatType.CV_8UC1);
        byte* target = (byte*)_i420.Data;
        for (int row = 0; row < height; row++)
            Buffer.MemoryCopy(planes[0] + (long)row * strides[0], target + (long)row * width, width, width);

        int chromaWidth = width / 2, chromaHeight = height / 2;
        byte* u = target + (long)width * height;
        byte* v = u + (long)chromaWidth * chromaHeight;
        for (int row = 0; row < chromaHeight; row++)
        {
            Buffer.MemoryCopy(planes[1] + (long)row * strides[1], u + (long)row * chromaWidth, chromaWidth, chromaWidth);
            Buffer.MemoryCopy(planes[2] + (long)row * strides[2], v + (long)row * chromaWidth, chromaWidth, chromaWidth);
        }

        Cv2.CvtColor(_i420, output, ColorConversionCodes.YUV2BGR_I420);
        return true;
    }

    private static void SetOption(Api api, nint target, string name, string value)
    {
        var nameBytes = System.Text.Encoding.ASCII.GetBytes(name + "\0");
        var valueBytes = System.Text.Encoding.ASCII.GetBytes(value + "\0");
        fixed (byte* n = nameBytes)
        fixed (byte* v = valueBytes)
            api.SetOption(target, n, v, 0);
    }

    public void Dispose()
    {
        if (_context == 0) return;
        nint frame = _frame, packet = _packet, context = _context;
        _api.FrameFree(&frame);
        _api.PacketFree(&packet);
        _api.FreeContext(&context);
        _frame = _packet = _context = 0;
        _i420.Dispose();
    }

    private sealed class Api
    {
        public delegate* unmanaged[Cdecl]<int, nint> FindDecoder;
        public delegate* unmanaged[Cdecl]<nint, nint> AllocContext;
        public delegate* unmanaged[Cdecl]<nint, nint, nint, int> Open;
        public delegate* unmanaged[Cdecl]<nint, nint, int> SendPacket;
        public delegate* unmanaged[Cdecl]<nint, nint, int> ReceiveFrame;
        public delegate* unmanaged[Cdecl]<nint, void> Flush;
        public delegate* unmanaged[Cdecl]<nint*, void> FreeContext;
        public delegate* unmanaged[Cdecl]<nint> PacketAlloc;
        public delegate* unmanaged[Cdecl]<nint*, void> PacketFree;
        public delegate* unmanaged[Cdecl]<nint> FrameAlloc;
        public delegate* unmanaged[Cdecl]<nint*, void> FrameFree;
        public delegate* unmanaged[Cdecl]<nint, void> FrameUnref;
        public delegate* unmanaged[Cdecl]<nint, byte*, byte*, int, int> SetOption;
        public delegate* unmanaged[Cdecl]<int, void> SetLogLevel;

        private static readonly (int Codec, int Util)[] Versions = [(61, 59), (62, 60), (60, 58), (59, 57), (58, 56)];

        public static Api? Load()
        {
            foreach (var (codecVersion, utilVersion) in Versions)
            {
                foreach (var folder in Folders())
                {
                    if (TryLoad(folder, codecVersion, utilVersion, out var api))
                    {
                        AppLog.Info($"H.264 decoder: FFmpeg avcodec {codecVersion} from {(folder.Length == 0 ? "the system" : folder)}");
                        return api;
                    }
                }
            }

            AppLog.Info("H.264 decoder: FFmpeg not found, using JPEG");
            return null;
        }

        private static IEnumerable<string> Folders()
        {
            yield return Path.Combine(AppContext.BaseDirectory, "ffmpeg");
            yield return AppContext.BaseDirectory;
            if (OperatingSystem.IsMacOS())
            {
                yield return "/opt/homebrew/lib";
                yield return "/usr/local/lib";
            }
            if (!OperatingSystem.IsWindows())
                yield return string.Empty;
        }

        private static string FileName(string library, int version) =>
            OperatingSystem.IsWindows() ? $"{library}-{version}.dll"
            : OperatingSystem.IsMacOS() ? $"lib{library}.{version}.dylib"
            : $"lib{library}.so.{version}";

        private static bool TryLoad(string folder, int codecVersion, int utilVersion, out Api api)
        {
            api = null!;
            string utilPath = folder.Length == 0 ? FileName("avutil", utilVersion) : Path.Combine(folder, FileName("avutil", utilVersion));
            string codecPath = folder.Length == 0 ? FileName("avcodec", codecVersion) : Path.Combine(folder, FileName("avcodec", codecVersion));
            if (folder.Length > 0 && (!File.Exists(utilPath) || !File.Exists(codecPath))) return false;

            if (!NativeLibrary.TryLoad(utilPath, out nint util)) return false;
            if (!NativeLibrary.TryLoad(codecPath, out nint codec)) return false;

            try
            {
                api = new Api
                {
                    FindDecoder = (delegate* unmanaged[Cdecl]<int, nint>)NativeLibrary.GetExport(codec, "avcodec_find_decoder"),
                    AllocContext = (delegate* unmanaged[Cdecl]<nint, nint>)NativeLibrary.GetExport(codec, "avcodec_alloc_context3"),
                    Open = (delegate* unmanaged[Cdecl]<nint, nint, nint, int>)NativeLibrary.GetExport(codec, "avcodec_open2"),
                    SendPacket = (delegate* unmanaged[Cdecl]<nint, nint, int>)NativeLibrary.GetExport(codec, "avcodec_send_packet"),
                    ReceiveFrame = (delegate* unmanaged[Cdecl]<nint, nint, int>)NativeLibrary.GetExport(codec, "avcodec_receive_frame"),
                    Flush = (delegate* unmanaged[Cdecl]<nint, void>)NativeLibrary.GetExport(codec, "avcodec_flush_buffers"),
                    FreeContext = (delegate* unmanaged[Cdecl]<nint*, void>)NativeLibrary.GetExport(codec, "avcodec_free_context"),
                    PacketAlloc = (delegate* unmanaged[Cdecl]<nint>)NativeLibrary.GetExport(codec, "av_packet_alloc"),
                    PacketFree = (delegate* unmanaged[Cdecl]<nint*, void>)NativeLibrary.GetExport(codec, "av_packet_free"),
                    FrameAlloc = (delegate* unmanaged[Cdecl]<nint>)NativeLibrary.GetExport(util, "av_frame_alloc"),
                    FrameFree = (delegate* unmanaged[Cdecl]<nint*, void>)NativeLibrary.GetExport(util, "av_frame_free"),
                    FrameUnref = (delegate* unmanaged[Cdecl]<nint, void>)NativeLibrary.GetExport(util, "av_frame_unref"),
                    SetOption = (delegate* unmanaged[Cdecl]<nint, byte*, byte*, int, int>)NativeLibrary.GetExport(util, "av_opt_set"),
                    SetLogLevel = (delegate* unmanaged[Cdecl]<int, void>)NativeLibrary.GetExport(util, "av_log_set_level"),
                };
                api.SetLogLevel(LogQuiet);
                return true;
            }
            catch (EntryPointNotFoundException)
            {
                return false;
            }
        }
    }
}
