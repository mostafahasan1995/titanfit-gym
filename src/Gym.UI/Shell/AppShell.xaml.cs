using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Gym.Client;
using Gym.Domain;

namespace Gym.UI.Shell;

/// <summary>
/// The shared TITANFIT window layout after login. The app's <see cref="AppDefinition.Pages"/> fill the sidebar;
/// each page view is built once per login (so a cart or a form keeps its state when you switch pages).
/// </summary>
public partial class AppShell : UserControl
{
    private readonly Dictionary<ShellPage, FrameworkElement> views = [];
    private readonly List<NavItem> navItems;
    private CancellationTokenSource? shownCancellation;
    private LiveStatus liveStatus = LiveStatus.Offline;
    private Currency? shownCurrency;

    // v0.8: the open sidebar group (one at a time; null: all closed).
    private string? openGroup;

    // The station's status chip: the changes waiting at the last update, and "Synced" shown until then.
    private int lastPending = -1;
    private DateTime syncedUntil = DateTime.MinValue;
    private System.Windows.Threading.DispatcherTimer? syncedTimer;

    internal AppShell(AppDefinition app, PageContext context)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(context);
        if (app.Pages.Count == 0)
        {
            throw new ArgumentException("An app needs at least one page.", nameof(app));
        }

        InitializeComponent();
        App = app;
        Context = context;
        TitleText.SizeChanged += (_, e) =>
        {
            if (e.WidthChanged)
            {
                FitTitle();
            }
        };
        navItems = app.Pages.Select((p, i) => new NavItem(i, p.Icon, p.Group?.Icon)).ToList();
        UpdateNavAccess();
        NavList.ItemsSource = navItems;

        // H2: the sidebar shows only the pages the login may open, and follows a change of his permissions.
        context.Session.AccessChanged += (_, _) => Dispatcher.InvokeAsync(OnAccessChanged);
        if (app.CanOpenPage is not null)
        {
            context.Live.PermissionsChanged += _ => Dispatcher.InvokeAsync(ReloadAccessAsync);
        }

        ThemeToggle.ThemeRequested += (_, theme) => ThemeRequested?.Invoke(this, theme);
        SoundButton.Visibility = app.HasSounds ? Visibility.Visible : Visibility.Collapsed;
        SoundButton.MuteRequested += (_, muted) => MuteRequested?.Invoke(this, muted);
        PropertyChangedEventManager.AddHandler(ExchangeRates.Current, OnRateChanged, string.Empty);
        if (context.Sync is { } sync)
        {
            // Raised by the sync engine on its own thread.
            PropertyChangedEventManager.AddHandler(sync, OnSyncChanged, string.Empty);

            // H2 stage 2: the status chip opens the server picker (the server moved, another server).
            LiveBorder.Cursor = System.Windows.Input.Cursors.Hand;
            LiveBorder.MouseLeftButtonUp += (_, _) => ServerPickerRequested?.Invoke(this, EventArgs.Empty);
        }

