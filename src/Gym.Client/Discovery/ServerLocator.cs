namespace Gym.Client.Discovery;

/// <summary>
/// Finds a station's server again after its address changed (H2: a router or PC restart gave it another IP): asks the LAN
/// (<see cref="IServerDiscovery"/>) for the server with <see cref="ServerId"/> and checks the new address with
/// <c>/health</c> before it is used. At most one search every <see cref="MinInterval"/>.
/// </summary>
public sealed class ServerLocator(IServerDiscovery discovery, Func<Uri, CancellationToken, Task<HealthResponse>> probe, TimeProvider? time = null)
{
    /// <summary>Searches are at least this far apart (a discovery waits about 1.5 s).</summary>
    public static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(10);

    private readonly TimeProvider clock = time ?? TimeProvider.System;
    private readonly SemaphoreSlim gate = new(1, 1);
    private DateTimeOffset? lastSearch;

    /// <summary>The server to look for (station.json <c>serverId</c>); nothing is searched without it.</summary>
    public Guid? ServerId { get; set; }

    /// <summary>
    /// The server's new address when it answers elsewhere than <paramref name="current"/> and its <c>/health</c> there
    /// confirms the id; null otherwise (no id yet, searched a moment ago, not found, or found at the same address).
    /// </summary>
    public async Task<Uri?> RelocateAsync(Uri? current, CancellationToken ct = default)
    {
        if (ServerId is not { } wanted)
        {
            return null;
        }

        if (!await gate.WaitAsync(0, ct).ConfigureAwait(false))
        {
            return null;
        }

        try
        {
            var now = clock.GetUtcNow();
            if (lastSearch is { } last && now - last < MinInterval)
            {
                return null;
            }

            lastSearch = now;
            IReadOnlyList<DiscoveredServer> found;
            try
            {
                found = await discovery.DiscoverAsync(null, ct).ConfigureAwait(false);
            }
            catch (System.Net.Sockets.SocketException)
            {
                return null;
            }

            foreach (var server in found.Where(s => s.ServerId == wanted))
            {
                var url = server.Url;
                if (current is not null && SameServerAddress(url, current))
                {
                    // It answers at the address we use: the network is back or the HTTP server is restarting; just retry.
                    return null;
                }

                try
                {
                    var health = await probe(url, ct).ConfigureAwait(false);
                    if (health.ServerId is null || health.ServerId == wanted)
                    {
                        return url;
                    }
                }
#pragma warning disable CA1031 // Any failure of one candidate: try the next one.
                catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
#pragma warning restore CA1031
                {
                }
            }

            return null;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>The id of the server at <paramref name="url"/> (from <c>/health</c>), or null when it does not say.</summary>
    public async Task<Guid?> IdentifyAsync(Uri url, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(url);
        return (await probe(url, ct).ConfigureAwait(false)).ServerId;
    }

    /// <summary>The same host and port (a host name and its IP count as different: the name may point to the old PC).</summary>
    public static bool SameServerAddress(Uri a, Uri b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return string.Equals(a.Host, b.Host, StringComparison.OrdinalIgnoreCase) && a.Port == b.Port;
    }
}
