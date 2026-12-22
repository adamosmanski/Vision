using Vision.Protocol.Diagnostics;
using Vision.Protocol.Session;

namespace Vision.Protocol.Tests;

public sealed class DiagnosticsTests
{
    [Fact]
    public void Ping_RoundTrips()
    {
        var payload = Messages.EncodePing(123456789L);

        Assert.Equal(Messages.PingSize, payload.Length);
        Assert.True(Messages.TryDecodePing(payload, out long timestamp));
        Assert.Equal(123456789L, timestamp);
        Assert.False(Messages.TryDecodePing(new byte[3], out _));
    }

    [Fact]
    public void LatencyProbe_MeasuresTheEchoedPing()
    {
        var probe = new LatencyProbe();
        Assert.Null(probe.RoundTripMs);

        var ping = probe.CreatePing();
        Thread.Sleep(20);
        probe.OnPong(ping);

        Assert.NotNull(probe.RoundTripMs);
        Assert.InRange(probe.RoundTripMs!.Value, 10, 5000);
    }

    [Fact]
    public void LatencyProbe_IgnoresGarbage()
    {
        var probe = new LatencyProbe();
        probe.OnPong(new byte[] { 1, 2, 3 });
        probe.OnPong(Messages.EncodePing(long.MaxValue));

        Assert.Null(probe.RoundTripMs);
    }

    [Fact]
    public void AppLog_StaysWithinItsSizeLimit()
    {
        string folder = Path.Combine(Path.GetTempPath(), "vision-log-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            AppLog.Initialize(folder, "Vision tests", "0.0.0");
            string line = new('x', 2000);
            for (int i = 0; i < 2000; i++)
                AppLog.Fatal($"entry {i} {line}", null);

            var files = Directory.GetFiles(folder, "vision*.log");
            Assert.InRange(files.Length, 1, AppLog.KeptFiles);
            foreach (var file in files)
                Assert.True(new FileInfo(file).Length <= AppLog.MaxFileBytes + 8 * 1024, file);
            Assert.Contains("entry 1999", AppLog.ReadRecent());
        }
        finally
        {
            try { Directory.Delete(folder, recursive: true); } catch (IOException) { }
        }
    }
}
