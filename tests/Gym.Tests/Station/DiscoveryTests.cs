using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Gym.Api.Discovery;
using Gym.Client;
using Gym.Client.Discovery;
using Gym.Contracts;
using Gym.Domain;
using Gym.Infrastructure.Persistence;
using Gym.Station;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Gym.Tests.Station;

/// <summary>
/// H2 LAN discovery: the protocol, the real server's UDP answer read by the station library (loopback), the subnet
/// broadcast addresses, the locator's rules, and a station that finds its moved server by its id (fakes for the network).
/// </summary>
public sealed class DiscoveryTests
{
    private static readonly Guid ServerId = Guid.Parse("6f2c1a4e-3b7d-4c55-9a10-2f6d8e4b7c01");

    [Fact]
    public void The_request_and_the_answer_round_trip_and_anything_else_is_ignored()
    {
        Assert.True(DiscoveryProtocol.IsRequest(DiscoveryProtocol.RequestBytes()));
        Assert.True(DiscoveryProtocol.IsRequest(Encoding.UTF8.GetBytes("TITANFIT-DISCOVER 1\r\n")));
        Assert.False(DiscoveryProtocol.IsRequest(Encoding.UTF8.GetBytes("TITANFIT-DISCOVER 2")));
        Assert.False(DiscoveryProtocol.IsRequest([]));

        var reply = new DiscoveryReply(ServerId, "ADMIN-PC", "Titan fit", 5080, ["192.168.1.20", "10.0.0.5"], "0.7.0");
        var bytes = DiscoveryProtocol.Encode(reply);
        var json = Encoding.UTF8.GetString(bytes);
        Assert.Contains("\"serverId\":\"6f2c1a4e-3b7d-4c55-9a10-2f6d8e4b7c01\"", json, StringComparison.Ordinal);
        Assert.Contains("\"httpPort\":5080", json, StringComparison.Ordinal);
        var parsed = DiscoveryProtocol.Parse(bytes);
        Assert.NotNull(parsed);
        Assert.Equal((reply.ServerId, reply.Machine, reply.GymName, reply.HttpPort, reply.Version), (parsed.ServerId, parsed.Machine, parsed.GymName, parsed.HttpPort, parsed.Version));
        Assert.Equal(reply.Addresses, parsed.Addresses);

        Assert.Null(DiscoveryProtocol.Parse(Encoding.UTF8.GetBytes("not json")));
        Assert.Null(DiscoveryProtocol.Parse(DiscoveryProtocol.Encode(reply with { ServerId = Guid.Empty })));
        Assert.Null(DiscoveryProtocol.Parse(DiscoveryProtocol.Encode(reply with { HttpPort = 0 })));
        Assert.Null(DiscoveryProtocol.Parse(new byte[DiscoveryProtocol.MaxReplyBytes + 1]));
    }

    [Fact]
    public void Each_network_gets_its_subnet_broadcast_next_to_the_general_one()
    {
        Assert.Equal(IPAddress.Parse("192.168.1.255"), LanDiscovery.SubnetBroadcast(IPAddress.Parse("192.168.1.23"), IPAddress.Parse("255.255.255.0")));
        Assert.Equal(IPAddress.Parse("10.0.15.255"), LanDiscovery.SubnetBroadcast(IPAddress.Parse("10.0.12.7"), IPAddress.Parse("255.255.252.0")));
        Assert.Null(LanDiscovery.SubnetBroadcast(IPAddress.Parse("192.168.1.23"), IPAddress.Parse("255.255.255.255")));
        Assert.Equal(IPAddress.Broadcast, LanDiscovery.BroadcastTargets()[0]);
    }

    [Fact]
    public void The_found_server_gives_its_address_and_a_name_for_the_picker()
    {
        var found = new DiscoveredServer(new DiscoveryReply(ServerId, "ADMIN-PC", "Titan fit", 5080, ["192.168.1.20"], "0.7.0"), IPAddress.Parse("192.168.1.20"));
        Assert.Equal(new Uri("http://192.168.1.20:5080/"), found.Url);
        Assert.Equal("Titan fit (ADMIN-PC)", found.Name);
    }

    [Fact]
    public async Task The_server_answers_the_station_library_with_its_id_name_port_and_version()
    {
        var port = FreeUdpPort();
        await using var factory = new ApiWithoutDatabaseFactory
        {
            Settings = new Dictionary<string, string?>
            {
                ["Discovery:Enabled"] = "true",
                ["Discovery:Port"] = port.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["Discovery:HttpPort"] = "5099",
                ["ServerId"] = ServerId.ToString(),
            },
        };
        _ = factory.Server;
        Assert.Equal(port, await factory.Services.GetRequiredService<DiscoveryResponder>().BoundPort.WaitAsync(TimeSpan.FromSeconds(10)));

        var found = await new LanDiscovery(port, [IPAddress.Loopback]).DiscoverAsync(TimeSpan.FromSeconds(2));

        var server = Assert.Single(found);
        Assert.Equal(ServerId, server.ServerId);
        Assert.Equal(Environment.MachineName, server.Reply.Machine);
        Assert.Equal(GymSettings.DefaultGymName, server.Reply.GymName); // no database here: the default name
        Assert.Equal(5099, server.Reply.HttpPort);
        Assert.False(string.IsNullOrEmpty(server.Reply.Version));
        Assert.Equal(new Uri("http://127.0.0.1:5099/"), server.Url);

        // /health gives the same id, so a station can check an address before it uses it.
        var health = await new GymApiClient(factory.CreateClient()).GetHealthAsync();
        Assert.Equal(ServerId, health.ServerId);
    }

