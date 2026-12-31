using System.Net;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using Gym.Client;
using Gym.Client.Discovery;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI.Station;

namespace Gym.UI.Shell;

/// <summary>
/// The one window of a TITANFIT app: login screen, then the <see cref="AppShell"/> with the app's pages, with the
/// <see cref="OverlayHost"/> (toasts, dialogs, busy) on top. Handles station.json, login and role check, logout,
/// a revoked login (401), server settings, the language switch and the theme switch.
/// </summary>
public sealed partial class StationWindow : Window
{
    /// <summary>
    /// The smallest window: below 1366 x 768 at 125 % (1093 x 614 logical px, minus the taskbar) the layout still fits;
    /// smaller windows scroll the page.
    /// </summary>
    public const double MinimumWidth = 900;
    public const double MinimumHeight = 520;

    private readonly StationServices services;
    private readonly ContentControl viewHost;
    private IGymApi api;
    private ILiveConnection? live;
    private DispatcherTimer? rateTimer;
    private PageContext? context;
    private bool noticeRunning;

    public StationWindow(AppDefinition app, StationServices services, AppLanguage? language = null, AppTheme? theme = null)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(services);
        App = app;
        this.services = services;
        Settings = services.Store.Load();
        UiLanguage.Current = language ?? Settings.Language;
        UiTheme.Current = theme ?? Settings.Theme;

        // Luxe design: this PC's motion and sound settings. Sounds only in the Reception and Cafeteria apps, never in the
        // smoke screenshots.
        Motion.Configure(Settings.ReducedMotion);
        SoundService.IsEnabled = app.HasSounds && !services.IsSample;
        SoundService.IsMuted = Settings.SoundMuted;

        SetResourceReference(StyleProperty, "Window.TitanFit");
        SetResourceReference(IconProperty, "Image.AppIcon");
        // Opens maximized on the monitor's work area (the taskbar stays visible); "restore" gives a large centred window.
        var work = SystemParameters.WorkArea;
        Width = Math.Max(MinimumWidth, Math.Round(work.Width * 0.9));
        Height = Math.Max(MinimumHeight, Math.Round(work.Height * 0.9));
        MinWidth = Math.Min(MinimumWidth, work.Width);
        MinHeight = Math.Min(MinimumHeight, work.Height);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowState = WindowState.Maximized;

        // The root carries the theme itself (not only the window), so it also renders on its own (smoke screenshots).
        viewHost = new ContentControl { Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        Overlay = new OverlayHost();
        Root = new Grid { UseLayoutRounding = true, SnapsToDevicePixels = true };
        Root.SetResourceReference(Panel.BackgroundProperty, "Brush.Background");
        Root.SetResourceReference(TextElement.ForegroundProperty, "Brush.Text");
        Root.SetResourceReference(TextElement.FontFamilyProperty, "Font.Body");
        TextElement.SetFontSize(Root, 14);
        TextOptions.SetTextFormattingMode(Root, TextFormattingMode.Ideal);
        NumberSubstitution.SetSubstitution(Root, NumberSubstitutionMethod.European);

        // The update notice is a row above everything, so its buttons also work while a dialog is open.
        Root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Root.RowDefinitions.Add(new RowDefinition());
        var backdrop = new Controls.Backdrop();
        Grid.SetRowSpan(backdrop, 2);
        Grid.SetRow(viewHost, 1);
        Grid.SetRow(Overlay, 1);
        Root.Children.Add(backdrop);
        Root.Children.Add(updateBar);
        Root.Children.Add(viewHost);
        Root.Children.Add(Overlay);
        UiTheme.Attach(Root);

        // Larger on big screens (same layout, drawn bigger), compact breakpoints on small ones.
        ScaledRoot = new UiScaleHost(Root) { Reference = app.ScaleReference };
        Content = ScaledRoot;

        api = services.CreateApi(Settings);
        api.SessionExpired += OnSessionExpired;
        AttachServerLocated(api);
        ApplyLanguageToRoot();
        TitleBarColors.Apply(this);
        ContentRendered += OnFirstRendered;
        ShowLogin(null);
        StartUpdateNotices();
    }

    public AppDefinition App { get; }

    /// <summary>This PC's settings as loaded or last saved.</summary>
    public StationSettings Settings { get; private set; }

    public IGymApi Api => api;

    /// <summary>The logged-in staff member, or null on the login screen.</summary>
    public UserSession? Session => context?.Session;

