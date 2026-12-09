namespace Gym.Station;

/// <summary>v0.8: Reset data is the Admin app's (server only); a station passes it on when the server answers.</summary>
public sealed partial class LocalFirstGymApi
{
    public Task<ResetDataResultDto> ResetDataAsync(ResetDataRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.ResetDataAsync(request, c), ct);
}
