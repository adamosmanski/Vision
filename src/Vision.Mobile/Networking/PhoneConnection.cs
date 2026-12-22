using System.Net.Sockets;

using Vision.Protocol.Session;

namespace Vision.Mobile.Networking;

public sealed class PhoneConnection : IDisposable
{
    private readonly TcpClient _client;
    private readonly ClientSession _session;
    private readonly CancellationTokenSource _cts = new();
    private readonly LatencyProbe _probe = new();
    private uint _frameNumber;
    private int _busy;
    private int _dropped;
    private int _closed;

    private PhoneConnection(TcpClient client, ClientSession session, bool isUsb)
    {
        _client = client;
        _session = session;
        IsUsb = isUsb;
    }

    public string PcId => _session.PcId;
    public string PcName => _session.PcName;
    public byte[]? PairingKey => _session.PairingKey;
    public bool IsUsb { get; }
    public int Dropped => _dropped;
    public double? RoundTripMs => _probe.RoundTripMs;

    public event Action<string>? Disconnected;
    public event Action<RemoteState>? RemoteStateReceived;
    public event Action<Capabilities>? CapabilitiesReceived;
    public event Action? KeyframeRequested;

    public static async Task<PhoneConnection> ConnectAsync(
        string host, int port, ClientCredentials credentials, TimeSpan timeout, CancellationToken ct)
    {
        var client = new TcpClient { NoDelay = true };
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(timeout);
            await client.ConnectAsync(host, port, cts.Token);
            var session = await Handshake.ConnectAsync(client.GetStream(), credentials, cts.Token);
            var connection = new PhoneConnection(client, session, credentials.Mode == HandshakeMode.Usb);
            connection.Watch();
            connection.SendCapabilities();
            _ = LatencyProbe.RunAsync(session.Channel, connection._probe, connection._cts.Token);
            return connection;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    public void Send(byte[] jpeg, int rotation)
    {
        if (Volatile.Read(ref _closed) == 1) return;
        if (Interlocked.Exchange(ref _busy, 1) == 1)
        {
            Interlocked.Increment(ref _dropped);
            return;
        }

        _ = SendFrameAsync(jpeg, rotation);
    }

    public bool SendVideo(byte[] data, int rotation, bool keyframe)
    {
        if (Volatile.Read(ref _closed) == 1) return false;
        if (Interlocked.Exchange(ref _busy, 1) == 1)
        {
            Interlocked.Increment(ref _dropped);
            return false;
        }

        _ = SendVideoAsync(data, rotation, keyframe);
        return true;
    }

    private async Task SendVideoAsync(byte[] data, int rotation, bool keyframe)
    {
        try
        {
            await SendAsync(MessageType.VideoFrame, Messages.EncodeVideoFrame(_frameNumber++, rotation, keyframe, data));
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private void SendCapabilities()
    {
        string[] codecs = Vision.Mobile.Camera.VideoEncoding.IsSupported ? [VideoCodecs.Jpeg, VideoCodecs.H264] : [VideoCodecs.Jpeg];
        _ = SendAsync(MessageType.Capabilities, Messages.EncodeCapabilities(new Capabilities(codecs, null, null)));
    }

    public void SendStatus(PhoneStatus status)
    {
        if (Volatile.Read(ref _closed) == 1) return;
        _ = SendAsync(MessageType.PhoneStatus, Messages.EncodeStatus(status));
    }

    public void SendCommand(RemoteCommand command)
    {
        if (Volatile.Read(ref _closed) == 1) return;
        _ = SendAsync(MessageType.RemoteCommand, Messages.EncodeRemoteCommand(command));
    }

    private async Task SendFrameAsync(byte[] jpeg, int rotation)
    {
        try
        {
            await SendAsync(MessageType.Frame, Messages.EncodeFrame(_frameNumber++, rotation, jpeg));
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private async Task SendAsync(MessageType type, byte[] payload)
    {
        try
        {
            await _session.Channel.SendAsync(type, payload, _cts.Token);
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException or OperationCanceledException)
        {
            Fail(ex.Message);
        }
    }

    private void Watch() => _ = Task.Run(async () =>
    {
        string reason = string.Empty;
        try
        {
            while (await _session.Channel.ReceiveAsync(_cts.Token) is { } message)
            {
                switch (message.Type)
                {
                    case MessageType.RemoteState when Messages.DecodeRemoteState(message.Payload) is { } state:
                        RemoteStateReceived?.Invoke(state);
                        break;
                    case MessageType.Ping when message.Payload.Length == Messages.PingSize:
                        await SendAsync(MessageType.Pong, message.Payload.ToArray());
                        break;
                    case MessageType.Pong:
                        _probe.OnPong(message.Payload);
                        break;
                    case MessageType.Capabilities when Messages.DecodeCapabilities(message.Payload) is { } capabilities:
                        CapabilitiesReceived?.Invoke(capabilities);
                        break;
                    case MessageType.KeyframeRequest:
                        KeyframeRequested?.Invoke();
                        break;
                }
            }
        }
        catch (Exception ex)
        {
            reason = ex.Message;
        }
        Fail(reason);
    });

    private void Fail(string reason)
    {
        if (Interlocked.Exchange(ref _closed, 1) == 1) return;
        Close();
        Disconnected?.Invoke(reason);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _closed, 1) == 1) return;
        Close();
    }

    private void Close()
    {
        _cts.Cancel();
        _client.Dispose();
        _session.Dispose();
    }
}
