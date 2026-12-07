using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;

using Vision.Protocol;

namespace Vision.Mobile.Networking;

public sealed record DiscoveredHost(string Address, int Port, string Name);

public static class DiscoveryClient
{
    public static async Task<DiscoveredHost?> FindAsync(int attempts = 3)
    {
        using var udp = new UdpClient { EnableBroadcast = true };
        var request = Encoding.UTF8.GetBytes(Discovery.Request);
        var target = new IPEndPoint(IPAddress.Broadcast, Ports.Discovery);

        for (var i = 0; i < attempts; i++)
        {
            await udp.SendAsync(request, request.Length, target);
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(1));

            try
            {
                while (true)
                {
                    var result = await udp.ReceiveAsync(cts.Token);
                    if (TryParse(result.Buffer, result.RemoteEndPoint, out var host))
                        return host;
                }
            }
            catch (OperationCanceledException) { }
        }

        return null;
    }

    private static bool TryParse(byte[] data, IPEndPoint from, out DiscoveredHost host)
    {
        host = null!;
        var text = Encoding.UTF8.GetString(data);
        if (!text.StartsWith(Discovery.ResponsePrefix, StringComparison.Ordinal)) return false;

        var parts = text[Discovery.ResponsePrefix.Length..].Split('|', 2);
        if (parts.Length < 2 || !int.TryParse(parts[0], out var port)) return false;

        host = new DiscoveredHost(from.Address.ToString(), port, parts[1]);
        return true;
    }
}
