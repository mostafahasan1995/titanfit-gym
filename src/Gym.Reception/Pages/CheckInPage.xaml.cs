using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using CommunityToolkit.Mvvm.ComponentModel;
using Gym.Camera;
using Gym.Client;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;
using Gym.Reception.Logic;
using Gym.Reception.Views;
using Gym.UI;
using Gym.UI.Attendance;
using Gym.UI.Controls;
using Gym.UI.Hardware;
using Gym.UI.Shell;

namespace Gym.Reception.Pages;

/// <summary>
/// Check-in. Members are identified by (see <see cref="CheckInSource"/>): the webcam reading their QR, a USB barcode
/// scanner in keyboard mode (a fast burst of keys ending with Enter, caught anywhere on the page), or the member number
/// typed by the staff. The same code within a few seconds checks in only once.
/// </summary>
public partial class CheckInPage : PageView
{
    private const int RecentCount = 8;

    private readonly CheckInDebouncer debouncer = new();
    private readonly KeyboardWedge wedge = new();
    private readonly SemaphoreSlim checkInGate = new(1, 1);
    private readonly ObservableCollection<RecentCheckIn> recent = [];
    private readonly PageGate gate;
    private readonly FingerprintScanLoop fingerLoop;
    private CheckInResultDto? shown;
    private MemberDto? shownMember;
    private SubscriptionDto? shownSubscription;
    private int shownVersion;

    // Luxe motion: the entrance runs once per result (not on a language switch or when the details arrive).
    private int enteredVersion;

    // Today's check-ins count people: the different members let in today (owner, 2026-12-02), not entries.
    private readonly HashSet<Guid> membersToday = [];
    private bool sampleShown;
    private bool cameraOwned;
    private bool pickerReady;
    private Window? window;

    public CheckInPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
        RecentList.ItemsSource = recent;
        Context.Live.CheckInRecorded += checkIn => Dispatcher.InvokeAsync(() => AddRecent(checkIn));
        Context.Live.MemberChanged += change => Dispatcher.InvokeAsync(() => OnMemberChanged(change));
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;

        // H1: the manager's permissions (check-in for the page, members.renew for Renew on the card).
        gate = new PageGate(this, PermissionNames.CheckIn, ReceptionText.CheckIn);
        gate.Access.Changed += async (_, _) =>
        {
            RenderCard();
            if (IsVisible)
            {
                await OnShownAsync(CancellationToken.None).ConfigureAwait(true);
            }
        };
        FingerprintDevice.Reader.StateChanged += (_, _) => Dispatcher.InvokeAsync(ShowFingerprintMethod);

