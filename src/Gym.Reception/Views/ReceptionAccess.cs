using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Gym.Client;
using Gym.Contracts;
using Gym.Reception.Logic;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;

namespace Gym.Reception.Views;

/// <summary>
/// The login's permissions (H2: his position's set ± his overrides; one per <see cref="PageContext"/>): from the login,
/// read again with <c>GetMyAccessAsync</c> (this PC's copy, also offline) when a page opens and after a change on the
/// server (the live <c>PermissionsChanged</c> or <c>SyncChanged</c>, debounced). <see cref="Changed"/> tells the pages.
/// When they cannot be read, the last ones stay.
/// </summary>
internal sealed class ReceptionAccess
{
    private static readonly ConditionalWeakTable<PageContext, ReceptionAccess> All = new();

    private readonly PageContext context;
    private readonly DispatcherTimer liveRefresh;

    private ReceptionAccess(PageContext context)
    {
        this.context = context;
        liveRefresh = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        liveRefresh.Tick += async (_, _) =>
        {
            liveRefresh.Stop();
            await RefreshAsync(CancellationToken.None).ConfigureAwait(true);
        };
        var dispatcher = Dispatcher.CurrentDispatcher;
        context.Live.SyncChanged += _ => dispatcher.InvokeAsync(() =>
        {
            liveRefresh.Stop();
            liveRefresh.Start();
        });
        context.Live.PermissionsChanged += _ => dispatcher.InvokeAsync(() =>
        {
            liveRefresh.Stop();
            liveRefresh.Start();
        });
    }

    /// <summary>Raised on the UI thread when what is allowed changed.</summary>
    public event EventHandler? Changed;

    public static ReceptionAccess For(PageContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return All.GetValue(context, c => new ReceptionAccess(c));
    }

    public bool Allows(string name) => ReceptionPermissions.Allows(context.Session.Access, name);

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

        var changed = !ReceptionPermissions.Same(context.Session.Access, fresh);
        context.Session.Access = fresh;
        if (changed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}

/// <summary>
/// A sidebar page that needs a permission: when it is not allowed, the page's content is hidden and a clear message says
/// why (and who can change it); when it is allowed again, the content comes back.
/// </summary>
internal sealed class PageGate
{
    private readonly PageView page;
    private readonly string permission;
    private readonly LocalText area;
    private UIElement? original;
    private EmptyState? notice;

    public PageGate(PageView page, string permission, LocalText area)
    {
        ArgumentNullException.ThrowIfNull(page);
        this.page = page;
        this.permission = permission;
        this.area = area;
    }

    public ReceptionAccess Access => ReceptionAccess.For(page.Context);

    public bool IsAllowed => Access.Allows(permission);

    /// <summary>Reads the permissions and shows the page or the message. True when allowed.</summary>
    public async Task<bool> CheckAsync(CancellationToken ct)
    {
        await Access.RefreshAsync(ct).ConfigureAwait(true);
        return Apply();
    }

    /// <summary>Shows the page or the message for the permissions read last. True when allowed.</summary>
    public bool Apply()
    {
        var allowed = IsAllowed;
        if (notice is null)
        {
            if (allowed)
            {
                return true;
            }

            original = page.Content as UIElement;
            page.Content = null;
            notice = new EmptyState { Icon = UiIcons.Lock };
            var wrapper = new Grid();
            if (original is not null)
            {
                wrapper.Children.Add(original);
            }

            wrapper.Children.Add(notice);
            page.Content = wrapper;
        }

        if (original is not null)
        {
            original.Visibility = allowed ? Visibility.Visible : Visibility.Collapsed;
        }

        notice.Visibility = allowed ? Visibility.Collapsed : Visibility.Visible;
        ApplyLanguage();
        return allowed;
    }

    public void ApplyLanguage()
    {
        if (notice is null)
        {
            return;
        }

        var language = UiLanguage.Current;
        notice.Title = ReceptionHrText.NotAllowedTitle.For(language);
        notice.Text = ReceptionHrText.NotAllowedText.Format(language, area.For(language));
    }

    /// <summary>An action button the role may not use: disabled, the reason in its tool tip (also when disabled).</summary>
    public static void ApplyAction(Control button, bool allowed)
    {
        ArgumentNullException.ThrowIfNull(button);
        button.IsEnabled = allowed;
        ToolTipService.SetShowOnDisabled(button, true);
        button.ToolTip = allowed ? null : ReceptionHrText.ActionNotAllowed.For(UiLanguage.Current);
    }
}
