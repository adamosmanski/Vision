using System.IO;
using System.Net;
using System.Net.Sockets;

using Vision.Protocol.Session;

namespace Vision.Desktop.Core.Networking;

public delegate void VideoFrameHandler(ReadOnlyMemory<byte> data, int rotation, bool keyframe);

public sealed class FrameReceiver : IDisposable
{
    private static readonly TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(10);

    private readonly IReadOnlyList<int> _ports;
    private readonly ServerIdentity _identity;
    private readonly IServerAuthenticator _authenticator;
    private readonly CancellationTokenSource _cts = new();
    private TcpListener? _listener;
    private CancellationTokenSource? _session;
    private SecureChannel? _channel;
    private LatencyProbe? _probe;

    public FrameReceiver(IReadOnlyList<int> ports, ServerIdentity identity, IServerAuthenticator authenticator)
    {
        if (ports.Count == 0)
            throw new ArgumentException("At least one port is required.", nameof(ports));
        _ports = ports;
        _identity = identity;
        _authenticator = authenticator;
    }

    public event Action<byte[], int>? FrameReceived;
    public event VideoFrameHandler? VideoFrameReceived;
    public event Action<string>? CodecSelected;
    public event Action<PhoneStatus>? PhoneStatusReceived;
    public event Action<RemoteCommand>? RemoteCommandReceived;
    public event Action<ClientHello>? Connected;
    public event Action<ClientHello, byte[]>? Paired;
    public event Action<string>? Rejected;
    public event Action<string>? Failed;
    public event Action? Disconnected;

    public int Port { get; private set; }

    public double? RoundTripMs => Volatile.Read(ref _probe)?.RoundTripMs;

    public Func<bool> CanDecodeH264 { get; set; } = () => false;

    public IReadOnlyList<string> PhoneCodecs { get; private set; } = [];

    public void RequestKeyframe() => SendControl(MessageType.KeyframeRequest, []);

    public void SwitchToJpeg()
    {
        CodecSelected?.Invoke(VideoCodecs.Jpeg);
        SendControl(MessageType.Capabilities, Messages.EncodeCapabilities(new Capabilities([VideoCodecs.Jpeg], VideoCodecs.Jpeg, Vision.Desktop.Core.Video.OutputFormat.Height, (int)Vision.Desktop.Core.Video.OutputFormat.FrameRate)));
    }