        // v0.8: a finger on the reader (only while one is plugged in), matched on this PC against the members' templates.
        fingerLoop = new FingerprintScanLoop(
            FingerprintDevice.Reader,
            ct => Context.Api.GetFingerprintTemplatesAsync(FingerprintOwner.Member, ct),
            id => Dispatcher.InvokeAsync(() => OnFingerAsync(id)).Task.Unwrap());
        ApplyTexts();
    }

    /// <summary>How a member was identified at the door.</summary>
    public enum CheckInSource
    {
        Camera,
        BarcodeScanner,
        Typed,

        /// <summary>v0.8: his finger on the ZKTeco reader (the server's check-in method <c>Fingerprint</c>).</summary>
        Fingerprint,
    }

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        if (!await gate.CheckAsync(cancellationToken).ConfigureAwait(true))
        {
            StopCamera();
            await fingerLoop.StopAsync().ConfigureAwait(true);
            return;
        }

        await LoadRecentAsync(cancellationToken).ConfigureAwait(true);
        if (Context.IsSample)
        {
            Camera.ShowSample();
            CameraPicker.IsEnabled = false;
            if (!sampleShown)
            {
                sampleShown = true;
                await ShowSampleAsync(SubscriptionStatus.Active).ConfigureAwait(true);
            }

            return;
        }

        StartCamera();
        fingerLoop.Start();
        ManualBox.Focus();
    }

    /// <summary>The ring's gradient is made from the theme colours: draw the card again.</summary>
    public override void OnThemeChanged() => RenderCard();

    public override void OnLanguageChanged()
    {
        ApplyTexts();
        Camera.ApplyLanguage();
        gate.ApplyLanguage();
        foreach (var item in recent)
        {
            item.ApplyLanguage();
        }
    }

    /// <summary>
    /// Sample data (smoke screenshots): checks in a sample member with this status, so the card shows a real result.
    /// A member not let in yet today, so the card shows the plain result, not a repeat entry.
    /// </summary>
    internal async Task ShowSampleAsync(SubscriptionStatus status)
    {
        var page = await Context.Api.SearchMembersAsync(status: status, pageSize: 50).ConfigureAwait(true);
        var inToday = await MembersInTodayAsync().ConfigureAwait(true);
        var fresh = page.Items.Where(m => !inToday.Contains(m.Id)).ToList();
        var member = fresh.FirstOrDefault(m => m.PhotoUrl is not null) ?? fresh.FirstOrDefault()
            ?? page.Items.FirstOrDefault(m => m.PhotoUrl is not null) ?? page.Items.FirstOrDefault();
        if (member is not null)
        {
            await CheckInAsync(null, member.MemberNo, CheckInSource.Typed, debounce: false).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Sample data (smoke screenshots): a member let in at 9:15 and 12:40 comes back later the same day. The card turns
    /// orange with both earlier times, and the recent check-ins show the entry with the Repeat mark.
    /// </summary>
    internal async Task ShowRepeatSampleAsync()
    {
        if (Context.Api is not SampleGymApi sample)
        {
            return;
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        var list = await sample.GetCheckInsAsync(today, today).ConfigureAwait(true);
        var inToday = list.Where(c => c.MemberId is not null).Select(c => c.MemberId!.Value).ToHashSet();
        var page = await sample.SearchMembersAsync(status: SubscriptionStatus.Active, pageSize: 50).ConfigureAwait(true);
        var member = page.Items.FirstOrDefault(m => m.PhotoUrl is not null && !inToday.Contains(m.Id))
            ?? page.Items.FirstOrDefault(m => !inToday.Contains(m.Id)) ?? page.Items[0];

        // Back after the day's last check-in (the newest tile), and not before 14:50.
        DateTime Local(int hour, int minute) => today.ToDateTime(new TimeOnly(hour, minute), DateTimeKind.Local).ToUniversalTime();
        var back = list.Count == 0 ? Local(14, 50) : list.Max(c => c.At).AddMinutes(7);
        back = back < Local(14, 50) ? Local(14, 50) : back > Local(23, 50) ? Local(23, 50) : back;
        var request = new CheckInRequest(Context.StationName, MemberNo: member.MemberNo);
        await sample.CheckInAtAsync(request, Local(9, 15)).ConfigureAwait(true);
        await sample.CheckInAtAsync(request, Local(12, 40)).ConfigureAwait(true);
        var result = await sample.CheckInAtAsync(request, back).ConfigureAwait(true);
        await LoadRecentAsync(CancellationToken.None).ConfigureAwait(true);
        await ShowResultAsync(result).ConfigureAwait(true);
    }

    /// <summary>
    /// Sample data (smoke screenshots, H2): the deleted member scans his old card. The red "Member deleted" card with the
    /// deletion's day, who and the note, the denied sound (not in the smoke run) and Restore.
    /// </summary>
    internal async Task ShowDeletedSampleAsync()
    {
        var deleted = await Context.Api.SearchDeletedMembersAsync(pageSize: 5).ConfigureAwait(true);
        if (deleted.Items.FirstOrDefault() is { } member)
        {
            await CheckInAsync(null, member.MemberNo, CheckInSource.Typed, debounce: false).ConfigureAwait(true);
        }
    }

    private async Task<HashSet<Guid>> MembersInTodayAsync()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var list = await Context.Api.GetCheckInsAsync(today, today).ConfigureAwait(true);
        return list.Where(c => c.Admitted && c.MemberId is not null).Select(c => c.MemberId!.Value).ToHashSet();
    }

    private void ApplyTexts()
    {
        var language = Context.Language;
        TodayCountText.Text = BidiText.FixNumbers(ReceptionText.TodayCount.Format(language, membersToday.Count), language);
        ShowFingerprintMethod();
        RenderCard();
    }

    /// <summary>The fingerprint as a way in (v0.8): "ready" only while a reader is plugged in, else "not connected".</summary>
    private void ShowFingerprintMethod()
    {
        var (text, brush) = FingerprintDevice.Reader.State switch
        {
            FingerprintReaderState.Ready => (ReceptionHrText.CheckInFingerprintReady, "Brush.Good"),
            FingerprintReaderState.Error => (KioskText.ReaderError, "Brush.Bad"),
            _ => (KioskText.ReaderNotConnected, "Brush.TextSecondary"),
        };
        FingerprintMethodText.Text = text.For(Context.Language);
        FingerprintMethodText.SetResourceReference(TextBlock.ForegroundProperty, brush);
        FingerprintMethodIcon.SetResourceReference(Icon.ForegroundProperty, brush);
    }

    /// <summary>A finger was read: the member whose template matched checks in; an unknown finger is told (nothing is recorded).</summary>
    private async Task OnFingerAsync(long? templateId)
    {
        if (!IsVisible)
        {
            return;
        }

        if (templateId is { } id)
        {
            await CheckInAsync(null, null, CheckInSource.Fingerprint, debounce: false, fingerprintId: id).ConfigureAwait(true);
            return;
        }

        Camera.FlashRead();
        if (!Context.IsSample)
        {
            SoundService.Play(UiSound.Error);
        }

        Context.Ui.Toast(KioskText.FingerNotRecognised.For(Context.Language) + ". " + KioskText.FingerNotRecognisedCheckIn.For(Context.Language), ToastKind.Warning);
    }

    // Camera

    private void StartCamera()
    {
        var cameras = CameraDevices.List();
        pickerReady = false;
        CameraPicker.ItemsSource = cameras;
        CameraPicker.SelectedIndex = cameras.Count == 0 ? -1 : CameraDevices.IndexOf(cameras, Context.Station.CameraName);
        CameraPicker.IsEnabled = cameras.Count > 1;
        pickerReady = true;

        CameraFeed.Shared.Acquire(this, Context.Station.CameraName, decodeQr: true);
        if (!cameraOwned)
        {
            CameraFeed.Shared.QrCodeFound += OnQrCodeFound;
            cameraOwned = true;
        }

        Camera.Attach(CameraFeed.Shared);
    }

    private void StopCamera()
    {
        if (!cameraOwned)
        {
            return;
        }

        CameraFeed.Shared.QrCodeFound -= OnQrCodeFound;
        Camera.Detach();
        CameraFeed.Shared.Release(this);
        cameraOwned = false;
    }

    private void OnCameraPicked(object sender, SelectionChangedEventArgs e)
    {
        if (!pickerReady || Context.IsSample || CameraPicker.SelectedItem is not string label || label == Context.Station.CameraName)
        {
            return;
        }

        if (!Context.SaveStation(s => s with { CameraName = label }))
        {
            Context.Ui.Toast(ReceptionText.CameraNotSaved, ToastKind.Warning);
        }

        CameraFeed.Shared.Acquire(this, label, decodeQr: true);
        Camera.Attach(CameraFeed.Shared);
    }

    private void OnQrCodeFound(string code)
    {
        if (IsVisible && debouncer.ShouldCheckIn(code, DateTime.UtcNow))
        {
            _ = CheckInAsync(MemberQrCode.Normalize(code), null, CheckInSource.Camera, debounce: false);
        }
    }

    // USB scanner in keyboard mode: a burst of keys ending with Enter, wherever the focus is on this page.

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (Context.IsSample)
        {
            return;
        }

        window = Window.GetWindow(this);
        if (window is not null)
        {
            window.PreviewKeyDown += OnWindowPreviewKeyDown;
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (window is not null)
        {
            window.PreviewKeyDown -= OnWindowPreviewKeyDown;
            window = null;
        }

        wedge.Reset();
        StopCamera();
        _ = fingerLoop.StopAsync();
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!IsVisible || e.IsRepeat)
        {
            return;
        }

        // Typing in a dialog over the page is not a scan.
        if (Keyboard.FocusedElement is DependencyObject focused && focused is TextBoxBase && !IsAncestorOf(focused))
        {
            return;
        }

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Enter)
        {
            if (wedge.Enter(e.Timestamp) is { } scanned)
            {
                e.Handled = true;
                ManualBox.Clear();
                _ = CheckInScannedAsync(scanned);
            }

            return;
        }

        if (key is Key.LeftShift or Key.RightShift or Key.CapsLock)
        {
            return;
        }

        if (KeyboardWedge.CharFor(key, (Keyboard.Modifiers & ModifierKeys.Shift) != 0) is { } character)
        {
            wedge.Press(character, e.Timestamp);
        }
        else
        {
            wedge.Reset();
        }
    }

    private Task CheckInScannedAsync(string scanned)
    {
        var text = scanned.Trim().ToUpperInvariant();
        if (!text.StartsWith(MemberQrCode.Prefix, StringComparison.Ordinal) && MemberNumber.TryParse(text, out var memberNo))
        {
            return CheckInAsync(null, memberNo, CheckInSource.BarcodeScanner, debounce: true);
        }

        return CheckInAsync(MemberQrCode.Normalize(text), null, CheckInSource.BarcodeScanner, debounce: true);
    }

    // Typed member number (or a QR code text)

    private void OnManualKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            CheckInTyped();
        }
    }

    private void OnManualClick(object sender, RoutedEventArgs e) => CheckInTyped();

    private void CheckInTyped()
    {
        var text = ManualBox.Text.Trim();
        ManualField.Error = null;
        if (text.Length == 0)
        {
            ManualBox.Focus();
            return;
        }

        var normalized = SearchText.NormalizeDigits(text).ToUpperInvariant();
        if (normalized.StartsWith(MemberQrCode.Prefix, StringComparison.Ordinal))
        {
            ManualBox.Clear();
            _ = CheckInAsync(MemberQrCode.Normalize(normalized), null, CheckInSource.Typed, debounce: false);
        }
        else if (MemberNumber.TryParse(normalized, out var memberNo))
        {
            ManualBox.Clear();
            _ = CheckInAsync(null, memberNo, CheckInSource.Typed, debounce: false);
        }
        else
        {
            ManualField.Error = BidiText.FixNumbers(ReceptionText.ManualInvalid.For(Context.Language), Context.Language);
        }
    }

    // Check-in and the card

    /// <param name="source">Where the code came from. The server logs QR code or member number; a fingerprint reader
    /// would add a source here and a check-in method on the server.</param>
    private async Task CheckInAsync(string? code, int? memberNo, CheckInSource source, bool debounce, long? fingerprintId = null)
    {
        _ = source;
        if (debounce && !debouncer.ShouldCheckIn(code ?? "#" + memberNo, DateTime.UtcNow))
        {
            return;
        }

        // Luxe: the camera corners flash on every read (camera, scanner or typed number).
        Camera.FlashRead();
        await checkInGate.WaitAsync().ConfigureAwait(true);
        try
        {
            var result = await Context.Api.CheckInAsync(new CheckInRequest(Context.StationName, code, memberNo, fingerprintId)).ConfigureAwait(true);
            AddRecent(result);
            if (!Context.IsSample)
            {
                // Granted (also a repeat entry or "renew soon"): two rising tones; refused or ended: two soft falling ones.
                SoundService.Play(CheckInCard.ToneOf(result) == CardTone.Bad ? UiSound.Denied : UiSound.Granted);
            }

            await ShowResultAsync(result).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            if (!Context.IsSample)
            {
                SoundService.Play(UiSound.Error);
            }

            ReceptionErrors.Show(Context, ex);
        }
        finally
        {
            checkInGate.Release();
        }
    }

    private async Task ShowResultAsync(CheckInResultDto result)
    {
        var version = ++shownVersion;
        shown = result;
        shownMember = null;
        shownSubscription = null;
        ResultPhoto.Source = null;
        RenderCard();
        AnimateEntrance(version);
        if (result.MemberId is not { } memberId)
        {
            return;
        }

        try
        {
            var photoTask = PhotoCache.GetAsync(Context.Api, result.PhotoUrl);
            var memberTask = Context.Api.GetMemberAsync(memberId);
            var subscriptionsTask = Context.Api.GetMemberSubscriptionsAsync(memberId);
            var photo = await photoTask.ConfigureAwait(true);
            var member = await memberTask.ConfigureAwait(true);
            var subscriptions = await subscriptionsTask.ConfigureAwait(true);
            if (version != shownVersion)
            {
                return;
            }

            ResultPhoto.Source = photo;
            shownMember = member;
            shownSubscription = subscriptions
                .Where(s => s.Kind == SubscriptionKind.Membership)
                .OrderByDescending(s => s.EndDate)
                .FirstOrDefault();
            RenderCard();
        }
        catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            // The card already shows the result; the details are a bonus.
        }
    }

    /// <summary>
    /// The colours and icons of the card for one tone. Every colour of the card comes from this one switch (with
    /// <see cref="CheckInCard"/> deciding the tone), so a new state (H2 will add a red "Deleted" member) is one more case
    /// here and there.
    /// </summary>
    private readonly record struct CardLook(string Color, string Soft, string Line, string Glow, string Tint, Geometry Icon, Geometry NoteIcon);

    private static CardLook LookOf(CardTone tone) => tone switch
    {
        CardTone.Good => new("Brush.Good", "Brush.GoodSoft", "Brush.GoodLine", "Brush.GoodGlow", "Brush.GoodTint", UiIcons.Check, UiIcons.Check),
        CardTone.Warning => new("Brush.Warning", "Brush.WarningSoft", "Brush.WarningLine", "Brush.WarningGlow", "Brush.WarningTint", UiIcons.Clock, UiIcons.Clock),
        _ => new("Brush.Bad", "Brush.BadSoft", "Brush.BadLine", "Brush.BadGlow", "Brush.BadTint", UiIcons.Close, UiIcons.Alert),
    };

    private void RenderCard()
    {
        if (shown is not { } result)
        {
            ResultPanel.Visibility = Visibility.Collapsed;
            WaitingState.Visibility = Visibility.Visible;
            Tint.Visibility = Visibility.Collapsed;
            EdgeGlow.Opacity = 0;
            ResultCard.SetResourceReference(Border.BorderBrushProperty, "Brush.GlassEdge");
            return;
        }

        var language = Context.Language;
        var card = CheckInCard.For(result, DateText.Time(result.At), language);
        ResultPanel.Visibility = Visibility.Visible;
        WaitingState.Visibility = Visibility.Collapsed;
        Tint.Visibility = Visibility.Visible;
        EdgeGlow.Opacity = 0.45;

        // The card's light, edge, badge, headline and note in the card's colour (orange for a repeat entry); the status
        // pill, the days and the ring keep the status colour.
        var look = LookOf(card.Tone);
        if (card.IsDeleted)
        {
            // H2: a deleted member: the red card with the bin.
            look = look with { Icon = UiIcons.Trash, NoteIcon = UiIcons.Trash };
        }

        ResultCard.SetResourceReference(Border.BorderBrushProperty, look.Line);
        foreach (var ring in new[] { EdgeGlow1, EdgeGlow2, EdgeGlow3 })
        {
            ring.SetResourceReference(Border.BorderBrushProperty, look.Line);
        }

        Tint.SetResourceReference(Border.BackgroundProperty, look.Tint);
        BadgeGlow.SetResourceReference(Shape.FillProperty, look.Glow);
        BadgeFill.SetResourceReference(Shape.FillProperty, look.Soft);
        BadgeFill.SetResourceReference(Shape.StrokeProperty, look.Line);
        ResultIcon.SetResourceReference(Icon.ForegroundProperty, look.Color);
        ResultIcon.Data = look.Icon;
        ResultHeadline.SetResourceReference(TextBlock.ForegroundProperty, look.Color);
        NoteIcon.SetResourceReference(Icon.ForegroundProperty, look.Color);
        NoteIcon.Data = look.NoteIcon;

        ResultHeadline.Text = card.Headline;

        // Under the headline: today's earlier entries (orange), or when and by whom a deleted member was deleted.
        RepeatText.Text = card.IsDeleted ? CheckInCard.DeletedText(shownMember?.Deleted, language) : card.RepeatText;
        RepeatText.SetResourceReference(TextBlock.ForegroundProperty, card.IsDeleted ? "Brush.TextTertiary" : "Brush.Warning");
        RepeatText.Visibility = RepeatText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        ResultTime.Text = DateText.Time(result.At);
        BidiText.SetText(ResultName, result.FullName ?? ReceptionText.UnknownMemberName.For(language));
        var phone = shownMember?.Phone;
        ResultIdLine.Text = result.MemberNoText is { } number
            ? Parts.IdLine(number, phone, language)
            : BidiText.FixNumbers(ReceptionText.ScannedCodeLine.Format(language, result.Station), language);
        ResultPill.Tone = card.StatusTone switch
        {
            CardTone.Good => PillTone.Good,
            CardTone.Warning => PillTone.Warning,
            _ => PillTone.Bad,
        };
        ResultPill.Text = card.StatusText;

        PlanText.Text = shownSubscription is { } subscription ? PlanLengthText.Of(subscription, language) : "—";
        StartText.Text = shownSubscription is { } started ? DateText.ShortDate(started.StartDate, language) : "—";
        EndCaption.Text = (result.Result == CheckInResult.Expired ? ReceptionText.ExpiredOnCaption : ReceptionText.ValidUntilCaption).For(language);
        EndText.Text = result.EndDate is { } end ? DateText.ShortDate(end, language) : "—";

        // The days: a number that counts up (red when the subscription has ended) inside the ring of the period left.
        var isNumber = int.TryParse(card.DaysNumber, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var days);
        var dash = card.DaysNumber;
        DaysCount.Format = isNumber ? null : new Func<double, string>(_ => dash);
        DaysCount.Value = isNumber ? days : 0;
        DaysCount.SetResourceReference(TextBlock.ForegroundProperty, card.StatusTone == CardTone.Bad ? "Brush.Bad" : "Brush.Text");
        DaysCaption.Text = card.DaysCaption;
        RenderRing(result, card);

        var canRestore = card.IsDeleted && gate.Access.Allows(PermissionNames.MembersDelete);
        ResultNote.Text = BidiText.FixNumbers(
            card.IsDeleted && !canRestore ? ReceptionStationText.NoteDeletedAskManager.For(language) : card.Note, language);
        RenewButton.Visibility = card.ShowRenew && gate.Access.Allows(PermissionNames.MembersRenew) ? Visibility.Visible : Visibility.Collapsed;
        RestoreButton.Visibility = canRestore ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>H2: restores the deleted member (works offline too), then checks the scan again for his real status.</summary>
    private async void OnRestoreClick(object sender, RoutedEventArgs e)
    {
        if (shown?.MemberId is not { } memberId)
        {
            return;
        }

        try
        {
            var member = await Context.Api.RestoreMemberAsync(memberId).ConfigureAwait(true);
            Context.Ui.Toast(ReceptionStationText.Restored.Format(Context.Language, member.FullName));
            if (member.MemberNo > 0)
            {
                await CheckInAsync(null, member.MemberNo, CheckInSource.Typed, debounce: false).ConfigureAwait(true);
            }
            else
            {
                shownMember = member;
                RenderCard();
            }
        }
        catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            ReceptionErrors.Show(Context, ex);
        }
    }

    /// <summary>
    /// The ring: the part of the period still left (a fresh plan is a full ring, an ended one an empty red track). Aqua to
    /// green for an active member, aqua to turquoise for a repeat entry, amber when it expires soon, red when it ended.
    /// The gradient is made from the theme's colours (drawn again after a theme switch).
    /// </summary>
    private void RenderRing(CheckInResultDto result, CheckInCardModel card)
    {
        double left = 0;
        if (result.Result is CheckInResult.Active or CheckInResult.ExpiringSoon)
        {
            left = shownSubscription is { } period
                ? 1 - RenewPreview.UsedFraction(period.StartDate, period.EndDate, DateOnly.FromDateTime(DateTime.Today))
                : Math.Clamp(result.DaysLeft / 30.0, 0, 1);
        }

        var (from, to, track) = card.StatusTone switch
        {
            CardTone.Good when card.IsRepeat => ("Color.AccentInk", "Color.Turquoise", "Brush.Hover"),
            CardTone.Good => ("Color.AccentInk", "Color.Good", "Brush.Hover"),
            CardTone.Warning => ("Color.Warning", "Color.WarningFill", "Brush.Hover"),
            _ => ("Color.Bad", "Color.Bad", "Brush.BadSoft"),
        };
        var start = TryFindResource(from) is Color a ? a : Colors.Transparent;
        var stop = TryFindResource(to) is Color b ? b : start;
        var brush = new LinearGradientBrush(start, stop, new Point(0, 0), new Point(1, 1));
        brush.Freeze();
        DaysRing.Brush = brush;
        DaysRing.SetResourceReference(ProgressRing.TrackBrushProperty, track);
        DaysRing.Value = Math.Clamp(left, 0, 1);
    }

    /// <summary>
    /// Luxe motion for a new result (once per result; nothing with reduced motion): the card pops in (380 ms) with its
    /// light blooming, the badge pops, photo, name and ring rise one after the other, then the facts and the footer; the
    /// ring fills and the days count up; a refused member's card shakes.
    /// </summary>
    private void AnimateEntrance(int version)
    {
        if (shown is not { } result || enteredVersion == version)
        {
            return;
        }

        enteredVersion = version;
        Motion.Pop(CardHost);
        Motion.Flash(Tint, 1, 150, 1500);
        Motion.Flash(EdgeGlow, 1, 150, 1500);
        Motion.Enter(ResultBadge, 90, 0.6, 420);
        Motion.Flash(BadgeGlow, 1, 200, 1200, 90);
        Motion.Rise(ResultPhoto, 60, 12, 340);
        Motion.Rise(ResultInfo, 110, 12, 340);
        Motion.Rise(RingBox, 160, 12, 340);
        Motion.Rise(FactsTable, 200, 10, 340);
        Motion.Rise(ResultFooter, 260, 10, 340);
        DaysRing.Animate(140, 900);
        DaysCount.Replay();
        if (CheckInCard.ToneOf(result) == CardTone.Bad)
        {
            Motion.Shake(CardHost, 180, 9, 440);
        }
    }

    private async void OnRenewClick(object sender, RoutedEventArgs e)
    {
        if (shown?.MemberId is not { } memberId)
        {
            return;
        }

        try
        {
            var member = shownMember ?? await Context.Api.GetMemberAsync(memberId).ConfigureAwait(true);
            var renewed = await ReceptionDialogs.RenewAsync(Context, member, ResultPhoto.Source).ConfigureAwait(true);
            if (renewed is not null && member.MemberNo > 0)
            {
                // Paid at the desk: let the member in now.
                await CheckInAsync(null, member.MemberNo, CheckInSource.Typed, debounce: false).ConfigureAwait(true);
            }
        }
        catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            ReceptionErrors.Show(Context, ex);
        }
    }

    // Recent check-ins (this station and the others, live)

    private async Task LoadRecentAsync(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var list = await Context.Api.GetCheckInsAsync(today, today, ct: ct).ConfigureAwait(true);
        membersToday.Clear();
        membersToday.UnionWith(list.Where(c => c.Admitted && c.MemberId is not null).Select(c => c.MemberId!.Value));
        recent.Clear();
        foreach (var checkIn in list.OrderByDescending(c => c.At).Take(RecentCount))
        {
            var item = new RecentCheckIn(checkIn);
            recent.Add(item);
            _ = item.LoadPhotoAsync(Context.Api);
        }

        ApplyTexts();
    }

    private void AddRecent(CheckInResultDto checkIn)
    {
        if (checkIn.Admitted && checkIn.MemberId is { } memberId && DateOnly.FromDateTime(checkIn.At.ToLocalTime()) == DateOnly.FromDateTime(DateTime.Today))
        {
            membersToday.Add(memberId);
        }

        var countText = BidiText.FixNumbers(ReceptionText.TodayCount.Format(Context.Language, membersToday.Count), Context.Language);
        if (countText != TodayCountText.Text)
        {
            TodayCountText.Text = countText;
            Motion.Bump(TodayChip, 1.06, 120, 500);
        }

        // A second scan within 2 minutes is the same entry (already listed); the list stays newest first.
        if (recent.Any(r => r.CheckIn.Id == checkIn.Id))
        {
            return;
        }

        var index = 0;
        while (index < recent.Count && recent[index].CheckIn.At > checkIn.At)
        {
            index++;
        }

        if (index >= RecentCount)
        {
            return;
        }

        var item = new RecentCheckIn(checkIn) { IsNew = true };
        recent.Insert(index, item);
        while (recent.Count > RecentCount)
        {
            recent.RemoveAt(recent.Count - 1);
        }

        _ = item.LoadPhotoAsync(Context.Api);
    }

    private void OnMemberChanged(MemberChangedEvent change)
    {
        // Renewed or changed at the other desk: refresh the card when it shows this member.
        if (shown is { MemberId: { } id } current && id == change.MemberId && IsVisible)
        {
            _ = ShowResultAsync(current);
        }
    }

    /// <summary>A tile's ring in its status colour; a new entry's ring lights up and fades over 2 s.</summary>
    private void OnRecentGlowLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is Border { DataContext: RecentCheckIn item } glow)
        {
            glow.SetResourceReference(Border.BorderBrushProperty, item.Tone switch
            {
                PillTone.Good => "Brush.GoodLine",
                PillTone.Warning => "Brush.WarningLine",
                _ => "Brush.BadLine",
            });
            if (item.IsNew)
            {
                item.IsNew = false;
                Motion.Flash(glow, 1, 150, 2200, 300);
            }
        }
    }

    private async void OnRecentClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: RecentCheckIn item })
        {
            await ShowResultAsync(item.CheckIn).ConfigureAwait(true);
        }
    }

    /// <summary>One tile of the recent check-ins.</summary>
    public sealed class RecentCheckIn(CheckInResultDto checkIn) : ObservableObject
    {
        private ImageSource? photo;
        private string label = "";
        private string time = DateText.Time(checkIn.At);

        public CheckInResultDto CheckIn { get; } = checkIn;

        /// <summary>Added while the page is open (not loaded with the list): its tile lights up once.</summary>
        public bool IsNew { get; set; }

        public string Name { get; } = checkIn.FullName ?? ReceptionText.UnknownMemberName.Current;

        public FlowDirection NameDirection => BidiText.HasRtl(Name) ? UiLanguage.Instance.FlowDirection : FlowDirection.LeftToRight;

        public string Time
        {
            get => time;
            private set => SetProperty(ref time, value);
        }

        /// <summary>The status colour, or orange with the label Repeat for a repeat entry.</summary>
        public PillTone Tone { get; } = CheckInCard.PillToneOf(checkIn);

        public string Label
        {
            get => label.Length > 0 ? label : CheckInCard.ShortLabel(CheckIn).Current;
            private set => SetProperty(ref label, value);
        }

        public ImageSource? Photo
        {
            get => photo;
            private set => SetProperty(ref photo, value);
        }

        public void ApplyLanguage()
        {
            Label = CheckInCard.ShortLabel(CheckIn).Current;
            OnPropertyChanged(nameof(NameDirection));
            Time = DateText.Time(CheckIn.At);
        }

        public async Task LoadPhotoAsync(IGymApi api) => Photo = await PhotoCache.GetAsync(api, CheckIn.PhotoUrl).ConfigureAwait(true);
    }
}