        ApplyLanguage();
    }

    /// <summary>The status chip was tapped (Reception, Cafeteria): open the server picker.</summary>
    internal event EventHandler? ServerPickerRequested;

    internal event EventHandler? LogoutRequested;

    internal event EventHandler? ServerSettingsRequested;

    internal event EventHandler<AppLanguage>? LanguageRequested;

    internal event EventHandler<AppTheme>? ThemeRequested;

    /// <summary>The Sound / Muted button: true = mute this PC.</summary>
    internal event EventHandler<bool>? MuteRequested;

    public AppDefinition App { get; }

    public PageContext Context { get; }

    /// <summary>The first sidebar page the login may open (the page shown after login).</summary>
    internal ShellPage FirstPage => App.Pages.FirstOrDefault(CanOpen) ?? App.Pages[0];

    /// <summary>The page on screen (null before the first one, or while an extra page such as the control gallery is shown).</summary>
    public ShellPage? CurrentPage { get; private set; }

    /// <summary>The view of the page on screen.</summary>
    public FrameworkElement? CurrentView => PageHost.Content as FrameworkElement;

    /// <summary>
    /// Shows a page (building it on first use) and runs its <see cref="IShellPage.OnShownAsync"/>.
    /// Returns the error when the page failed to build or load (it is also shown as a toast), otherwise null.
    /// </summary>
    internal async Task<Exception?> ShowPageAsync(ShellPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        shownCancellation?.Cancel();
        shownCancellation?.Dispose();
        shownCancellation = new CancellationTokenSource();
        var token = shownCancellation.Token;

        CurrentPage = page;
        var index = IndexOf(page);
        for (var i = 0; i < navItems.Count; i++)
        {
            navItems[i].IsActive = i == index;
        }

        // v0.8: the group of the page on screen opens by itself (the others close).
        openGroup = SidebarLayout.OpenFor(openGroup, page.Group?.Id);
        UpdateNavAccess();
        BringNavIntoView(index);

        UpdateHeader();
        try
        {
            if (!views.TryGetValue(page, out var view))
            {
                view = page.Create(Context);
                views[page] = view;
            }

            ShowView(view);
            if (view is IShellPage shown)
            {
                await shown.OnShownAsync(token).ConfigureAwait(true);
            }

            return null;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return null;
        }
#pragma warning disable CA1031 // A broken page must not take the app down: show the error and keep the shell.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            if (!ErrorText.IsSessionExpired(ex))
            {
                Context.Ui.Toast(ErrorText.PageFailed.Format(UiLanguage.Current, ErrorText.Describe(ex, UiLanguage.Current)), ToastKind.Error);
            }

            return ex;
        }
    }

    /// <summary>Updates every text after the language switch and tells the page views.</summary>
    internal void ApplyLanguage()
    {
        var language = UiLanguage.Current;
        AppNameText.Text = App.AppName.For(language);
        AutomationProperties.SetName(NavList, App.NavLabel.For(language));
        for (var i = 0; i < navItems.Count; i++)
        {
            navItems[i].Label = App.Pages[i].Label.For(language);
            navItems[i].GroupLabel = App.Pages[i].Group?.Label.For(language) ?? "";
        }

        UpdateStation();
        BidiText.SetText(StaffText, Context.Session.Staff.FullName);
        RoleText.Text = AppRoles.RoleName(Context.Session.Role).For(language);
        LogoutButton.Content = CommonText.LogOut.For(language);
        ServerButton.ToolTip = CommonText.ServerSettings.For(language);
        AutomationProperties.SetName(ServerButton, CommonText.ServerSettings.For(language));
        AutomationProperties.SetName(LanguageGroup, CommonText.Language.For(language));
        EnglishButton.IsChecked = language == AppLanguage.English;
        ArabicButton.IsChecked = language == AppLanguage.Arabic;
        UpdateHeader();
        SetLiveStatus(liveStatus);
        UpdateRate();
        UpdateSync();

        foreach (var view in views.Values.OfType<IShellPage>())
        {
            try
            {
                view.OnLanguageChanged();
            }
#pragma warning disable CA1031 // One page's text update must not stop the others.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                Context.Ui.ShowError(ex);
            }
        }
    }

    /// <summary>After the theme switch: tells the page views (the switch and every DynamicResource follow by themselves).</summary>
    internal void ApplyTheme()
    {
        foreach (var view in views.Values.OfType<IShellPage>())
        {
            try
            {
                view.OnThemeChanged();
            }
#pragma warning disable CA1031 // One page's redraw must not stop the others.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                Context.Ui.ShowError(ex);
            }
        }

        // A view that is not a sidebar page (the control gallery of the smoke screenshots).
        if (CurrentView is { } current && current is IShellPage extra && !views.ContainsValue(current))
        {
            extra.OnThemeChanged();
        }
    }

    /// <summary>Shows the station name from the settings (after the server settings were saved).</summary>
    internal void UpdateStation() => BidiText.SetText(StationText, Context.StationName);

    /// <summary>The status light in the header.</summary>
    internal void SetLiveStatus(LiveStatus status)
    {
        liveStatus = status;
        if (Context.Sync is not null)
        {
            UpdateSync();
            return;
        }

        var (brush, text) = status switch
        {
            LiveStatus.Connected => ("Good", CommonText.LiveConnected),
            LiveStatus.Connecting => ("Warning", CommonText.LiveConnecting),
            LiveStatus.Reconnecting => ("Warning", CommonText.LiveReconnecting),
            _ => ("Bad", CommonText.LiveOffline),
        };
        SetChip(ChipLook.Plain, "Brush." + brush, null);
        LiveText.Text = text.For(UiLanguage.Current);
        LiveShortText.Text = LiveText.Text;
    }

    /// <summary>
    /// A local-first station (Reception, Cafeteria): the status chip says online / offline and how many changes wait on
    /// this PC; the banner says the PC works offline and how many changes the server refused (with the list).
    /// </summary>
    internal void UpdateSync()
    {
        if (Context.Sync is not { } sync)
        {
            return;
        }

        var language = UiLanguage.Current;
        var online = sync.IsOnline || (liveStatus == LiveStatus.Connected && sync.PendingCount == 0);
        var pending = sync.PendingCount;

        // Luxe design: the moment the changes waiting reach the server, the chip turns green ("Synced · online") with a
        // light glass tone, then goes back to "Online" (2.5 s; it stays in the sample of the smoke screenshots).
        if (online && pending == 0 && lastPending > 0)
        {
            syncedUntil = Context.IsSample ? DateTime.MaxValue : DateTime.UtcNow.AddSeconds(2.5);
            SoundService.Play(UiSound.SyncDone);
            Motion.Bump(LiveBorder, 1.04, 140, 600);
            Motion.Flash(LiveGlow, 1, 140, 1200);
            if (!Context.IsSample)
            {
                syncedTimer?.Stop();
                syncedTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2.6) };
                syncedTimer.Tick += (_, _) =>
                {
                    syncedTimer?.Stop();
                    UpdateSync();
                };
                syncedTimer.Start();
            }
        }
        else if (!online || pending > 0)
        {
            syncedUntil = DateTime.MinValue;
        }

        if (pending > lastPending && lastPending >= 0 && !online)
        {
            // One more waiting: the amber chip nods.
            Motion.Bump(LiveBorder, 1.04, 120, 500);
        }

        lastPending = pending;

        // H2 stage 2: the state ("Reconnecting…" right after the server stopped answering, then "Offline · N waiting")
        // and a second line with the last sync, or since when changes wait.
        var state = SyncChip.StateOf(online, sync.IsSyncing, pending, sync.LastSyncAt, DateTime.UtcNow, DateTime.UtcNow < syncedUntil);
        var chip = SyncChip.For(state, pending, sync.LastSyncAt, sync.OldestPendingAt, language);
        switch (state)
        {
            case SyncChipState.Offline:
                SetChip(ChipLook.Warning, "Brush.Warning", UiIcons.WifiOff);
                break;
            case SyncChipState.Reconnecting:
                SetChip(ChipLook.Tinted, "Brush.Accent", UiIcons.Sync);
                break;
            case SyncChipState.Sending:
                SetChip(ChipLook.Tinted, "Brush.Accent", UiIcons.Sync);
                break;
            case SyncChipState.JustSynced:
                SetChip(ChipLook.Good, "Brush.Good", UiIcons.Check);
                break;
            default:
                SetChip(ChipLook.Plain, "Brush.Good", null);
                break;
        }

        LiveText.Text = chip.Text;
        LiveSubText.Text = chip.SubText;
        LiveSubText.Visibility = Visibility.Visible;
        // Compact (narrow window): only the number of changes waiting next to the light.
        LiveShortText.Text = pending > 0 ? pending.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
        var lastSync = sync.LastSyncAt is { } at ? SyncText.LastSync.Format(language, DateText.DateAndTime(at, language)) : SyncText.NeverSynced.For(language);
        LiveBorder.ToolTip = LiveText.Text + Environment.NewLine + BidiText.FixNumbers(lastSync, language)
                             + Environment.NewLine + NetworkText.ChipTapHint.For(language);
        AutomationProperties.SetName(LiveBorder, SyncText.SyncStatus.For(language));

        var attention = sync.Attention.Count;
        SyncBanner.ToolTip = null;
        if (attention > 0)
        {
            SyncBannerIcon.Data = UiIcons.Alert;
            SyncBannerText.Text = BidiText.FixNumbers(SyncText.AttentionBanner.Format(language, attention), language);
            SyncBanner.SetResourceReference(Border.BackgroundProperty, "Brush.BadSoft");
            SyncBanner.SetResourceReference(Border.BorderBrushProperty, "Brush.BadLine");
            SyncBannerIcon.SetResourceReference(Controls.Icon.ForegroundProperty, "Brush.Bad");
            AttentionButton.Content = SyncText.ShowList.For(language);
            AttentionButton.Visibility = Visibility.Visible;
            SyncBanner.Visibility = Visibility.Visible;
        }
        else if (state == SyncChipState.Reconnecting)
        {
            // Calm: the PC retries and looks for the server on the LAN by its id; work goes on.
            SyncBannerText.Text = NetworkText.ReconnectingBanner.For(language);
            SyncBanner.SetResourceReference(Border.BackgroundProperty, "Brush.AccentSoft");
            SyncBanner.SetResourceReference(Border.BorderBrushProperty, "Brush.AccentLine");
            SyncBannerIcon.SetResourceReference(Controls.Icon.ForegroundProperty, "Brush.Accent");
            SyncBannerIcon.Data = UiIcons.Sync;
            AttentionButton.Visibility = Visibility.Collapsed;
            SyncBanner.Visibility = Visibility.Visible;
        }
        else if (!online)
        {
            SyncBannerText.Text = pending > 0
                ? BidiText.FixNumbers(SyncText.OfflineBannerPending.Format(language, pending), language)
                : SyncText.OfflineBanner.For(language);
            SyncBanner.SetResourceReference(Border.BackgroundProperty, "Brush.WarningSoft");
            SyncBanner.SetResourceReference(Border.BorderBrushProperty, "Brush.WarningLine");
            SyncBannerIcon.SetResourceReference(Controls.Icon.ForegroundProperty, "Brush.Warning");
            SyncBannerIcon.Data = UiIcons.Alert;
            AttentionButton.Visibility = Visibility.Collapsed;
            SyncBanner.Visibility = Visibility.Visible;
        }
        else
        {
            SyncBanner.Visibility = Visibility.Collapsed;
        }

        if (SyncBanner.Visibility == Visibility.Visible)
        {
            SyncBanner.ToolTip = SyncBannerText.Text;
        }
    }

    private enum ChipLook
    {
        Plain,
        Warning,
        Tinted,
        Good,
    }

    /// <summary>
    /// The status chip's look: plain glass with a coloured light (and its glow), or a tinted chip (amber offline, aqua
    /// sending, green just synced) with an icon instead of the light.
    /// </summary>
    private void SetChip(ChipLook look, string color, Geometry? icon)
    {
        var (background, border, foreground) = look switch
        {
            ChipLook.Warning => ("Brush.WarningSoft", "Brush.WarningLine", "Brush.Warning"),
            ChipLook.Tinted => ("Brush.Tinted", "Brush.TintedLine", "Brush.TintedText"),
            ChipLook.Good => ("Brush.GoodSoft", "Brush.GoodLine", "Brush.Good"),
            _ => ("Brush.Chip", "Brush.GlassBorder", "Brush.TextTertiary"),
        };
        LiveBorder.SetResourceReference(Border.BackgroundProperty, background);
        LiveBorder.SetResourceReference(Border.BorderBrushProperty, border);
        LiveText.SetResourceReference(TextBlock.ForegroundProperty, foreground);
        LiveShortText.SetResourceReference(TextBlock.ForegroundProperty, foreground);
        LiveDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, color);
        LiveGlow.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, color + "Glow");
        LiveDot.Visibility = icon is null ? Visibility.Visible : Visibility.Collapsed;
        LiveGlow.Visibility = icon is null || look == ChipLook.Good ? Visibility.Visible : Visibility.Collapsed;
        LiveIcon.Visibility = icon is null ? Visibility.Collapsed : Visibility.Visible;
        if (icon is not null)
        {
            LiveIcon.Data = icon;
            LiveIcon.SetResourceReference(Controls.Icon.ForegroundProperty, color);
        }
    }

    /// <summary>The changes the server refused: what, who, when and why; each can be marked as handled.</summary>
    internal Task ShowAttentionAsync()
    {
        if (Context.Sync is not { } sync)
        {
            return Task.CompletedTask;
        }

        var list = new StackPanel();
        void Fill()
        {
            list.Children.Clear();
            var language = UiLanguage.Current;
            if (sync.Attention.Count == 0)
            {
                list.Children.Add(new TextBlock { Text = SyncText.AttentionEmpty.For(language), Style = (Style)FindResource("Text.Body") });
                return;
            }

            foreach (var item in sync.Attention)
            {
                list.Children.Add(AttentionRow(item, language, async () =>
                {
                    await sync.DismissAsync(item.OpId).ConfigureAwait(true);
                    Fill();
                }));
            }
        }

        Fill();
        return Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = SyncText.AttentionTitle,
            Message = SyncText.AttentionText,
            Content = list,
            PrimaryText = CommonText.Close,
            SecondaryText = null,
            Width = 640,
        });
    }

    private FrameworkElement AttentionRow(AttentionItem item, AppLanguage language, Func<Task> dismiss)
    {
        var card = new Border { Margin = new Thickness(0, 0, 0, 10) };
        card.SetResourceReference(StyleProperty, "Card.Inset");
        var panel = new DockPanel();
        var handled = new Button { Content = SyncText.MarkHandled.For(language), Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        handled.SetResourceReference(StyleProperty, "Button.Secondary");
        handled.Click += async (_, _) => await dismiss().ConfigureAwait(true);
        DockPanel.SetDock(handled, Dock.Right);
        panel.Children.Add(handled);

        var text = new StackPanel();
        var what = new TextBlock { TextWrapping = TextWrapping.Wrap };
        what.SetResourceReference(StyleProperty, "Text.Strong");
        // Data without Arabic letters (a receipt number, a product name in English) stays left to right in the sentence.
        var summary = item.Summary is { Length: > 0 } data && !BidiText.HasRtl(data) && language == AppLanguage.Arabic ? BidiText.Ltr(data) : item.Summary;
        BidiText.SetText(what, string.IsNullOrWhiteSpace(summary)
            ? SyncText.KindLabel(item.Kind).For(language)
            : SyncText.KindLabel(item.Kind).For(language) + ": " + summary);
        text.Children.Add(what);
        var why = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
        why.SetResourceReference(StyleProperty, "Text.Body");
        why.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Bad");
        why.Text = SyncText.Refusal(item.Code, item.Message, language);
        text.Children.Add(why);
        var who = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
        who.SetResourceReference(StyleProperty, "Text.Caption");
        who.Text = BidiText.FixNumbers(SyncText.MadeBy.Format(language, item.StaffName ?? "", DateText.DateAndTime(item.At, language)), language);
        text.Children.Add(who);
        panel.Children.Add(text);
        card.Child = panel;
        return card;
    }

    /// <summary>
    /// The rate chip in the header (prices in US dollars only) and, in the Admin app, the warning banner (an older day's
    /// rate, or none yet).
    /// </summary>
    internal void UpdateRate()
    {
        var language = UiLanguage.Current;
        var rates = ExchangeRates.Current;
        if (!rates.IsLoaded || rates.IsSypMode)
        {
            RateChip.Visibility = Visibility.Collapsed;
            RateBanner.Visibility = Visibility.Collapsed;
            return;
        }

        if (rates.Rate is { } rate)
        {
            var pounds = Money.FormatSyp(rate.SypPerUsd, language);
            RateText.Text = BidiText.FixNumbers(CommonText.RateChip.Format(language, pounds), language);
            RateText.SetResourceReference(TextBlock.ForegroundProperty, rates.IsStale ? "Brush.Warning" : "Brush.TextTertiary");
            RateChip.SetResourceReference(Border.BorderBrushProperty, rates.IsStale ? "Brush.WarningLine" : "Brush.Line");
            RateChip.ToolTip = CommonText.ExchangeRate.For(language);
            AutomationProperties.SetName(RateChip, CommonText.ExchangeRate.For(language));
            RateChip.Visibility = Visibility.Visible;
            RateBannerText.Text = BidiText.FixNumbers(
                CommonText.RateStaleBanner.Format(language, pounds, DateText.ShortDate(rate.Date, language)), language);
            RateBanner.Visibility = App.ShowsRateBanner && rates.IsStale ? Visibility.Visible : Visibility.Collapsed;
        }
        else
        {
            RateChip.Visibility = Visibility.Collapsed;
            RateBannerText.Text = CommonText.RateMissingBanner.For(language);
            RateBanner.Visibility = App.ShowsRateBanner ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>
    /// The input currency changed (prices converted on the server): the page on screen loads its data again, so its
    /// prices are in the new currency at once. The other pages load theirs when they are shown.
    /// </summary>
    private async Task ReloadForCurrencyAsync()
    {
        var rates = ExchangeRates.Current;
        if (!rates.IsLoaded)
        {
            return;
        }

        var previous = shownCurrency;
        shownCurrency = rates.InputCurrency;
        if (previous is null || previous == shownCurrency || CurrentPage is not { } page)
        {
            return;
        }

        await ShowPageAsync(page).ConfigureAwait(true);
    }

    internal void HideHeaderTitle(LocalText title)
    {
        CurrentPage = null;
        SetTitle(title.For(UiLanguage.Current), null);
    }

    /// <summary>Shows a view that is not in the sidebar (the smoke screenshots' control gallery).</summary>
    internal async Task<Exception?> ShowExtraAsync(LocalText title, FrameworkElement view)
    {
        foreach (var item in navItems)
        {
            item.IsActive = false;
        }

        HideHeaderTitle(title);
        ShowView(view);
        try
        {
            if (view is IShellPage shown)
            {
                await shown.OnShownAsync(CancellationToken.None).ConfigureAwait(true);
            }

            return null;
        }
#pragma warning disable CA1031 // Reported to the caller.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return ex;
        }
    }

    /// <summary>
    /// Puts a view in the page area. The area follows the visible size; the page's MinWidth/MinHeight (default
    /// <see cref="PageView.DefaultMinWidth"/> x <see cref="PageView.DefaultMinHeight"/>) is where the whole page starts to scroll.
    /// </summary>
    private void ShowView(FrameworkElement view)
    {
        PageHost.MinWidth = view.MinWidth;
        PageHost.MinHeight = view.MinHeight;
        PageScroller.ScrollToHome();
        var changed = !ReferenceEquals(PageHost.Content, view);
        PageHost.Content = view;
        if (changed)
        {
            // Luxe motion: the page fades and rises into place (300 ms; nothing with reduced motion).
            Motion.Rise(view, 0, 10, 300);
        }
    }

    /// <summary>Stops the page loading (logout).</summary>
    internal void Close()
    {
        shownCancellation?.Cancel();
        shownCancellation?.Dispose();
        shownCancellation = null;
    }

    /// <summary>H2: whether the login may open the page (<see cref="AppDefinition.CanOpenPage"/>; every page without it).</summary>
    private bool CanOpen(ShellPage page) => App.CanOpenPage?.Invoke(page.Id, Context.Session.Access) ?? true;

    /// <summary>
    /// Hides the pages the login may not open; a group's header shows above the first page of the group still shown, and
    /// the group's pages only while it is the open one (v0.8 accordion, <see cref="SidebarLayout"/>).
    /// </summary>
    private void UpdateNavAccess()
    {
        var entries = SidebarLayout.Compute(
            App.Pages.Select(p => p.Group?.Id).ToList(),
            App.Pages.Select(CanOpen).ToList(),
            openGroup);
        for (var i = 0; i < navItems.Count; i++)
        {
            var entry = entries[i];
            var item = navItems[i];
            item.Visibility = entry.Shown ? Visibility.Visible : Visibility.Collapsed;
            item.HeaderVisibility = entry.ShowsHeader ? Visibility.Visible : Visibility.Collapsed;
            item.ItemVisibility = entry.ShowsItem ? Visibility.Visible : Visibility.Collapsed;
            item.GroupOpen = entry.GroupOpen;
            item.ItemMargin = App.Pages[i].Group is null ? new Thickness(0, 0, 0, 4) : new Thickness(12, 0, 0, 4);
        }
    }

    /// <summary>
    /// v0.8: opens a sidebar group as a click on its header does (the others close); a group already open closes. The
    /// page on screen stays.
    /// </summary>
    public void ToggleGroup(string groupId)
    {
        ArgumentNullException.ThrowIfNull(groupId);
        var opened = SidebarLayout.Toggle(openGroup, groupId);
        openGroup = opened;
        UpdateNavAccess();
        if (opened is not null)
        {
            RevealGroup(opened);
        }
    }

    /// <summary>The group open now (v0.8 accordion), or null.</summary>
    public string? OpenGroup => openGroup;

    /// <summary>The pages of a group that was just opened rise into place one after another (none with reduced motion).</summary>
    private void RevealGroup(string groupId)
    {
        Dispatcher.InvokeAsync(
            () =>
            {
                var order = 0;
                for (var i = 0; i < navItems.Count; i++)
                {
                    if (App.Pages[i].Group?.Id != groupId || navItems[i].ItemVisibility != Visibility.Visible
                        || NavList.ItemContainerGenerator.ContainerFromIndex(i) is not DependencyObject container
                        || FindChild<RadioButton>(container) is not { } radio)
                    {
                        continue;
                    }

                    Motion.Rise(radio, 30 * order++, 6, 220);
                }

                // The opened group in view (a long sidebar scrolls): its last page, then its header on top of it.
                var shown = Enumerable.Range(0, navItems.Count)
                    .Where(i => App.Pages[i].Group?.Id == groupId && navItems[i].Visibility == Visibility.Visible)
                    .ToList();
                if (shown.Count > 0)
                {
                    foreach (var i in new[] { shown[^1], shown[0] })
                    {
                        (NavList.ItemContainerGenerator.ContainerFromIndex(i) as FrameworkElement)?.BringIntoView();
                    }
                }
            },
            System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private static T? FindChild<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T found)
            {
                return found;
            }

            if (FindChild<T>(child) is { } deeper)
            {
                return deeper;
            }
        }

        return null;
    }

    /// <summary>The permissions changed: the sidebar follows; a page no longer allowed makes way for the first allowed one.</summary>
    private void OnAccessChanged()
    {
        UpdateNavAccess();
        if (CurrentPage is { } page && !CanOpen(page))
        {
            _ = ShowPageAsync(FirstPage);
        }
    }

    /// <summary>The live event PermissionsChanged: reads the login's permissions again (a failure keeps the old ones).</summary>
    private async Task ReloadAccessAsync()
    {
        try
        {
            Context.Session.Access = await Context.Api.GetMyAccessAsync().ConfigureAwait(true);
        }
#pragma warning disable CA1031 // A failed reload keeps the sidebar as it is; the server still checks every call.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }

    /// <summary>A long sidebar scrolls: keeps the current page's item in view (with its group name).</summary>
    private void BringNavIntoView(int index)
    {
        if (index < 0)
        {
            return;
        }

        Dispatcher.InvokeAsync(
            () =>
            {
                if (NavList.ItemContainerGenerator.ContainerFromIndex(index) is FrameworkElement item)
                {
                    item.BringIntoView();
                }
            },
            System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private int IndexOf(ShellPage page)
    {
        for (var i = 0; i < App.Pages.Count; i++)
        {
            if (ReferenceEquals(App.Pages[i], page))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The smallest size the page title is drawn at to fit a narrow window, before its short name is used.</summary>
    private const double TitleMinFontSize = 19;

    private string titleFull = "";
    private string? titleShort;

    private void SetTitle(string full, string? brief)
    {
        titleFull = full;
        titleShort = brief;
        FitTitle();
    }

    /// <summary>
    /// The page title is always shown whole (never cut with "…"): on a narrow window (1366 x 768 at 125 %) it is drawn
    /// smaller, and when even that is too long the page's short name (its menu label) is used; the full title is the
    /// tool tip then.
    /// </summary>
    private void FitTitle()
    {
        TitleText.ClearValue(TextBlock.FontSizeProperty);
        TitleText.Text = titleFull;
        TitleText.ToolTip = null;
        var width = TitleText.ActualWidth - 2;
        if (width <= 0 || titleFull.Length == 0)
        {
            return;
        }

        var size = TitleText.FontSize;
        var text = titleFull;
        var needed = LayoutAudit.TextWidth(TitleText, text);
        if (needed <= width)
        {
            return;
        }

        if (titleShort is { Length: > 0 } brief && size * width / needed < TitleMinFontSize)
        {
            text = brief;
            needed = LayoutAudit.TextWidth(TitleText, text);
            TitleText.Text = text;
        }

        if (needed > width)
        {
            TitleText.FontSize = Math.Floor(size * width / needed * 2) / 2;
        }

        TitleText.ToolTip = titleFull;
    }

    private void UpdateHeader()
    {
        var language = UiLanguage.Current;
        if (CurrentPage is { } page)
        {
            SetTitle((page.Title ?? page.Label).For(language), page.Title is null ? null : page.Label.For(language));
        }

        SubtitleText.Text = DateText.LongDate(DateTime.Today, language);
    }

    private async void OnNavChecked(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: NavItem item } && !ReferenceEquals(App.Pages[item.Index], CurrentPage))
        {
            await ShowPageAsync(App.Pages[item.Index]).ConfigureAwait(true);
        }
    }

    private void OnGroupClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: NavItem item } && App.Pages[item.Index].Group is { } group)
        {
            ToggleGroup(group.Id);
        }
    }

    private void OnLanguageChecked(object sender, RoutedEventArgs e)
    {
        var language = ReferenceEquals(sender, ArabicButton) ? AppLanguage.Arabic : AppLanguage.English;
        if (language != UiLanguage.Current)
        {
            LanguageRequested?.Invoke(this, language);
        }
    }

    private async void OnRateChanged(object? sender, PropertyChangedEventArgs e)
    {
        UpdateRate();
        await ReloadForCurrencyAsync().ConfigureAwait(true);
    }

    private void OnLogoutClick(object sender, RoutedEventArgs e) => LogoutRequested?.Invoke(this, EventArgs.Empty);

    private async void OnAttentionClick(object sender, RoutedEventArgs e) => await ShowAttentionAsync().ConfigureAwait(true);

    private void OnSyncChanged(object? sender, PropertyChangedEventArgs e) => _ = Dispatcher.InvokeAsync(UpdateSync);

    private void OnServerSettingsClick(object sender, RoutedEventArgs e) => ServerSettingsRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>A sidebar entry: a page and, above the first page of a group, the group's header.</summary>
    internal sealed class NavItem(int index, Geometry icon, Geometry? groupIcon) : INotifyPropertyChanged
    {
        private string label = "";
        private string groupLabel = "";
        private bool isActive;
        private bool groupOpen;
        private Visibility visibility = Visibility.Visible;
        private Visibility headerVisibility = Visibility.Collapsed;
        private Visibility itemVisibility = Visibility.Visible;
        private Thickness itemMargin = new(0, 0, 0, 4);

        public event PropertyChangedEventHandler? PropertyChanged;

        public int Index { get; } = index;

        public Geometry Icon { get; } = icon;

        /// <summary>The group's icon in its header (v0.8).</summary>
        public Geometry? GroupIcon { get; } = groupIcon;

        /// <summary>The group name shown in the header above this item (only on the first page of a group).</summary>
        public string GroupLabel
        {
            get => groupLabel;
            set => Set(ref groupLabel, value);
        }

        /// <summary>v0.8: the group's header, on the first page of a group (of the pages the login may open).</summary>
        public Visibility HeaderVisibility
        {
            get => headerVisibility;
            set => Set(ref headerVisibility, value);
        }

        /// <summary>v0.8: the page's own item, listed while its group is open (always without a group).</summary>
        public Visibility ItemVisibility
        {
            get => itemVisibility;
            set => Set(ref itemVisibility, value);
        }

        /// <summary>v0.8: the item's group is the open one (the header is lit, its chevron points down).</summary>
        public bool GroupOpen
        {
            get => groupOpen;
            set
            {
                if (Set(ref groupOpen, value))
                {
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Chevron)));
                }
            }
        }

        /// <summary>Down while the group is open, else pointing to the side the text reads to (mirrored in Arabic).</summary>
        public Geometry Chevron => groupOpen ? UiIcons.ChevronDown : UiIcons.ChevronRight;

        /// <summary>The pages of a group are indented under its header.</summary>
        public Thickness ItemMargin
        {
            get => itemMargin;
            set => Set(ref itemMargin, value);
        }

        /// <summary>H2: collapsed for a page the login may not open (with the header above it).</summary>
        public Visibility Visibility
        {
            get => visibility;
            set => Set(ref visibility, value);
        }

        public string Label
        {
            get => label;
            set => Set(ref label, value);
        }

        public bool IsActive
        {
            get => isActive;
            set => Set(ref isActive, value);
        }

        private bool Set<T>(ref T field, T value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
            {
                return false;
            }

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
            return true;
        }
    }
}
