using System.Reflection;
using System.Runtime.ExceptionServices;

namespace Gym.Client;

/// <summary>
/// Runs a call to the server when it can be reached. A station's sync engine is one (<c>Gym.Station.SyncEngine</c>): it gets
/// the login a server token first (a login made offline on the PC signs in on the server now), renews an expired token once,
/// and marks the PC online or offline by the answer; with no server it throws <see cref="GymApiException"/> <c>offline</c>
/// (503).
/// </summary>
public interface IOnlineGate
{
    Task<T> OnlineAsync<T>(Func<CancellationToken, Task<T>> call, CancellationToken ct = default);
}

/// <summary>
/// v0.8 part 4 (docs/PLAN.md "v0.8", part 4): the server's whole <see cref="IGymApi"/> for the pages that work on the
/// server's data on a station PC (the Reception app's Management group: the Admin pages). Every call goes straight to the
/// server (<c>server</c>, never the station's local copy) through the <see cref="IOnlineGate"/>, so the token, its renewal
/// and the online / offline state are the station's. Properties, events and the methods that do not return a task are
/// passed on as they are. Built at run time (<see cref="DispatchProxy"/>), so it follows <see cref="IGymApi"/> without a
/// copy of each method.
/// </summary>
public class OnlineGymApi : DispatchProxy
{
    private static readonly MethodInfo WrapMethod =
        typeof(OnlineGymApi).GetMethod(nameof(Wrap), BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new InvalidOperationException("OnlineGymApi.Wrap is missing.");

    private IGymApi? server;
    private IOnlineGate? gate;

    /// <summary>The <see cref="IGymApi"/> that sends every call to <paramref name="server"/> through <paramref name="gate"/>.</summary>
    public static IGymApi Create(IGymApi server, IOnlineGate gate)
    {
        ArgumentNullException.ThrowIfNull(server);
        ArgumentNullException.ThrowIfNull(gate);
        var proxy = Create<IGymApi, OnlineGymApi>();
        var self = (OnlineGymApi)(object)proxy;
        self.server = server;
        self.gate = gate;
        return proxy;
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(targetMethod);
        var type = targetMethod.ReturnType;
        if (type == typeof(Task))
        {
            return Gate.OnlineAsync(
                async _ =>
                {
                    await ((Task)Call(targetMethod, args)!).ConfigureAwait(false);
                    return true;
                },
                TokenOf(args));
        }

        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>))
        {
            return WrapMethod.MakeGenericMethod(type.GetGenericArguments()[0]).Invoke(this, [targetMethod, args]);
        }

        // AccessToken, BaseAddress, SessionExpired, Logout: the server client's own.
        return Call(targetMethod, args);
    }

    private IOnlineGate Gate => gate ?? throw new InvalidOperationException("Create the API with OnlineGymApi.Create.");

    private Task<T> Wrap<T>(MethodInfo method, object?[]? args) =>
        Gate.OnlineAsync(_ => (Task<T>)Call(method, args)!, TokenOf(args));

    /// <summary>Calls the server client's method; its own exception comes out as it is (not wrapped by reflection).</summary>
    private object? Call(MethodInfo method, object?[]? args)
    {
        var target = server ?? throw new InvalidOperationException("Create the API with OnlineGymApi.Create.");
        try
        {
            return method.Invoke(target, args);
        }
        catch (TargetInvocationException e) when (e.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(e.InnerException).Throw();
            throw;
        }
    }

    /// <summary>The call's cancellation token (the last parameter of the API's methods), or none.</summary>
    private static CancellationToken TokenOf(object?[]? args)
    {
        if (args is null)
        {
            return CancellationToken.None;
        }

        for (var i = args.Length - 1; i >= 0; i--)
        {
            if (args[i] is CancellationToken token)
            {
                return token;
            }
        }

        return CancellationToken.None;
    }
}
