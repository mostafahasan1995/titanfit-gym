using Gym.Client.Discovery;

namespace Gym.Station;

/// <summary>
/// H2, LAN discovery on a station (docs/PLAN.md "Dynamic staff, lists and network (H2)"): once the app gives the server's
/// id (station.json, <see cref="ServerId"/>; learned from <c>/health</c> after the first successful sync when unknown), a
/// server that cannot be reached is retried every 5 s and searched on the LAN by its id (at most every 10 s); when it
/// answers at another address the API and the live connection move there and <see cref="ServerLocated"/> tells the app
/// to save it in station.json. Nothing happens until the app sets <see cref="ServerId"/> (also to null).
/// </summary>
public sealed partial class LocalFirstGymApi
{
    private ServerLocator? locator;
    private Func<Uri, ILiveConnection>? liveForAddress;
    private bool lanEnabled;
    private int identifying;

    public event EventHandler<ServerLocation>? ServerLocated;

    /// <summary>How servers are found on the LAN (the tests give a fake).</summary>
    public IServerDiscovery Discovery { get; set; } = new LanDiscovery();

    /// <summary>How a found address is checked before it is used (<c>/health</c>; the tests give a fake).</summary>
    public Func<Uri, CancellationToken, Task<HealthResponse>> Probe { get; set; } = ProbeAsync;

    public Guid? ServerId
    {
        get => Locator.ServerId;
        set
        {
            lanEnabled = true;
            Locator.ServerId = value;
            engine.QuickRetry = value is not null;
        }
    }

    private ServerLocator Locator => locator ??= new ServerLocator(new Indirect(this), (url, c) => Probe(url, c), time);

    public ILiveConnection WrapLive(ILiveConnection server, Func<Uri, ILiveConnection> forAddress)
    {
        ArgumentNullException.ThrowIfNull(forAddress);
        liveForAddress = forAddress;
        return WrapLive(server);
    }

    /// <summary>
    /// Looks for the server on the LAN by its id (the engine calls it after a round that could not reach the server); true
    /// when it answered at another address, which is used from now on.
    /// </summary>
    public async Task<bool> RelocateAsync(CancellationToken ct = default)
    {
        if (!lanEnabled || Locator.ServerId is not { } id)
        {
            return false;
        }

        var url = await Locator.RelocateAsync(remote.BaseAddress, ct);
        if (url is null)
        {
            return false;
        }

        remote.ChangeServer(url);
        if (live is not null && liveForAddress is not null)
        {
            live.ChangeServer(liveForAddress(url));
        }

        System.Diagnostics.Trace.TraceInformation($"Station: the server {id} was found at {url}.");
        ServerLocated?.Invoke(this, new ServerLocation(url, id));
        return true;
    }

    /// <summary>Called once when the API opens (OpenAsync).</summary>
    private void AttachNetwork()
    {
        engine.ServerLost = RelocateAsync;
        engine.Applied += (_, _) => _ = IdentifyServerAsync();
    }

    /// <summary>The server's id is not known yet (a PC set up before H2): ask <c>/health</c> once after a successful sync.</summary>
    private async Task IdentifyServerAsync()
    {
        if (!lanEnabled || Locator.ServerId is not null || remote.BaseAddress is not { } url || Interlocked.Exchange(ref identifying, 1) == 1)
        {
            return;
        }

        try
        {
            if ((await remote.GetHealthAsync()).ServerId is { } id)
            {
                ServerId = id;
                ServerLocated?.Invoke(this, new ServerLocation(url, id));
                return;
            }
        }
#pragma warning disable CA1031 // Tried again after the next successful sync.
        catch (Exception e)
#pragma warning restore CA1031
        {
            System.Diagnostics.Trace.TraceWarning($"Station: the server's id could not be read: {e.Message}");
        }

        Interlocked.Exchange(ref identifying, 0);
    }

    private static async Task<HealthResponse> ProbeAsync(Uri url, CancellationToken ct)
    {
        using var http = StationHttp.CreateClient(url, TimeSpan.FromSeconds(4));
        return await new GymApiClient(http).GetHealthAsync(ct);
    }

    /// <summary>Uses the API's <see cref="Discovery"/> at the time of each search (it may be replaced after the start).</summary>
    private sealed class Indirect(LocalFirstGymApi api) : IServerDiscovery
    {
        public Task<IReadOnlyList<DiscoveredServer>> DiscoverAsync(TimeSpan? wait = null, CancellationToken ct = default) => api.Discovery.DiscoverAsync(wait, ct);
    }
}
