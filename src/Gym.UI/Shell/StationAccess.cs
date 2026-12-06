using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Windows.Threading;
using Gym.Client;
using Gym.Contracts;

namespace Gym.UI.Shell;

/// <summary>
/// The login's permissions on a station (H2: his position's set ± his overrides; one per <see cref="PageContext"/>): from
/// the login, read again with <c>GetMyAccessAsync</c> (the PC's copy, also offline) when a page opens and after a change on
/// the server (the live <c>PermissionsChanged</c> or <c>SyncChanged</c>, debounced). <see cref="Changed"/> tells the sidebar
/// (it hides the pages the login may not open) and the pages (they hide or turn off the actions). When they cannot be
/// read, the last ones stay.
/// </summary>
public sealed class StationAccess
{
    private static readonly ConditionalWeakTable<PageContext, StationAccess> All = new();

    private readonly PageContext context;
    private readonly DispatcherTimer liveRefresh;

    private StationAccess(PageContext context)
    {
        this.context = context;
        liveRefresh = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        liveRefresh.Tick += async (_, _) =>
        {
            liveRefresh.Stop();
            await RefreshAsync(CancellationToken.None).ConfigureAwait(true);
        };
        var dispatcher = Dispatcher.CurrentDispatcher;
        context.Live.SyncChanged += _ => dispatcher.InvokeAsync(Later);
        context.Live.PermissionsChanged += _ => dispatcher.InvokeAsync(Later);
    }

    /// <summary>Raised on the UI thread when what is allowed changed.</summary>
    public event EventHandler? Changed;

    public static StationAccess For(PageContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return All.GetValue(context, c => new StationAccess(c));
    }

    public bool Allows(string name) => context.Session.Access.Allows(name);

    /// <summary>Reads the permissions again; raises <see cref="Changed"/> when they changed. Never throws.</summary>
    public async Task RefreshAsync(CancellationToken ct)
    {
        if (context.Session.IsAdmin)
        {
            return;
        }

        AccessDto fresh;
        try
        {
            fresh = await context.Api.GetMyAccessAsync(ct).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is GymApiException or HttpRequestException or TaskCanceledException or TimeoutException)
        {
            return; // offline or refused: keep the last ones read
        }

        var before = context.Session.Access;
        context.Session.Access = fresh;
        if (!PermissionCatalog.Names.All(name => before.Allows(name) == fresh.Allows(name)))
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Later()
    {
        liveRefresh.Stop();
        liveRefresh.Start();
    }
}
