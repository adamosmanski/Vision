using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;

using Vision.Protocol.Frames;

namespace Vision.Mobile.Networking;

public sealed class FrameSender : IDisposable
{
    private TcpClient? _client;
    private NetworkStream? _stream;
    private uint _frameNumber;
    private int _busy;
    private int _dropped;

    public bool IsConnected => _client?.Connected == true;
    public int Dropped => _dropped;
    public event Action<string>? Disconnected;

    public async Task ConnectAsync(string host, int port, CancellationToken ct = default)
    {
        Dispose();
        var client = new TcpClient { NoDelay = true };
        await client.ConnectAsync(host, port, ct);
        _client = client;
        _stream = client.GetStream();
        _frameNumber = 0;
        _dropped = 0;
    }

    public void Send(byte[] jpeg, int rotation)
    {
        if (_stream is not { } stream) return;
        if (Interlocked.Exchange(ref _busy, 1) == 1)
        {
            Interlocked.Increment(ref _dropped);
            return;
        }

        _ = SendAsync(stream, jpeg, rotation);
    }

    private async Task SendAsync(NetworkStream stream, byte[] jpeg, int rotation)
    {
        try
        {
            await FrameWriter.WriteFrameAsync(stream, _frameNumber++, jpeg, rotation);
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            Dispose();
            Disconnected?.Invoke("Połączenie przerwane: " + ex.Message);
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    public void Dispose()
    {
        _stream?.Dispose();
        _client?.Dispose();
        _stream = null;
        _client = null;
    }
}
