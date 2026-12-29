namespace Vision.Desktop.Core.VirtualCam;

public interface IVirtualCamera : IDisposable
{
    bool IsInUse { get; }

    string? ClientName => null;

    IReadOnlyList<string> Clients => ClientName is { } name ? [name] : [];

    void SetControls(ReadOnlySpan<int> values)
    {
    }

    int TakeControlRequests(Span<int> values) => 0;

    void Send(byte[] frame);
}
