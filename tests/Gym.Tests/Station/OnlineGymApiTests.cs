using System.Net;
using Gym.Client;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Tests.Station;

/// <summary>
/// v0.8 part 4: the server's API of a station for its Management pages (<see cref="OnlineGymApi"/>): every call goes to the
/// server through the station's online gate (token, renewal, offline), with the server's answer or error as it is.
/// </summary>
public sealed class OnlineGymApiTests
{
    [Fact]
    public async Task Every_call_goes_through_the_gate_to_the_server_and_returns_its_answer()
    {
        var server = new SampleGymApi(new DateOnly(2026, 12, 10));
        await server.LoginAsync(SampleGymApi.UsernameFor(StaffRole.Reception), SampleGymApi.SamplePassword);
        var gate = new Gate();
        var api = OnlineGymApi.Create(server, gate);

        Assert.Equal((await server.GetPlansAsync()).Select(p => p.Id), (await api.GetPlansAsync()).Select(p => p.Id));
        Assert.Equal(1, gate.Calls);
        await api.ChangePasswordAsync(SampleGymApi.SamplePassword, "a new one"); // a call without an answer (Task)
        Assert.Equal(2, gate.Calls);
        Assert.True((await api.GetMyAccessAsync()).Allows(PermissionNames.CheckIn));
        Assert.Equal(3, gate.Calls);

        // Properties are the server client's own, without the gate.
        Assert.Equal(server.AccessToken, api.AccessToken);
        Assert.Equal(server.BaseAddress, api.BaseAddress);
        Assert.Equal(3, gate.Calls);
    }

    [Fact]
    public async Task The_calls_cancellation_token_reaches_the_gate()
    {
        var gate = new Gate();
        var api = OnlineGymApi.Create(new SampleGymApi(new DateOnly(2026, 12, 10)), gate);
        using var cancel = new CancellationTokenSource();

        await api.GetPlansAsync(ct: cancel.Token);

        Assert.Equal(cancel.Token, gate.LastToken);
    }

    [Fact]
    public async Task Without_a_server_the_gates_offline_comes_out_and_the_server_is_not_called()
    {
        var server = new SampleGymApi(new DateOnly(2026, 12, 10));
        await server.LoginAsync(SampleGymApi.UsernameFor(StaffRole.Reception), SampleGymApi.SamplePassword);
        var api = OnlineGymApi.Create(server, new Gate { Offline = true });

        var offline = await Assert.ThrowsAsync<GymApiException>(() => api.CreatePlanAsync(new SavePlanRequest(9, 4m)));
        Assert.Equal((HttpStatusCode.ServiceUnavailable, "offline"), (offline.StatusCode, offline.Code));
        Assert.DoesNotContain(await server.GetPlansAsync(includeInactive: true), p => p.Days == 9);
        await Assert.ThrowsAsync<GymApiException>(() => api.ChangePasswordAsync(SampleGymApi.SamplePassword, "x"));
    }

    [Fact]
    public async Task The_servers_own_refusal_comes_out_as_it_is_not_wrapped()
    {
        var server = new SampleGymApi(new DateOnly(2026, 12, 10));
        await server.LoginAsync(SampleGymApi.UsernameFor(StaffRole.Reception), SampleGymApi.SamplePassword);
        var api = OnlineGymApi.Create(server, new Gate());

        // Thrown at once by the method (not inside its task): still the server's exception.
        var wrong = await Assert.ThrowsAsync<GymApiException>(() => api.ChangePasswordAsync("not it", "x"));
        Assert.Equal("wrong_password", wrong.Code);
        var missing = await Assert.ThrowsAsync<GymApiException>(() => api.ResolveAlertAsync(987_654));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    /// <summary>A station's online gate: counts the calls, or answers "offline" like a station without its server.</summary>
    private sealed class Gate : IOnlineGate
    {
        public int Calls { get; private set; }

        public CancellationToken LastToken { get; private set; }

        public bool Offline { get; init; }

        public async Task<T> OnlineAsync<T>(Func<CancellationToken, Task<T>> call, CancellationToken ct = default)
        {
            Calls++;
            LastToken = ct;
            if (Offline)
            {
                throw new GymApiException(HttpStatusCode.ServiceUnavailable, "offline", "The server cannot be reached.");
            }

            return await call(ct);
        }
    }
}