    public OverlayHost Overlay { get; }

    /// <summary>Everything inside the window, at design scale.</summary>
    public Grid Root { get; }

    /// <summary>The window content: <see cref="Root"/> scaled to the window size (rendered on its own by the smoke screenshots).</summary>
    public UiScaleHost ScaledRoot { get; }

    /// <summary>The login screen while it is shown.</summary>
    public LoginView? Login { get; private set; }

    /// <summary>The shell after login.</summary>
    public AppShell? Shell { get; private set; }

    /// <summary>The server picker while it is open (the smoke screenshots fill it in).</summary>
    public ServerPickerView? Picker { get; private set; }

    /// <summary>A Reception or Cafeteria PC (local-first): it finds its server on the LAN (H2).</summary>
    internal bool FindsServerOnLan => App.OpenLocalFirst is not null;

    internal bool IsSample => services.IsSample;

    /// <summary>Logs in; null when it worked, otherwise the message for the login card (wrong login, wrong role).</summary>
    public async Task<LocalText?> LogInAsync(string username, string password)
    {
        LoginResponse response;
        try
        {
            response = await api.LoginAsync(username, password).ConfigureAwait(true);
        }
        catch (GymApiException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            return CommonText.WrongLogin;
        }
        catch (GymApiException ex) when (ex.Code == "offline_login_unavailable")
        {
            return SyncText.OfflineLoginUnavailable;
        }

        if (!AppRoles.CanUse(App.App, response.Access ?? (response.Staff.Role == StaffRole.Admin ? AccessDto.Administrator : null)))
        {
            api.Logout();
            return AppRoles.DeniedMessage(App.App);
        }

        await StartSessionAsync(response, username).ConfigureAwait(true);
        return null;
    }

    /// <summary>First run (Admin app): creates the first admin and logs in as him.</summary>
    public async Task<LocalText?> SetupFirstAdminAsync(SetupAdminRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        LoginResponse response;
        try
        {
            response = await api.SetupAdminAsync(request).ConfigureAwait(true);
        }
        catch (GymApiException ex) when (ex.Code == "already_set_up")
        {
            // The server setup wizard (or another PC) created the first admin meanwhile: sign in with it instead.
            Login?.ShowSignIn();
            return CommonText.AdminAlreadyExists;
        }

        await StartSessionAsync(response, request.Username).ConfigureAwait(true);
        return null;
    }

    /// <summary>Back to the login screen (Log out button, revoked login, changed server).</summary>
    public void ShowLogin(LocalText? notice)
    {
        Shell?.Close();
        Shell = null;
        context = null;
        StopLive();
        api.Logout();
        Overlay.CloseAll();
        Login = new LoginView(this, notice);
        viewHost.Content = Login;
        UpdateTitle();
        _ = Login.CheckServerAsync();
    }

    /// <summary>A1: the sections to choose this PC's from: this PC's copy, or the built-in ones before the first sync.</summary>
    private async Task<IReadOnlyList<SectionDto>> SectionsAsync()
    {
        try
        {
            if (await api.GetSectionsAsync().ConfigureAwait(true) is { Count: > 0 } known)
            {
                return known;
            }
        }
#pragma warning disable CA1031 // A new PC, or not signed in yet: the built-in sections.
        catch (Exception)
#pragma warning restore CA1031
        {
        }

        return StationSections.BuiltIn;
    }

    /// <summary>Opens the server settings dialog; saving a new server address goes back to the login screen.</summary>
    public async Task OpenServerSettingsAsync(bool firstRun)
    {
        if (Overlay.HasDialog)
        {
            return;
        }

        var view = new ServerSettingsView(
            services, Settings, App.App, App.DefaultStationName, FindsServerOnLan ? new Func<Task>(FindInsteadAsync) : null, FindsServerOnLan ? await SectionsAsync().ConfigureAwait(true) : null);
        var saved = await Overlay.ShowDialogAsync(new DialogRequest
        {
            Title = CommonText.ServerSettings,
            Message = firstRun ? CommonText.FirstRunText : null,
            Content = view,
            PrimaryText = CommonText.Save,
            SecondaryText = CommonText.Cancel,
            OnPrimary = view.TrySaveAsync,
            Width = 580,
        }).ConfigureAwait(true);
        if (!saved || view.Result is not { } updated)
        {
            return;
        }

        // H2: another address is another server: its id is learned again (the LAN search must not go back to the old one).
        await ApplySettingsAsync(updated, keepServerId: false, null).ConfigureAwait(true);
        Overlay.Toast(CommonText.SettingsSaved);
    }

