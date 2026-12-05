using System.Security.Cryptography;
using Gym.Client;
using Gym.Infrastructure.Sync;
using Gym.IntegrationTests.Api;
using Gym.Station;
using Microsoft.Extensions.DependencyInjection;

namespace Gym.IntegrationTests.Sync;

/// <summary>
/// Takes a station off the network (every request fails like an unplugged cable) and back, or puts an error page in front
/// of the server (every request gets a 500 with an HTML body, like a server that is restarting).
/// </summary>
public sealed class NetworkSwitch(HttpMessageHandler inner) : DelegatingHandler(inner)
{
    public bool Offline { get; set; }

    public bool ServerError { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (Offline)
        {
            return Task.FromException<HttpResponseMessage>(new HttpRequestException("The network is down (test)."));
        }

        if (ServerError)
        {
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.InternalServerError)
            {
                Content = new StringContent("<html><body>Internal Server Error (test)</body></html>", System.Text.Encoding.UTF8, "text/html"),
                RequestMessage = request,
            });
        }

        return base.SendAsync(request, cancellationToken);
    }
}

/// <summary>A real station (encrypted SQLite file, outbox, sync engine, local API) talking to the in-memory API.</summary>
public sealed class StationHarness : IAsyncDisposable
{
    private StationHarness(LocalFirstGymApi api, NetworkSwitch network, GymApiClient remote, string name, string folder)
    {
        Api = api;
        Network = network;
        Remote = remote;
        Name = name;
        Folder = folder;
    }

    public LocalFirstGymApi Api { get; }

    public NetworkSwitch Network { get; }

    /// <summary>The station's own connection to the server (the sync transport).</summary>
    public GymApiClient Remote { get; }

    public string Name { get; }

    public string Folder { get; }

    public ModelScope Scope => Api.Store.Scope;

    public bool Offline
    {
        get => Network.Offline;
        set => Network.Offline = value;
    }

    public static string NewFolder() => Path.Combine(Path.GetTempPath(), "titanfit-station-" + Guid.NewGuid().ToString("N"));

    public static byte[] NewKey() => RandomNumberGenerator.GetBytes(32);

    public static async Task<StationHarness> OpenAsync(ApiFactory fx, ModelScope scope, string name, string? folder = null, byte[]? key = null)
    {
        folder ??= NewFolder();
        var network = new NetworkSwitch(fx.Server.CreateHandler());
        var remote = new GymApiClient(new HttpClient(network) { BaseAddress = fx.Server.BaseAddress });
        var api = await LocalFirstGymApi.OpenAsync(new LocalFirstOptions(
            Path.Combine(folder, StationStore.FileName(scope)), scope, new FixedStationKey(key ?? NewKey()), remote, LocalFirstOptions.AppPermissionFor(scope), fx.Time));
        api.StationName = name;
        return new StationHarness(api, network, remote, name, folder);
    }

    /// <summary>Logs in online and loads everything (the first sync of a new station).</summary>
    public async Task<StaffDto> LoginAsync(string username, string password)
    {
        var login = await Api.LoginAsync(username, password);
        Assert.True(await Api.EnsureInitialSyncAsync(), $"{Name}: the first sync did not finish");
        return login.Staff;
    }

    public async ValueTask DisposeAsync()
    {
        await Api.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
    }

    public void DeleteFiles()
    {
        if (Directory.Exists(Folder))
        {
            Directory.Delete(Folder, recursive: true);
        }
    }
}

/// <summary>Row by row comparison of a station's copy with the server's tables (the same canonical JSON per row).</summary>
public static class Compare
{
    public sealed record TableRows(string Table, IReadOnlyDictionary<string, string> Rows);

    /// <summary>The server's rows as the stations get them (H2: the fingerprint templates decrypted, like the change feed).</summary>
    public static async Task<IReadOnlyList<TableRows>> ServerAsync(ApiFactory fx, ModelScope scope)
    {
        await using var db = fx.CreateDbContext();
        return await RowsAsync(db, scope, fx.Services.GetRequiredService<Gym.Infrastructure.Storage.FingerprintCipher>());
    }

    public static async Task<IReadOnlyList<TableRows>> StationAsync(StationHarness station)
    {
        await using var db = station.Api.Store.CreateContext();
        return await RowsAsync(db, station.Scope);
    }

    /// <summary>Every row of every table of the scope, by key, as canonical JSON (the station's view of the columns).</summary>
    public static async Task<IReadOnlyList<TableRows>> RowsAsync(GymDbContext db, ModelScope scope, Gym.Infrastructure.Storage.FingerprintCipher? cipher = null)
    {
        var result = new List<TableRows>();
        foreach (var table in SyncTables.For(scope))
        {
            var entityType = table.EntityType(db);
            var columns = SyncTables.Columns(entityType);
            var key = entityType.FindPrimaryKey()!.Properties.Single();
            var rows = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var row in await table.AllAsync(db, CancellationToken.None))
            {
                SyncTables.ToStationView(row, cipher);
                var entry = db.Entry(row);
                rows[KeyText(entry.Property(key.Name).CurrentValue!)] = RowCodec.Encode(entry, table, columns).GetRawText();
            }

            db.ChangeTracker.Clear();
            result.Add(new TableRows(table.Name, rows));
        }

        return result;
    }

    /// <summary>Asserts the station holds exactly the server's rows; returns how many rows were compared.</summary>
    public static async Task<int> AssertSameAsync(ApiFactory fx, StationHarness station)
    {
        var server = await ServerAsync(fx, station.Scope);
        var local = await StationAsync(station);
        var compared = 0;
        foreach (var expected in server)
        {
            var actual = local.Single(t => t.Table == expected.Table);
            var missing = expected.Rows.Keys.Except(actual.Rows.Keys).ToList();
            var extra = actual.Rows.Keys.Except(expected.Rows.Keys).ToList();
            Assert.True(missing.Count == 0 && extra.Count == 0,
                $"{station.Name} {expected.Table}: missing rows [{string.Join(", ", missing.Take(10))}], extra rows [{string.Join(", ", extra.Take(10))}]");
            foreach (var (key, json) in expected.Rows)
            {
                Assert.True(json == actual.Rows[key], $"{station.Name} {expected.Table} row {key} differs:\n server  {json}\n station {actual.Rows[key]}");
                compared++;
            }
        }

        return compared;
    }

    public static string KeyText(object key) => key switch
    {
        Guid id => id.ToString("D"),
        IFormattable number => number.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
        _ => key.ToString() ?? "",
    };
}