    private void SendControl(MessageType type, byte[] payload)
    {
        if (Volatile.Read(ref _channel) is not { } channel) return;
        var token = Volatile.Read(ref _session)?.Token ?? CancellationToken.None;
        _ = Task.Run(async () =>
        {
            try
            {
                await channel.SendAsync(type, payload, token);
            }
            catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException or OperationCanceledException or InvalidOperationException)
            {
            }
        });
    }

    public void DisconnectPhone()
    {
        try
        {
            Volatile.Read(ref _session)?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    public void SendRemoteState(RemoteState state)
    {
        if (Volatile.Read(ref _channel) is not { } channel) return;
        var token = Volatile.Read(ref _session)?.Token ?? CancellationToken.None;
        _ = Task.Run(async () =>
        {
            try
            {
                await channel.SendAsync(MessageType.RemoteState, Messages.EncodeRemoteState(state), token);
            }
            catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException or OperationCanceledException or InvalidOperationException)
            {
            }
        });
    }

    public void Start()
    {
        _listener = Listen();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _ = Task.Run(() => AcceptLoopAsync(_cts.Token));
    }

    private TcpListener Listen()
    {
        for (int i = 0; ; i++)
        {
            var listener = new TcpListener(IPAddress.Any, _ports[i]);
            try
            {
                listener.Start();
                return listener;
            }
            catch (SocketException) when (i < _ports.Count - 1)
            {
                listener.Dispose();
            }
        }
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var client = await _listener!.AcceptTcpClientAsync(ct);
                client.NoDelay = true;
                await ServeAsync(client, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (ObjectDisposedException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or SocketException)
            {
                Failed?.Invoke(ex.Message);
            }
        }
    }

    private async Task ServeAsync(TcpClient client, CancellationToken ct)
    {
        bool loopback = client.Client.RemoteEndPoint is IPEndPoint remote && IPAddress.IsLoopback(remote.Address);
        var stream = client.GetStream();

        ServerSession session;
        try
        {
            using var handshake = CancellationTokenSource.CreateLinkedTokenSource(ct);
            handshake.CancelAfter(HandshakeTimeout);
            session = await Handshake.AcceptAsync(stream, _identity, _authenticator, loopback, handshake.Token);
        }
        catch (HandshakeException ex)
        {
            Rejected?.Invoke(ex.Reason);
            return;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            Rejected?.Invoke(HandshakeException.Malformed);
            return;
        }

        using var sessionCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        Volatile.Write(ref _session, sessionCts);
        using (session)
        {
            if (session.PairingKey is { } key)
                Paired?.Invoke(session.Hello, key);

            Volatile.Write(ref _channel, session.Channel);
            var probe = new LatencyProbe();
            Volatile.Write(ref _probe, probe);
            PhoneCodecs = [];
            Connected?.Invoke(session.Hello);
            var pings = LatencyProbe.RunAsync(session.Channel, probe, sessionCts.Token);
            try
            {
                await ReceiveLoopAsync(session.Channel, probe, sessionCts.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
            }
            finally
            {
                sessionCts.Cancel();
                await pings;
                Volatile.Write(ref _channel, null);
                Volatile.Write(ref _probe, null);
                Volatile.Write(ref _session, null);
                Disconnected?.Invoke();
            }
        }
    }

    private async Task ReceiveLoopAsync(SecureChannel channel, LatencyProbe probe, CancellationToken ct)
    {
        while (true)
        {
            using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct);
            idle.CancelAfter(IdleTimeout);

            if (await channel.ReceiveAsync(idle.Token) is not { } message) return;

            switch (message.Type)
            {
                case MessageType.Frame when Messages.TryDecodeFrame(message.Payload, out _, out var rotation, out var jpeg):
                    FrameReceived?.Invoke(jpeg.ToArray(), rotation);
                    break;

                case MessageType.PhoneStatus when Messages.DecodeStatus(message.Payload) is { } status:
                    PhoneStatusReceived?.Invoke(status);
                    break;

                case MessageType.RemoteCommand when Messages.DecodeRemoteCommand(message.Payload) is { } command:
                    RemoteCommandReceived?.Invoke(command);
                    break;

                case MessageType.VideoFrame when Messages.TryDecodeVideoFrame(message.Payload, out _, out var videoRotation, out var keyframe, out var video):
                    VideoFrameReceived?.Invoke(video, videoRotation, keyframe);
                    break;

                case MessageType.Capabilities when Messages.DecodeCapabilities(message.Payload) is { } capabilities:
                    PhoneCodecs = capabilities.Codecs ?? [];
                    bool h264 = capabilities.Codecs.Contains(VideoCodecs.H264) && CanDecodeH264();
                    string codec = h264 ? VideoCodecs.H264 : VideoCodecs.Jpeg;
                    string[] supported = CanDecodeH264() ? [VideoCodecs.Jpeg, VideoCodecs.H264] : [VideoCodecs.Jpeg];
                    CodecSelected?.Invoke(codec);
                    await channel.SendAsync(MessageType.Capabilities, Messages.EncodeCapabilities(new Capabilities(supported, codec, Vision.Desktop.Core.Video.OutputFormat.Height, (int)Vision.Desktop.Core.Video.OutputFormat.FrameRate)), ct);
                    break;

                case MessageType.Ping when message.Payload.Length == Messages.PingSize:
                    await channel.SendAsync(MessageType.Pong, message.Payload, ct);
                    break;

                case MessageType.Pong:
                    probe.OnPong(message.Payload);
                    break;
            }
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _listener?.Stop();
        _cts.Dispose();
    }
}
