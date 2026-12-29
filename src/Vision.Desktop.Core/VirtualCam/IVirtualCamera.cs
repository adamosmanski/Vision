namespace Vision.Desktop.Core.VirtualCam;

public interface IVirtualCamera : IDisposable
{
    bool IsInUse { get; }

    string? ClientName => null;

    void Send(byte[] frame);
}
