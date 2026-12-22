using System.Diagnostics;

namespace Vision.Protocol.Session;

public sealed class LatencyProbe
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Stale = TimeSpan.FromSeconds(5);
    private const double Smoothing = 0.3;

    private readonly Lock _gate = new();
    private double _roundTripMs;
    private long _lastAnswer;

    public double? RoundTripMs
    {
        get
        {
            lock (_gate)
            {
                if (_lastAnswer == 0 || Stopwatch.GetElapsedTime(_lastAnswer) > Stale) return null;
                return _roundTripMs;
            }
        }
    }

    public byte[] CreatePing() => Messages.EncodePing(Stopwatch.GetTimestamp());

    public void OnPong(ReadOnlyMemory<byte> payload)
    {
        if (!Messages.TryDecodePing(payload, out long sent)) return;
        long now = Stopwatch.GetTimestamp();
        if (sent <= 0 || sent > now) return;
        double ms = Stopwatch.GetElapsedTime(sent, now).TotalMilliseconds;
        if (ms > 30_000) return;
        lock (_gate)
        {
            _roundTripMs = _lastAnswer == 0 || Stopwatch.GetElapsedTime(_lastAnswer) > Stale
                ? ms
                : _roundTripMs + (ms - _roundTripMs) * Smoothing;
            _lastAnswer = now;
        }
    }

    public static async Task RunAsync(SecureChannel channel, LatencyProbe probe, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
                await channel.SendAsync(MessageType.Ping, probe.CreatePing(), ct);
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException or InvalidOperationException or System.Net.Sockets.SocketException)
        {
        }
    }
}
