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
/// The login's permissions for the Reception pages: the shared <see cref="StationAccess"/> of the window (one per
/// <see cref="PageContext"/>; the sidebar hides the pages by it too), read again when a page opens and after a live change.
/// <see cref="Changed"/> tells the pages. When they cannot be read, the last ones stay.
/// </summary>
internal sealed class ReceptionAccess
{
    private static readonly ConditionalWeakTable<PageContext, ReceptionAccess> All = new();

    private readonly StationAccess shared;

    private ReceptionAccess(StationAccess shared)
    {
        this.shared = shared;
        shared.Changed += (_, e) => Changed?.Invoke(this, e);
    }

    /// <summary>Raised on the UI thread when what is allowed changed.</summary>
    public event EventHandler? Changed;

    public static ReceptionAccess For(PageContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return All.GetValue(context, c => new ReceptionAccess(StationAccess.For(c)));
    }

    public bool Allows(string name) => shared.Allows(name);

    /// <summary>Reads the permissions again; raises <see cref="Changed"/> when they changed. Never throws.</summary>
    public Task RefreshAsync(CancellationToken ct) => shared.RefreshAsync(ct);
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
