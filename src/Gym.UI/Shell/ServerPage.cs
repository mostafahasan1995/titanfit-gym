using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Gym.Client;
using Gym.UI.Controls;

namespace Gym.UI.Shell;

/// <summary>
/// v0.8 part 4 (docs/PLAN.md "v0.8", part 4): a page that works on the server's data inside a station app, the Admin pages
/// of the Reception app's Management group. It holds the page itself (built once, with <see cref="PageContext.ForServer"/>,
/// so its <c>Context.Api</c> goes straight to the server, never to this PC's copy) and shows it while the server answers.
/// While the server cannot be reached (the station is offline, or the page's own calls find no server) it shows
/// "Needs a connection to the server" with Try again instead of an error, and the page comes back by itself, loaded again,
/// when the station is online again. Everything else (refusals, errors) is the page's own, as in the Admin app.
/// </summary>
public sealed class ServerPage : UserControl, IShellPage
{
    private readonly PageContext station;
    private readonly EmptyState offline;
    private readonly Button retry;
    private bool loading;

    public ServerPage(PageContext context, Func<PageContext, FrameworkElement> create)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(create);
        station = context;
        ServerContext = context.ForServer();
        Page = create(ServerContext);

        // The shell lets the page area scroll below the page's own minimum size.
        MinWidth = Page.MinWidth;
        MinHeight = Page.MinHeight;

        retry = new Button { MinWidth = 160 };
        retry.SetResourceReference(StyleProperty, "Button.Primary");
        retry.Click += async (_, _) => await RetryAsync().ConfigureAwait(true);
        offline = new EmptyState { Icon = UiIcons.WifiOff, Content = retry, Visibility = Visibility.Collapsed };
        var root = new Grid();
        root.Children.Add(Page);
        root.Children.Add(offline);
        Content = root;
        ApplyLanguage();

        if (context.Sync is { } sync)
        {
            // Raised by the sync engine on its own thread.
            PropertyChangedEventManager.AddHandler(sync, OnSyncChanged, nameof(ISyncStatus.IsOnline));
        }
    }

    /// <summary>The context the page got: the same login and window, the server's API.</summary>
    public PageContext ServerContext { get; }

    /// <summary>The Admin page itself.</summary>
    public FrameworkElement Page { get; }

    /// <summary>True while "Needs a connection to the server" is shown instead of the page.</summary>
    public bool IsOffline => offline.Visibility == Visibility.Visible;

    public async Task OnShownAsync(CancellationToken cancellationToken)
    {
        if (station.Sync is { IsOnline: false })
        {
            ShowOffline();
            return;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(true);
    }

    public void OnLanguageChanged()
    {
        ApplyLanguage();
        (Page as IShellPage)?.OnLanguageChanged();
    }

    public void OnThemeChanged() => (Page as IShellPage)?.OnThemeChanged();

    /// <summary>Shows the page and loads it from the server; a server that cannot be reached shows the offline state. True when loaded.</summary>
    private async Task<bool> LoadAsync(CancellationToken cancellationToken)
    {
        loading = true;
        try
        {
            ShowPage();
            if (Page is IShellPage page)
            {
                await page.OnShownAsync(cancellationToken).ConfigureAwait(true);
            }

            return true;
        }
        catch (Exception ex) when (ErrorText.IsConnectionFailure(ex, cancellationToken))
        {
            ShowOffline();
            return false;
        }
        finally
        {
            loading = false;
        }
    }

    /// <summary>Try again: asks the server now (also while the station still thinks it is offline).</summary>
    private async Task RetryAsync()
    {
        if (loading)
        {
            return;
        }

        retry.IsEnabled = false;
        try
        {
            await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // A refusal or an error of the page itself is shown like the shell does.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            if (!ErrorText.IsSessionExpired(ex))
            {
                station.Ui.ShowError(ex);
            }
        }
        finally
        {
            retry.IsEnabled = true;
        }
    }

    private void ShowPage()
    {
        offline.Visibility = Visibility.Collapsed;
        Page.Visibility = Visibility.Visible;
    }

    private void ShowOffline()
    {
        Page.Visibility = Visibility.Collapsed;
        offline.Visibility = Visibility.Visible;
    }

    /// <summary>
    /// The station went offline while the page is on screen: the offline state (the page and what was typed stay behind
    /// it). It is online again: the page comes back, loaded again from the server.
    /// </summary>
    private void OnSyncChanged(object? sender, PropertyChangedEventArgs e) => _ = Dispatcher.InvokeAsync(async () =>
    {
        if (station.Sync is not { } sync)
        {
            return;
        }

        var change = OnConnection(sync.IsOnline, IsOffline, IsVisible, loading);
        if (change == ServerPageChange.ShowOffline)
        {
            ShowOffline();
        }
        else if (change == ServerPageChange.Reload)
        {
            try
            {
                await LoadAsync(CancellationToken.None).ConfigureAwait(true);
            }
#pragma warning disable CA1031 // A refusal or an error of the page itself is shown like the shell does.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                if (!ErrorText.IsSessionExpired(ex))
                {
                    station.Ui.ShowError(ex);
                }
            }
        }
    });

    /// <summary>
    /// What the page does when the station's connection changes: nothing while it is not on screen or still loading; the
    /// offline state when the station went offline; the page again, loaded from the server, when it is back online.
    /// </summary>
    public static ServerPageChange OnConnection(bool online, bool showingOffline, bool onScreen, bool loading) =>
        !onScreen || loading ? ServerPageChange.None
        : !online && !showingOffline ? ServerPageChange.ShowOffline
        : online && showingOffline ? ServerPageChange.Reload
        : ServerPageChange.None;

    private void ApplyLanguage()
    {
        var language = UiLanguage.Current;
        offline.Title = NetworkText.NeedsServerTitle.For(language);
        offline.Text = NetworkText.NeedsServerText.For(language);
        retry.Content = NetworkText.TryAgain.For(language);
    }
}

/// <summary>What a <see cref="ServerPage"/> does when the station's connection changes (<see cref="ServerPage.OnConnection"/>).</summary>
public enum ServerPageChange
{
    None,
    ShowOffline,
    Reload,
}
