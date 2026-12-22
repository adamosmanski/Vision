using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Vision.Protocol.Diagnostics;

namespace Vision.Desktop.Core.Services;

public readonly record struct ApiResult(int Status, Action<Utf8JsonWriter> Write);

public sealed class LocalApiServer : IDisposable
{
    public const int DefaultPort = 5005;
    private const int MaxRequestBytes = 8 * 1024;
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(5);

    private readonly int _port;
    private readonly Func<string> _token;
    private readonly Func<string, IReadOnlyDictionary<string, string>, Task<ApiResult>> _handle;
    private readonly CancellationTokenSource _stop = new();
    private TcpListener? _listener;

    public LocalApiServer(int port, Func<string> token, Func<string, IReadOnlyDictionary<string, string>, Task<ApiResult>> handle)
    {
        _port = port;
        _token = token;
        _handle = handle;
    }

    public int Port => _port;

    public void Start()
    {
        _listener = new TcpListener(IPAddress.Loopback, _port);
        _listener.Start();
        AppLog.Info($"Local API listening on 127.0.0.1:{_port}");
        _ = Task.Run(() => AcceptLoopAsync(_stop.Token));
    }

    public static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener!.AcceptTcpClientAsync(ct);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }
            _ = Task.Run(() => ServeAsync(client, ct));
        }
    }

    private async Task ServeAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        {
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(ReadTimeout);
                var stream = client.GetStream();
                var request = await ReadRequestAsync(stream, timeout.Token);
                var (status, write) = request is null ? Error(400, "bad request") : await HandleAsync(request);
                await WriteResponseAsync(stream, status, write, ct);
            }
            catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
            {
            }
        }
    }

    private async Task<ApiResult> HandleAsync(Request request)
    {
        if (request.Method is not ("GET" or "POST")) return Error(405, "method not allowed");
        if (!IsLocalHost(request.Host)) return Error(403, "forbidden");
        if (!IsAuthorized(request)) return Error(401, "missing or wrong token");

        try
        {
            return await _handle(request.Path, request.Query);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Local API request failed: " + request.Path, ex);
            return Error(500, ex.Message);
        }
    }

    private static bool IsLocalHost(string? host)
    {
        if (string.IsNullOrEmpty(host)) return false;
        string name = host.Split(':')[0].Trim().ToLowerInvariant();
        return name is "127.0.0.1" or "localhost" or "[::1]";
    }

    private bool IsAuthorized(Request request)
    {
        string expected = _token();
        if (string.IsNullOrEmpty(expected)) return false;

        string? given = request.Authorization is { } header && header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? header[7..].Trim()
            : request.Query.GetValueOrDefault("token");
        if (given is null) return false;

        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(expected));
    }

    public static ApiResult Error(int status, string message) => new(status, w =>
    {
        w.WriteBoolean("ok", false);
        w.WriteString("error", message);
    });

    private static async Task<Request?> ReadRequestAsync(NetworkStream stream, CancellationToken ct)
    {
        var buffer = new byte[MaxRequestBytes];
        int length = 0;
        while (length < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(length), ct);
            if (read == 0) break;
            length += read;
            if (buffer.AsSpan(0, length).IndexOf("\r\n\r\n"u8) >= 0) break;
        }

        string text = Encoding.ASCII.GetString(buffer, 0, length);
        int end = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
        if (end < 0) return null;

        var lines = text[..end].Split("\r\n");
        var parts = lines[0].Split(' ');
        if (parts.Length != 3 || !parts[2].StartsWith("HTTP/1.", StringComparison.Ordinal)) return null;

        string? host = null, authorization = null;
        foreach (var line in lines.Skip(1))
        {
            int colon = line.IndexOf(':');
            if (colon <= 0) continue;
            string name = line[..colon].Trim();
            string value = line[(colon + 1)..].Trim();
            if (name.Equals("Host", StringComparison.OrdinalIgnoreCase)) host = value;
            else if (name.Equals("Authorization", StringComparison.OrdinalIgnoreCase)) authorization = value;
        }

        string target = parts[1];
        int question = target.IndexOf('?');
        string path = Uri.UnescapeDataString(question < 0 ? target : target[..question]).TrimEnd('/').ToLowerInvariant();
        var query = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (question >= 0)
        {
            foreach (var pair in target[(question + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int equals = pair.IndexOf('=');
                string key = Uri.UnescapeDataString((equals < 0 ? pair : pair[..equals]).Replace('+', ' '));
                string value = equals < 0 ? string.Empty : Uri.UnescapeDataString(pair[(equals + 1)..].Replace('+', ' '));
                query[key] = value;
            }
        }

        return new Request(parts[0].ToUpperInvariant(), path.Length == 0 ? "/" : path, query, host, authorization);
    }

    private static async Task WriteResponseAsync(NetworkStream stream, int status, Action<Utf8JsonWriter> write, CancellationToken ct)
    {
        using var body = new MemoryStream();
        using (var json = new Utf8JsonWriter(body, new JsonWriterOptions { Indented = true }))
        {
            json.WriteStartObject();
            write(json);
            json.WriteEndObject();
        }

        string reason = status switch
        {
            200 => "OK",
            400 => "Bad Request",
            401 => "Unauthorized",
            403 => "Forbidden",
            404 => "Not Found",
            405 => "Method Not Allowed",
            409 => "Conflict",
            _ => "Internal Server Error",
        };
        string head = $"HTTP/1.1 {status} {reason}\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: {body.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(head), ct);
        await stream.WriteAsync(body.ToArray(), ct);
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener?.Stop();
        _stop.Dispose();
    }

    private sealed record Request(string Method, string Path, IReadOnlyDictionary<string, string> Query, string? Host, string? Authorization);
}
