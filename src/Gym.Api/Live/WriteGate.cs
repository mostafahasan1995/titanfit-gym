namespace Gym.Api.Live;

/// <summary>
/// The server applies writes one request at a time (the gym has a few PCs; a write takes milliseconds). So the change
/// versions are committed in order: the change feed never commits a lower version after a station has read a higher one,
/// and no station can miss a change. After each write that worked the stations get <c>SyncChanged</c> and pull at once.
/// Reads (GET), the live hub, the backups, the updates and the messages (they may wait for Syriatel; their tables are not
/// synced) do not wait.
/// </summary>
internal sealed class WriteGate
{
    private readonly SemaphoreSlim gate = new(1, 1);

    public static bool IsWrite(HttpRequest request) =>
        !HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method) && !HttpMethods.IsOptions(request.Method)
        && !request.Path.StartsWithSegments("/hubs") && !request.Path.StartsWithSegments("/api/backups")
        && !request.Path.StartsWithSegments("/api/updates")
        && !request.Path.StartsWithSegments("/api/messages");

    public async Task InvokeAsync(HttpContext context, Func<Task> next, LiveUpdates live)
    {
        if (!IsWrite(context.Request))
        {
            await next();
            return;
        }

        await gate.WaitAsync(context.RequestAborted);
        try
        {
            await next();
        }
        finally
        {
            gate.Release();
        }

        if (context.Response.StatusCode < 400)
        {
            await live.SyncChangedAsync();
        }
    }
}
