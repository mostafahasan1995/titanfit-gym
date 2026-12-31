using System.Net.Http;
using Gym.Client;
using Gym.Client.Discovery;
using Gym.Client.Sample;
using Gym.UI.Station;

namespace Gym.UI.Shell;

/// <summary>Where a station gets its settings, API and live connection: the real server, or the in-memory sample.</summary>
public sealed class StationServices
{
    public required StationSettingsStore Store { get; init; }

    public required Func<StationSettings, IGymApi> CreateApi { get; init; }

    public required Func<IGymApi, ILiveConnection> CreateLive { get; init; }

    /// <summary>Calls <c>GET /health</c> on a server address (the "Test connection" button).</summary>
    public required Func<Uri, CancellationToken, Task<HealthResponse>> TestServerAsync { get; init; }

    /// <summary>
    /// Searches the LAN for TitanFit servers (H2 stage 2, the server picker and the login's search for a server that
    /// moved): about 1.5 s. The smoke screenshots answer with <see cref="SampleNetwork.Servers"/>.
    /// </summary>
    public Func<CancellationToken, Task<IReadOnlyList<DiscoveredServer>>> DiscoverAsync { get; init; } =
        ct => new LanDiscovery().DiscoverAsync(null, ct);

    /// <summary>The smoke screenshots: sample data, nothing saved, no hardware.</summary>
    public bool IsSample { get; init; }

    /// <summary>The smoke screenshots of a local-first app: the sync state shown (online, offline, needs attention).</summary>
    public SampleSyncStatus? SampleSync { get; init; }

    /// <summary>
    /// The normal run: <c>%ProgramData%\TitanFit\station.json</c> and the real server. A local-first app (Reception,
    /// Cafeteria) opens its own database (<see cref="AppDefinition.OpenLocalFirst"/>); its pages get the live events after
    /// the change is in that database.
    /// </summary>
    public static StationServices ForServer(string? settingsPath = null, AppDefinition? app = null) => new()
    {
        Store = new StationSettingsStore(settingsPath ?? StationSettingsStore.DefaultPath) { App = app?.App },
        CreateApi = settings =>
        {
            if (app?.OpenLocalFirst is not { } open)
            {
                return new GymApiClient(new HttpClient { BaseAddress = settings.ServerUri, Timeout = TimeSpan.FromSeconds(20) });
            }

            // H2: the station finds its server again on the LAN by this id when the address stops answering.
            var local = open(settings);
            local.ServerId = settings.ServerId;
            local.SectionId = settings.SectionOf(app.App);
            return local;
        },
        CreateLive = api =>
        {
            var address = api.BaseAddress ?? new Uri(StationSettings.DefaultServerUrl + "/");
            Func<Task<string?>> token = () => Task.FromResult(api.AccessToken);

            // Reception / Cafeteria: the live connection's connect step also gives up after 3 s (StationHttp); when the
            // server is found at another address the live connection moves there.
            return api is ILocalFirstApi local
                ? local.WrapLive(new GymLiveConnection(address, token, StationHttp.ConfigureLive), moved => new GymLiveConnection(moved, token, StationHttp.ConfigureLive))
                : new GymLiveConnection(address, token);
        },
        TestServerAsync = async (server, ct) =>
        {
            using var http = StationHttp.CreateClient(server, TimeSpan.FromSeconds(6));
            return await new GymApiClient(http).GetHealthAsync(ct).ConfigureAwait(false);
        },
    };

    /// <summary>The smoke screenshots: one <see cref="SampleGymApi"/> for everything, settings in a temp file never written.</summary>
    public static StationServices ForSample(SampleGymApi api, AppDefinition? app = null)
    {
        ArgumentNullException.ThrowIfNull(api);
        return new StationServices
        {
            SampleSync = app?.OpenLocalFirst is not null ? new SampleSyncStatus() : null,
            Store = new StationSettingsStore(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "titanfit-sample-station.json")),
            CreateApi = _ => api,
            CreateLive = _ => api.Live,
            TestServerAsync = (_, ct) => api.GetHealthAsync(ct),
            DiscoverAsync = _ => Task.FromResult(SampleNetwork.Servers),
            IsSample = true,
        };
    }
}
