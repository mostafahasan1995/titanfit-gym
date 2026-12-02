using Microsoft.AspNetCore.Http.Connections.Client;

namespace Gym.Client;

/// <summary>
/// The HTTP settings of a Reception or Cafeteria PC (local-first, docs/PLAN.md "Local-first storage and sync"): a server
/// that does not take the connection fails after <see cref="ConnectTimeout"/> (3 s, owner 2026-12-02) instead of the
/// system's TCP timeout (about 21 s on Windows), so the PC counts as offline quickly and the change waits on it; a
/// server that is reached but answers slowly still gets <see cref="RequestTimeout"/> (10 s).
/// </summary>
public static class StationHttp
{
    /// <summary>The longest wait for the TCP (and TLS) connection to the server.</summary>
    public static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(3);

    /// <summary>The longest wait for a whole request (a slow answer from a server that was reached).</summary>
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);

    /// <summary>A handler with the 3-second connect timeout.</summary>
    public static SocketsHttpHandler CreateHandler() => new() { ConnectTimeout = ConnectTimeout };

    /// <summary>A client for the server at <paramref name="baseAddress"/> (the handler is disposed with it).</summary>
    public static HttpClient CreateClient(Uri baseAddress, TimeSpan? timeout = null)
    {
        ArgumentNullException.ThrowIfNull(baseAddress);
        return new HttpClient(CreateHandler()) { BaseAddress = baseAddress, Timeout = timeout ?? RequestTimeout };
    }

    /// <summary>The live connection (SignalR): its connect step (the negotiate request and the transport) uses the same handler.</summary>
    public static void ConfigureLive(HttpConnectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.HttpMessageHandlerFactory = _ => CreateHandler();
    }
}
