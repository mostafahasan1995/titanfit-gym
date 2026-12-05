using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Gym.Api.Discovery;

/// <summary>
/// Answers the stations' LAN discovery (H2, docs/PLAN.md "Dynamic staff, lists and network (H2)"): a UDP datagram
/// <c>TITANFIT-DISCOVER 1</c> on port 5081 (setting <c>Discovery:Port</c>; <c>Discovery:Enabled</c> false turns it off)
/// gets the server id, PC name, gym name, HTTP port, LAN IPv4 addresses and version back, to the sender. A port already
/// in use is logged and never stops the server. The Server setup opens UDP 5081 for the local subnet.
/// </summary>
internal sealed class DiscoveryResponder(IConfiguration configuration, ServerIdentity identity, IServiceScopeFactory scopes, ILogger<DiscoveryResponder> logger)
    : BackgroundService
{
    public const string Section = "Discovery";
    private static readonly TimeSpan GymNameCache = TimeSpan.FromSeconds(30);

    private readonly TaskCompletionSource<int> bound = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private (string Name, DateTime At)? gymName;

    /// <summary>The UDP port it listens on once started (0 when it is off or could not listen).</summary>
    public Task<int> BoundPort => bound.Task;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue($"{Section}:Enabled", true))
        {
            bound.TrySetResult(0);
            return;
        }

        var port = configuration.GetValue($"{Section}:Port", DiscoveryProtocol.DefaultPort);
        UdpClient udp;
        try
        {
            udp = new UdpClient(new IPEndPoint(IPAddress.Any, port));
        }
        catch (SocketException e)
        {
            logger.LogWarning(e, "LAN discovery is off: UDP port {Port} cannot be used.", port);
            bound.TrySetResult(0);
            return;
        }

        using (udp)
        {
            if (OperatingSystem.IsWindows())
            {
                // An answer to a station that is gone makes Windows report "connection reset" on the next receive: ignore.
                const int SioUdpConnReset = -1744830452;
                udp.Client.IOControl(SioUdpConnReset, [0, 0, 0, 0], null);
            }

            bound.TrySetResult(((IPEndPoint)udp.Client.LocalEndPoint!).Port);
            logger.LogInformation("LAN discovery: answering on UDP {Port} as server {ServerId}.", port, identity.ServerId);
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var received = await udp.ReceiveAsync(stoppingToken);
                    if (!DiscoveryProtocol.IsRequest(received.Buffer))
                    {
                        continue;
                    }

                    var reply = DiscoveryProtocol.Encode(await BuildReplyAsync(stoppingToken));
                    await udp.SendAsync(reply, received.RemoteEndPoint, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (SocketException e)
                {
                    logger.LogDebug(e, "LAN discovery: a datagram could not be answered.");
                }
            }
        }
    }

    public async Task<DiscoveryReply> BuildReplyAsync(CancellationToken ct) =>
        new(identity.ServerId, Environment.MachineName, await GymNameAsync(ct), HttpPort(configuration), LanAddresses(), AppVersion.Current);

    /// <summary>The HTTP port: <c>Discovery:HttpPort</c>, else the first port in <c>Urls</c>, else 5080.</summary>
    internal static int HttpPort(IConfiguration configuration)
    {
        if (configuration.GetValue<int?>($"{Section}:HttpPort") is { } configured && configured > 0)
        {
            return configured;
        }

        foreach (var url in (configuration["Urls"] ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var colon = url.LastIndexOf(':');
            if (colon > 0 && int.TryParse(url[(colon + 1)..].TrimEnd('/'), NumberStyles.None, CultureInfo.InvariantCulture, out var port) && port is > 0 and <= 65535)
            {
                return port;
            }
        }

        return 5080;
    }

    /// <summary>The PC's IPv4 addresses on the networks that are up (not loopback).</summary>
    internal static IReadOnlyList<string> LanAddresses()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a.Address))
                .Select(a => a.Address.ToString())
                .Distinct()
                .ToList();
        }
        catch (NetworkInformationException)
        {
            return [];
        }
    }

    private async Task<string> GymNameAsync(CancellationToken ct)
    {
        if (gymName is { } cached && DateTime.UtcNow - cached.At < GymNameCache)
        {
            return cached.Name;
        }

        string name;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            name = (await scope.ServiceProvider.GetRequiredService<SettingsService>().GetAsync(ct)).GymName;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // No database (yet): the default name; the id and the address are what the stations need.
            logger.LogDebug(e, "LAN discovery: the gym name could not be read.");
            name = GymSettings.DefaultGymName;
        }

        gymName = (name, DateTime.UtcNow);
        return name;
    }
}
