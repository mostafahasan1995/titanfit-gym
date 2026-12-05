using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Gym.Contracts;

namespace Gym.Client.Discovery;

/// <summary>A server that answered the LAN discovery, and the address it answered from.</summary>
public sealed record DiscoveredServer(DiscoveryReply Reply, IPAddress From)
{
    public Guid ServerId => Reply.ServerId;

    /// <summary>The server's address for the apps: the address that answered, with its HTTP port.</summary>
    public Uri Url => new("http://" + Host + ":" + Reply.HttpPort.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/");

    private string Host => From.AddressFamily == AddressFamily.InterNetworkV6 ? "[" + From + "]" : From.ToString();

    /// <summary>What a picker shows: the gym name and the PC name.</summary>
    public string Name => string.IsNullOrWhiteSpace(Reply.GymName) || Reply.GymName == Reply.Machine
        ? Reply.Machine
        : $"{Reply.GymName} ({Reply.Machine})";
}

/// <summary>Finds TitanFit servers on the LAN (H2): <see cref="LanDiscovery"/> for real, fakes in the tests.</summary>
public interface IServerDiscovery
{
    /// <summary>Asks the network and collects the answers for <paramref name="wait"/> (about 1.5 s by default).</summary>
    Task<IReadOnlyList<DiscoveredServer>> DiscoverAsync(TimeSpan? wait = null, CancellationToken ct = default);
}

/// <summary>
/// LAN discovery of the TitanFit server (H2, docs/PLAN.md "Dynamic staff, lists and network (H2)"): sends
/// <c>TITANFIT-DISCOVER 1</c> by UDP to port 5081 on every network (255.255.255.255 and each IPv4 subnet's broadcast
/// address: Windows sends the first one on one network only), collects the answers for about 1.5 s and returns each
/// server once per address, by name. Nothing is cached.
/// </summary>
public sealed class LanDiscovery(int port = DiscoveryProtocol.DefaultPort, IReadOnlyList<IPAddress>? targets = null) : IServerDiscovery
{
    public static readonly TimeSpan DefaultWait = TimeSpan.FromMilliseconds(1500);

    public async Task<IReadOnlyList<DiscoveredServer>> DiscoverAsync(TimeSpan? wait = null, CancellationToken ct = default)
    {
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Any, 0)) { EnableBroadcast = true };
        if (OperatingSystem.IsWindows())
        {
            // A datagram to a PC without the server comes back as "port unreachable": not an error for the next receive.
            const int SioUdpConnReset = -1744830452;
            udp.Client.IOControl(SioUdpConnReset, [0, 0, 0, 0], null);
        }

        var request = DiscoveryProtocol.RequestBytes();
        foreach (var target in targets ?? BroadcastTargets())
        {
            try
            {
                await udp.SendAsync(request, new IPEndPoint(target, port), ct).ConfigureAwait(false);
            }
            catch (SocketException)
            {
                // One network that cannot send (e.g. a disconnected adapter) does not stop the others.
            }
        }

        var found = new Dictionary<(Guid, IPAddress), DiscoveredServer>();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(wait ?? DefaultWait);
        while (true)
        {
            UdpReceiveResult received;
            try
            {
                received = await udp.ReceiveAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                break;
            }
            catch (SocketException)
            {
                continue;
            }

            if (DiscoveryProtocol.Parse(received.Buffer) is { } reply)
            {
                var from = received.RemoteEndPoint.Address.IsIPv4MappedToIPv6 ? received.RemoteEndPoint.Address.MapToIPv4() : received.RemoteEndPoint.Address;
                found.TryAdd((reply.ServerId, from), new DiscoveredServer(reply, from));
            }
        }

        return found.Values.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(s => s.From.ToString(), StringComparer.Ordinal).ToList();
    }

    /// <summary>255.255.255.255 and the broadcast address of every IPv4 network that is up (not loopback).</summary>
    public static IReadOnlyList<IPAddress> BroadcastTargets()
    {
        var targets = new List<IPAddress> { IPAddress.Broadcast };
        try
        {
            foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (network.OperationalStatus != OperationalStatus.Up || network.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                foreach (var unicast in network.GetIPProperties().UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily == AddressFamily.InterNetwork && unicast.IPv4Mask is { } mask
                        && SubnetBroadcast(unicast.Address, mask) is { } broadcast && !targets.Contains(broadcast))
                    {
                        targets.Add(broadcast);
                    }
                }
            }
        }
        catch (NetworkInformationException)
        {
            // The general broadcast still goes out.
        }

        return targets;
    }

    /// <summary>The subnet's broadcast address (address | ~mask), or null for a /32 or an invalid mask.</summary>
    public static IPAddress? SubnetBroadcast(IPAddress address, IPAddress mask)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(mask);
        var a = address.GetAddressBytes();
        var m = mask.GetAddressBytes();
        if (a.Length != 4 || m.Length != 4 || m.All(b => b == 255) || m.All(b => b == 0))
        {
            return null;
        }

        var b = new byte[4];
        for (var i = 0; i < 4; i++)
        {
            b[i] = (byte)(a[i] | ~m[i]);
        }

        return new IPAddress(b);
    }
}
