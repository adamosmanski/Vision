using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.VirtualCam;
using Vision.Protocol.Diagnostics;

namespace Vision.Desktop.Windows.VirtualCam;

public sealed class VisionCamera : IVirtualCamera
{
    private readonly nint _handle;
    private readonly Lock _lock = new();
    private bool _disposed;

    public VisionCamera()
    {
        _handle = VisionCameraNative.vcCreateCamera(OutputFormat.Width, OutputFormat.Height, OutputFormat.FrameRate);
        if (_handle == 0)
            throw new InvalidOperationException(Loc.T("VirtualCam.CreateFailed"));

        string kind = VisionCameraNative.vcGetKind(_handle) == 1 ? "Media Foundation and DirectShow" : "DirectShow";
        AppLog.Info($"Vision Virtual Camera started ({kind}, {OutputFormat.Width}x{OutputFormat.Height}@{OutputFormat.FrameRate})");

        CameraPlaceholder.Update();
        Loc.LanguageChanged += CameraPlaceholder.Update;
    }

    public void Send(byte[] frame)
    {
        lock (_lock)
        {
            if (!_disposed)
                VisionCameraNative.vcSendFrame(_handle, frame);
        }
    }

    public bool IsInUse
    {
        get
        {
            lock (_lock)
            {
                return !_disposed && VisionCameraNative.vcIsConnected(_handle);
            }
        }
    }

    public unsafe string? ClientName
    {
        get
        {
            Span<char> buffer = stackalloc char[64];
            lock (_lock)
            {
                if (_disposed) return null;
                int length;
                fixed (char* pointer = buffer)
                    length = VisionCameraNative.vcGetClientName(_handle, pointer, buffer.Length);
                return length > 0 ? new string(buffer[..Math.Min(length, buffer.Length)]) : null;
            }
        }
    }

    public unsafe void SetControls(ReadOnlySpan<int> values)
    {
        lock (_lock)
        {
            if (_disposed) return;
            fixed (int* pointer = values)
                VisionCameraNative.vcSetControls(_handle, pointer, values.Length);
        }
    }

    public unsafe int TakeControlRequests(Span<int> values)
    {
        lock (_lock)
        {
            if (_disposed) return 0;
            fixed (int* pointer = values)
                return VisionCameraNative.vcTakeControlRequests(_handle, pointer, values.Length);
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            Loc.LanguageChanged -= CameraPlaceholder.Update;
            VisionCameraNative.vcDeleteCamera(_handle);
        }
    }
}