    /// <summary>
    /// The server picker (H2 stage 2, Reception and Cafeteria): the servers that answer on the LAN with their PC name,
    /// address, gym and version, "Search again" and the address typed by hand. The choice (address and server id) is
    /// saved in station.json; another server than before means signing in again.
    /// </summary>
    public async Task OpenServerPickerAsync(bool firstRun)
    {
        if (Overlay.HasDialog)
        {
            return;
        }

        var view = new ServerPickerView(services, Settings);
        Picker = view;
        _ = view.SearchAsync();
        bool saved;
        try
        {
            saved = await Overlay.ShowDialogAsync(new DialogRequest
            {
                Title = NetworkText.PickerTitle,
                Message = firstRun ? NetworkText.PickerFirstRunText : NetworkText.PickerText,
                Content = view,
                PrimaryText = NetworkText.UseServer,
                SecondaryText = CommonText.Cancel,
                OnPrimary = view.TrySaveAsync,
                Width = 640,
            }).ConfigureAwait(true);
        }
        finally
        {
            if (ReferenceEquals(Picker, view))
            {
                Picker = null;
            }
        }

        if (!saved || view.Result is not { } updated)
        {
            return;
        }

        await ApplySettingsAsync(updated, keepServerId: true, null).ConfigureAwait(true);
        Overlay.Toast(NetworkText.ServerChosen.Format(UiLanguage.Current, BidiText.Ltr(Settings.ServerUri.Authority)));
    }