    [Fact]
    public async Task The_locator_moves_only_to_a_confirmed_other_address_and_not_too_often()
    {
        var time = new ManualTime(new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.Zero));
        var discovery = new FakeDiscovery(Found(ServerId, "192.168.1.30"), Found(Guid.NewGuid(), "192.168.1.40"));
        var probed = new List<Uri>();
        Guid? healthId = ServerId;
        var locator = new ServerLocator(discovery, (url, _) =>
        {
            probed.Add(url);
            return Task.FromResult(new HealthResponse("ok", "0.7.0", healthId));
        }, time);

        Assert.Null(await locator.RelocateAsync(new Uri("http://192.168.1.20:5080/")));
        Assert.Equal(0, discovery.Calls); // no id yet: nothing is searched

        locator.ServerId = ServerId;
        Assert.Equal(new Uri("http://192.168.1.30:5080/"), await locator.RelocateAsync(new Uri("http://192.168.1.20:5080/")));
        Assert.Equal(new[] { new Uri("http://192.168.1.30:5080/") }, probed); // the other gym's server is never tried

        // A second search within 10 s does nothing; after it, the same address is not a move.
        Assert.Null(await locator.RelocateAsync(new Uri("http://192.168.1.20:5080/")));
        Assert.Equal(1, discovery.Calls);
        time.Advance(ServerLocator.MinInterval);
        Assert.Null(await locator.RelocateAsync(new Uri("http://192.168.1.30:5080/")));
        Assert.Equal(2, discovery.Calls);

        // An address whose /health names another server is not used.
        time.Advance(ServerLocator.MinInterval);
        healthId = Guid.NewGuid();
        Assert.Null(await locator.RelocateAsync(new Uri("http://192.168.1.20:5080/")));
    }

    [Fact]
    public async Task A_station_whose_server_moved_finds_it_by_its_id_and_uses_the_new_address()
    {
        await using var factory = new ApiWithoutDatabaseFactory { Settings = new Dictionary<string, string?> { ["ServerId"] = ServerId.ToString() } };
        var folder = Path.Combine(Path.GetTempPath(), "titanfit-discovery-" + Guid.NewGuid().ToString("N"));
        var remote = new GymApiClient(new HttpClient(new MovedServer(factory.Server.CreateHandler())) { BaseAddress = new Uri("http://old-address:5080/") });
        var api = await LocalFirstGymApi.OpenAsync(new LocalFirstOptions(
            Path.Combine(folder, StationStore.FileName(ModelScope.Cafeteria)), ModelScope.Cafeteria, new FixedStationKey(RandomNumberGenerator.GetBytes(32)),
            remote, [StaffRole.Cashier, StaffRole.Admin]));
        try
        {
            await Assert.ThrowsAsync<HttpRequestException>(() => api.GetHealthAsync());
            var located = new TaskCompletionSource<ServerLocation>(TaskCreationOptions.RunContinuationsAsynchronously);
            api.ServerLocated += (_, location) => located.TrySetResult(location);
            api.Discovery = new FakeDiscovery(Found(ServerId, "10.1.2.3"));
            api.Probe = (url, ct) => new GymApiClient(new HttpClient(new MovedServer(factory.Server.CreateHandler())) { BaseAddress = url }).GetHealthAsync(ct);

            // Without the id (an app that does not use the LAN search) nothing moves.
            Assert.False(await api.RelocateAsync());

            // The app gives the id from station.json: the background sync cannot reach the server, so it searches the LAN.
            api.ServerId = ServerId;
            Assert.True(api.Engine.QuickRetry);
            api.Engine.RequestSync();
            var location = await located.Task.WaitAsync(TimeSpan.FromSeconds(20));

            Assert.Equal((new Uri("http://10.1.2.3:5080/"), ServerId), (location.Url, location.ServerId));
            Assert.Equal(new Uri("http://10.1.2.3:5080/"), api.BaseAddress);
            Assert.Equal(ServerId, (await api.GetHealthAsync()).ServerId);
        }
        finally
        {
            await api.DisposeAsync();
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    private static DiscoveredServer Found(Guid id, string address) =>
        new(new DiscoveryReply(id, "PC-" + address, "Gym", 5080, [address], "0.7.0"), IPAddress.Parse(address));

    private static int FreeUdpPort()
    {
        using var probe = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
        return ((IPEndPoint)probe.Client.LocalEndPoint!).Port;
    }

    private sealed class FakeDiscovery(params DiscoveredServer[] servers) : IServerDiscovery
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyList<DiscoveredServer>> DiscoverAsync(TimeSpan? wait = null, CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<DiscoveredServer>>(servers);
        }
    }

    /// <summary>The old address no longer answers (the server PC got another IP); any other address reaches the server.</summary>
    private sealed class MovedServer(HttpMessageHandler server) : DelegatingHandler(server)
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            request.RequestUri?.Host == "old-address"
                ? Task.FromException<HttpResponseMessage>(new HttpRequestException("No route to the old address (test)."))
                : base.SendAsync(request, cancellationToken);
    }

    private sealed class ManualTime(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset now = start;

        public override DateTimeOffset GetUtcNow() => now;

        public void Advance(TimeSpan by) => now += by;
    }
}
