using Gym.Contracts;

namespace Gym.Client;

/// <summary>v0.8: Reset data (<c>POST /api/maintenance/reset-data</c>).</summary>
public sealed partial class GymApiClient
{
    public Task<ResetDataResultDto> ResetDataAsync(ResetDataRequest request, CancellationToken ct = default) =>
        PostAsync<ResetDataResultDto>("api/maintenance/reset-data", request, ct);
}
