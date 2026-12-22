using System.Net;
using System.Net.Sockets;
using System.Text;

using Vision.Desktop.Core.Services;

namespace Vision.Desktop.Core.Tests;

public class LocalApiServerTests
{
    private const string Token = "secret-token";

    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static LocalApiServer Start(out int port, List<string> calls)
    {
        port = FreePort();
        var server = new LocalApiServer(port, () => Token, (path, query) =>
        {
            calls.Add(path + "|" + string.Join(",", query.Select(p => p.Key + "=" + p.Value)));
            return Task.FromResult(new ApiResult(200, w => w.WriteBoolean("ok", true)));
        });
        server.Start();
        return server;
    }

    private static async Task<string> SendAsync(int port, string request)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, port);
        var stream = client.GetStream();
        await stream.WriteAsync(Encoding.ASCII.GetBytes(request));
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return await reader.ReadToEndAsync();
    }

    [Fact]
    public async Task Request_WithTokenInQuery_IsHandled()
    {
        var calls = new List<string>();
        using var server = Start(out int port, calls);

        string response = await SendAsync(port, $"GET /api/effect?id=blink&token={Token} HTTP/1.1\r\nHost: 127.0.0.1:{port}\r\n\r\n");

        Assert.StartsWith("HTTP/1.1 200", response);
        Assert.Single(calls);
        Assert.StartsWith("/api/effect|", calls[0]);
        Assert.Contains("id=blink", calls[0]);
    }

    [Fact]
    public async Task Request_WithBearerToken_IsHandled()
    {
        var calls = new List<string>();
        using var server = Start(out int port, calls);

        string response = await SendAsync(port, $"POST /api/teleport HTTP/1.1\r\nHost: localhost\r\nAuthorization: Bearer {Token}\r\n\r\n");

        Assert.StartsWith("HTTP/1.1 200", response);
        Assert.Single(calls);
    }

    [Theory]
    [InlineData("GET /api/teleport HTTP/1.1\r\nHost: localhost\r\n\r\n", "401")]
    [InlineData("GET /api/teleport?token=wrong HTTP/1.1\r\nHost: localhost\r\n\r\n", "401")]
    [InlineData("GET /api/teleport?token=secret-token HTTP/1.1\r\nHost: evil.example\r\n\r\n", "403")]
    [InlineData("DELETE /api/teleport?token=secret-token HTTP/1.1\r\nHost: localhost\r\n\r\n", "405")]
    [InlineData("garbage\r\n\r\n", "400")]
    public async Task BadRequests_AreRejected(string request, string status)
    {
        var calls = new List<string>();
        using var server = Start(out int port, calls);

        string response = await SendAsync(port, request);

        Assert.StartsWith("HTTP/1.1 " + status, response);
        Assert.Empty(calls);
    }

    [Fact]
    public void NewToken_IsRandomHex()
    {
        string a = LocalApiServer.NewToken();
        string b = LocalApiServer.NewToken();

        Assert.Equal(32, a.Length);
        Assert.NotEqual(a, b);
        Assert.All(a, c => Assert.True(Uri.IsHexDigit(c)));
    }
}