    /// <summary>
    /// The login screen could not reach the server (Reception, Cafeteria): asks the LAN. When the server with this PC's id
    /// answers at another address (a router or PC restart gave it a new one), this PC switches to it at once (station.json
    /// too) and the login screen says so: <see cref="ServerSearch.Moved"/>. Otherwise how many servers answered.
    /// </summary>
    internal async Task<(ServerSearch Result, int Found)> SearchServerAsync()
    {
        if (!FindsServerOnLan || services.IsSample)
        {
            return (ServerSearch.NotSearched, 0);
        }

        IReadOnlyList<DiscoveredServer> found;
        try
        {
            found = await services.DiscoverAsync(CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is System.Net.Sockets.SocketException or InvalidOperationException or ObjectDisposedException)
        {
            return (ServerSearch.NotFound, 0);
        }

        if (Settings.ServerId is not { } id)
        {
            return (ServerSearch.NotFound, found.Select(s => s.ServerId).Distinct().Count());
        }

        foreach (var url in found.Where(s => s.ServerId == id).Select(s => s.Url).Distinct())
        {
            if (ServerLocator.SameServerAddress(url, Settings.ServerUri))
            {
                continue;
            }

            try
            {
                var health = await services.TestServerAsync(url, CancellationToken.None).ConfigureAwait(true);
                if (health.ServerId is { } other && other != id)
                {
                    continue;
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or GymApiException or InvalidOperationException
                                           or System.Text.Json.JsonException)
            {
                continue;
            }

            var moved = Settings with { ServerUrl = url.GetLeftPart(UriPartial.Authority) };
            if (services.Store.Exists)
            {
                services.Store.TrySave(moved);
            }

            var address = BidiText.Ltr(url.Authority);
            await ApplySettingsAsync(moved, keepServerId: true, new LocalText(
                NetworkText.LoginMoved.Format(AppLanguage.English, address), NetworkText.LoginMoved.Format(AppLanguage.Arabic, address))).ConfigureAwait(true);
            return (ServerSearch.Moved, 1);
        }

        return (ServerSearch.NotFound, found.Select(s => s.ServerId).Distinct().Count());
    }

    /// <summary>The Server settings dialog's "Find the server": the picker opens in its place.</summary>
    private async Task FindInsteadAsync()
    {
        Overlay.CloseDialogs();
        await OpenServerPickerAsync(firstRun: false).ConfigureAwait(true);
    }

    /// <summary>
    /// New settings from the Server settings dialog, the picker or the LAN search. Another server address: the station's
    /// database is opened again for it and the login screen comes back (<paramref name="notice"/> on it when nobody was
    /// signed in). <paramref name="keepServerId"/>: the settings carry the new server's id (picker, LAN search).
    /// </summary>
    private async Task ApplySettingsAsync(StationSettings updated, bool keepServerId, LocalText? notice)
    {
        var serverChanged = updated.ServerUri != Settings.ServerUri;
        Settings = serverChanged && !keepServerId ? updated with { ServerId = null } : updated;
        Motion.Configure(Settings.ReducedMotion);
        if (serverChanged)
        {
            api.SessionExpired -= OnSessionExpired;
            if (api is ILocalFirstApi located)
            {
                located.ServerLocated -= OnServerLocated;
            }

            if (api is IAsyncDisposable old)
            {
                // A local-first station: its database is closed and opened again with the new server address.
                await old.DisposeAsync().ConfigureAwait(true);
            }

            api = services.CreateApi(Settings);
            api.SessionExpired += OnSessionExpired;
            AttachServerLocated(api);
            ShowLogin(context is null ? notice : CommonText.SignInAgainNewServer);
        }
        else
        {
            if (api is ILocalFirstApi same && Settings.ServerId is { } id && same.ServerId != id)
            {
                same.ServerId = id;
            }

            if (context is not null)
            {
                context.Station = Settings;
                Shell?.UpdateStation();
                if (api is ILocalFirstApi local)
                {
                    local.StationName = context.StationName;
                }
            }

            if (api is ILocalFirstApi placed)
            {
                // A1: another section: the open page shows its box and stock at once.
                var section = Settings.SectionOf(App.App);
                var moved = placed.SectionId != section;
                placed.SectionId = section;
                if (moved && Shell is { CurrentPage: { } page } open)
                {
                    await open.ShowPageAsync(page).ConfigureAwait(true);
                }
            }

            Login?.ApplyLanguage();
        }
    }

    /// <summary>The EN / عربي switch: flips the layout, updates every text and remembers the choice in station.json.</summary>
    public void SetLanguage(AppLanguage language)
    {
        if (UiLanguage.Current == language)
        {
            return;
        }

        UiLanguage.Current = language;
        ApplyLanguageToRoot();
        Login?.ApplyLanguage();
        Shell?.ApplyLanguage();
        UpdateTitle();
        Settings = Settings with { Language = language };
        if (!services.IsSample && services.Store.Exists)
        {
            services.Store.TrySave(Settings);
        }
    }

    /// <summary>
    /// The theme switch (header or login screen): swaps the colours at once (no restart), tells the pages and remembers
    /// the choice in station.json, like the language.
    /// </summary>
    public void SetTheme(AppTheme theme)
    {
        if (UiTheme.Current == theme)
        {
            return;
        }

        UiTheme.Current = theme;
        Shell?.ApplyTheme();
        Settings = Settings with { Theme = theme };
        if (context is not null)
        {
            context.Station = Settings;
        }

        if (!services.IsSample && services.Store.Exists)
        {
            services.Store.TrySave(Settings);
        }
    }

    /// <summary>
    /// The Sound / Muted button (Reception, Cafeteria): mutes or turns on the sounds at once and remembers it in
    /// station.json (<c>soundMuted</c>), like the theme.
    /// </summary>
    public void SetMuted(bool muted)
    {
        SoundService.IsMuted = muted;
        if (Settings.SoundMuted == muted)
        {
            return;
        }

        Settings = Settings with { SoundMuted = muted };
        if (context is not null)
        {
            context.Station = Settings;
        }

        if (!services.IsSample && services.Store.Exists)
        {
            services.Store.TrySave(Settings);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        StopUpdateNotices();
        StopLive();
        if (api is IAsyncDisposable local)
        {
            // Stops the station's background sync (what waits stays in its outbox for the next start).
            _ = local.DisposeAsync().AsTask();
        }

        base.OnClosed(e);
    }

    private async Task StartSessionAsync(LoginResponse response, string username)
    {
        if (AppRoles.RemembersUsername(App.App) && !services.IsSample)
        {
            Settings = Settings with { LastUsername = username };
            if (services.Store.Exists)
            {
                services.Store.TrySave(Settings);
            }
        }

        StopLive();
        live = services.CreateLive(api);
        live.StatusChanged += OnLiveStatusChanged;
        live.ExchangeRateChanged += OnExchangeRateChanged;
        live.UpdateStarting += OnUpdateStarting;
        live.UpdateDownload += OnUpdateDownload;
        context = new PageContext(App, api, live, new UserSession(response), Settings, Overlay, services.IsSample)
        {
            StationSaver = SaveStationSettings,
            Sync = api is ILocalFirstApi localFirst ? localFirst.Sync : services.SampleSync,
        };
        if (api is ILocalFirstApi local)
        {
            local.StationName = context.StationName;
        }

        var shell = new AppShell(App, context);
        shell.LogoutRequested += (_, _) => ShowLogin(null);
        shell.ServerSettingsRequested += async (_, _) => await OpenServerSettingsAsync(firstRun: false).ConfigureAwait(true);
        shell.ServerPickerRequested += async (_, _) => await OpenServerPickerAsync(firstRun: false).ConfigureAwait(true);
        shell.LanguageRequested += (_, language) => SetLanguage(language);
        shell.ThemeRequested += (_, theme) => SetTheme(theme);
        shell.MuteRequested += (_, muted) => SetMuted(muted);
        shell.UpdateRequested += async (_, _) => await PressUpdateAsync().ConfigureAwait(true);
        shell.DownloadView.SizePressed += (_, _) =>
        {
            downloadNotice.ChangeSize();
            shell.DownloadView.Refresh();
        };
        shell.DownloadView.ClosePressed += (_, _) =>
        {
            downloadNotice.Close();
            shell.DownloadView.Refresh();
        };
        context.Session.AccessChanged += (_, _) => _ = Dispatcher.InvokeAsync(RefreshUpdateAsync);
        updateStatus = null;
        downloadNotice.Take(null);
        Login = null;
        Shell = shell;
        viewHost.Content = shell;
        shell.SetLiveStatus(live.Status);
        live.Connect();
        UpdateTitle();
        if (api is ILocalFirstApi station)
        {
            // A new PC copies the server's data once (with the photos); afterwards this is a quick sync in the background.
            var ready = await Overlay.RunBusyAsync(() => station.EnsureInitialSyncAsync(), SyncText.PreparingPc).ConfigureAwait(true);
            if (!ready)
            {
                Overlay.Toast(SyncText.FirstSyncFailed, ToastKind.Warning);
            }
            else if (string.IsNullOrEmpty(response.Token))
            {
                Overlay.Toast(SyncText.SignedInOffline, ToastKind.Warning);
            }
        }

        await ExchangeRates.Current.RefreshAsync(api).ConfigureAwait(true);
        StartRateTimer();
        await shell.ShowPageAsync(shell.FirstPage).ConfigureAwait(true);
        _ = ShowDailyNoticeAsync();
        _ = RefreshUpdateAsync();
    }

    /// <summary>
    /// The app's notice of the day (<see cref="AppDefinition.DailyNotice"/>), once per day on this PC: after the first login
    /// that may open its page, or in the morning on a PC left signed in overnight. It waits for an open dialog, and a failed
    /// load is tried again at the next timer tick.
    /// </summary>
    private async Task ShowDailyNoticeAsync()
    {
        if (services.IsSample || noticeRunning || Overlay.HasDialog || context is not { } current || Shell is not { } shell
            || App.DailyNotice is not { } source || !DailyNoticeRule.IsDue(Settings.NoticeDayOf(App.App), DateTime.Now)
            || App.Pages.FirstOrDefault(p => p.Id == source.PageId) is not { } page || !shell.CanOpen(page))
        {
            return;
        }

        noticeRunning = true;
        try
        {
            var notice = await source.LoadAsync(current).ConfigureAwait(true);
            if (!ReferenceEquals(context, current) || Overlay.HasDialog)
            {
                return;
            }

            Settings = Settings.WithNoticeDay(App.App, DailyNoticeRule.DayOf(DateTime.Now));
            current.Station = Settings;
            if (services.Store.Exists)
            {
                services.Store.TrySave(Settings);
            }

            if (notice is not null && await Overlay.ShowDialogAsync(notice.ToDialog()).ConfigureAwait(true) && ReferenceEquals(Shell, shell))
            {
                await shell.ShowPageAsync(page).ConfigureAwait(true);
            }
        }
#pragma warning disable CA1031 // A notice that cannot be loaded (the server is away) must not disturb the work: tried again later.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
        finally
        {
            noticeRunning = false;
        }
    }

    /// <summary>Reloads the exchange rate every few minutes (a rate from yesterday turns stale after midnight; a missed live event).</summary>
    private void StartRateTimer()
    {
        rateTimer?.Stop();
        if (services.IsSample)
        {
            return;
        }

        rateTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromMinutes(5) };
        rateTimer.Tick += async (_, _) =>
        {
            if (context is not null)
            {
                await ExchangeRates.Current.RefreshAsync(api).ConfigureAwait(true);
                await ShowDailyNoticeAsync().ConfigureAwait(true);
            }
        };
        rateTimer.Start();
    }

    private void OnExchangeRateChanged(ExchangeRateStatusDto status) =>
        _ = Dispatcher.InvokeAsync(() =>
        {
            if (context is not null)
            {
                ExchangeRates.Current.Set(status);
            }
        });

    /// <summary>A page changed a station setting (printer, camera): keep it here too, so a later save does not undo it.</summary>
    private bool SaveStationSettings(Func<StationSettings, StationSettings> change)
    {
        Settings = change(Settings);
        if (context is not null)
        {
            context.Station = Settings;
            Shell?.UpdateStation();
        }

        return services.IsSample || services.Store.TrySave(Settings);
    }

    private void StopLive()
    {
        if (live is null)
        {
            return;
        }

        var old = live;
        live = null;
        old.StatusChanged -= OnLiveStatusChanged;
        old.ExchangeRateChanged -= OnExchangeRateChanged;
        old.UpdateStarting -= OnUpdateStarting;
        old.UpdateDownload -= OnUpdateDownload;
        rateTimer?.Stop();
        rateTimer = null;
        ExchangeRates.Current.Set(null);
        _ = DisposeQuietlyAsync(old);
    }

    private static async Task DisposeQuietlyAsync(ILiveConnection connection)
    {
        try
        {
            await connection.StopAsync().ConfigureAwait(false);
            await connection.DisposeAsync().ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Closing a connection that is already broken is fine.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }

    private void OnLiveStatusChanged(LiveStatus status) =>
        _ = Dispatcher.InvokeAsync(() => Shell?.SetLiveStatus(status));

    private void AttachServerLocated(IGymApi current)
    {
        if (current is ILocalFirstApi local)
        {
            local.ServerLocated += OnServerLocated;
        }
    }

    /// <summary>
    /// H2: the station learned its server's id, or found the server at another address on the LAN (the API and the live
    /// connection already use it): station.json keeps both, so the next start goes straight there.
    /// </summary>
    private void OnServerLocated(object? sender, ServerLocation location) =>
        _ = Dispatcher.InvokeAsync(() =>
        {
            if (!ReferenceEquals(sender, api))
            {
                return;
            }

            Settings = Settings with { ServerUrl = location.Url.GetLeftPart(UriPartial.Authority), ServerId = location.ServerId };
            if (context is not null)
            {
                context.Station = Settings;
                Shell?.UpdateStation();
            }

            if (!services.IsSample && services.Store.Exists)
            {
                services.Store.TrySave(Settings);
            }
        });

    private void OnSessionExpired(object? sender, EventArgs e) =>
        _ = Dispatcher.InvokeAsync(() =>
        {
            if (context is not null)
            {
                ShowLogin(CommonText.SessionExpired);
            }
        });

    private async void OnFirstRendered(object? sender, EventArgs e)
    {
        ContentRendered -= OnFirstRendered;
        if (!services.IsSample && !services.Store.Exists)
        {
            // H2: a Reception or Cafeteria PC searches the LAN for the gym's server; the Admin app runs on the server PC.
            if (FindsServerOnLan)
            {
                await OpenServerPickerAsync(firstRun: true).ConfigureAwait(true);
            }
            else
            {
                await OpenServerSettingsAsync(firstRun: true).ConfigureAwait(true);
            }
        }
    }

    private void ApplyLanguageToRoot()
    {
        var language = UiLanguage.Current;
        Root.FlowDirection = language.ToFlowDirection();
        Root.Language = language.ToXmlLanguage();
    }

    private void UpdateTitle() => Title = $"TITANFIT · {App.AppName.For(UiLanguage.Current)}";
}

/// <summary>What the login screen's search for the server found (H2 stage 2).</summary>
internal enum ServerSearch
{
    /// <summary>The Admin app, or the smoke screenshots: no LAN search.</summary>
    NotSearched,

    /// <summary>This PC's server answered at a new address; the PC uses it now.</summary>
    Moved,

    /// <summary>This PC's server did not answer on the LAN (or its id is not known yet).</summary>
    NotFound,
}
