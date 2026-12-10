using System.Collections.ObjectModel;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI.Controls;
using Gym.UI.Hardware;

namespace Gym.UI.Attendance;

/// <summary>
/// The staff attendance kiosk (H1, docs/PLAN.md decision 9): waits for a scan and nothing else (no adding, no editing).
/// A staff member is identified by his QR card (<c>TFS-</c>; a USB scanner in keyboard mode anywhere in the window, or
/// the webcam through <see cref="OnCameraCode"/>), by his ID card (the scanner types it; the national number is read with
/// <see cref="TolerantIdCardParser"/>) or by a finger (<see cref="IFingerprintReader"/>; "not connected" until the
/// device arrives, everything else works without it). Each punch toggles in / out on the server; a second scan within 2
/// minutes is the same punch. The big card shows the result with a sound; the side list shows who is in now (today),
/// kept up to date with <see cref="ApplyPunch"/> (live events) and a reload every minute.
/// <para>
/// Hosts: the Reception app's Staff attendance page (signed in, <see cref="StationKioskBackend"/>, with the camera) and
/// <c>Gym.Admin.exe --attendance-kiosk</c> on the server PC (no login, <see cref="ServerPcKioskBackend"/>).
/// <see cref="FullScreenToggleRequested"/> asks the host for full screen (Esc leaves it, see <see cref="KioskWindow"/>).
/// </para>
/// </summary>
public partial class StaffKioskView : UserControl
{
    /// <summary>The result stays this long, then the card waits for the next scan.</summary>
    public static readonly TimeSpan ResultShownFor = TimeSpan.FromSeconds(12);

    /// <summary>Today's list is loaded again this often (and sooner after a failed load).</summary>
    public static readonly TimeSpan RefreshEvery = TimeSpan.FromMinutes(1);

    public static readonly TimeSpan RetryEvery = TimeSpan.FromSeconds(10);

    /// <summary>A scanner types an ID card in one burst; it is read once the keys pause this long.</summary>
    public static readonly TimeSpan ScanPause = TimeSpan.FromMilliseconds(400);

    /// <summary>Fewer characters than this in a burst are a key pressed by hand, not a scan.</summary>
    public const int MinScanLength = 8;

    private readonly IKioskBackend backend;
    private readonly IFingerprintReader reader;
    private readonly Func<string> station;
    private readonly bool isSample;
    private readonly KeyboardWedge wedge = new();
    private readonly StringBuilder typed = new();
    private readonly DispatcherTimer typedTimer;
    private readonly DispatcherTimer clockTimer;
    private readonly DispatcherTimer resultTimer;
    private readonly DispatcherTimer refreshTimer;
    private readonly KioskScanDebouncer cameraDebouncer = new();
    private readonly SemaphoreSlim punchGate = new(1, 1);
    private readonly WhoIsIn whoIsIn = new();
    private readonly ObservableCollection<PresentRow> rows = [];
    private readonly FingerprintScanLoop fingerLoop;
    private readonly Dictionary<int, (System.Windows.Media.ImageSource? Photo, DateTime At)> photos = [];
    private PunchResultDto? shownResult;
    private (KioskProblem Problem, string? Detail)? shownProblem;
    private (KioskProblem Problem, string? Detail)? loadProblem;
    private bool todayLoaded;
    private bool fullScreen;
    private Window? window;

    /// <param name="backend">Where punches go (signed-in station or the server PC's local-only endpoints).</param>
    /// <param name="reader">The fingerprint reader (<see cref="NotConnectedFingerprintReader.Instance"/> for now).</param>
    /// <param name="station">The station name sent with each punch.</param>
    /// <param name="isSample">Smoke screenshots: no keyboard hook, no sound, no timers that change the card.</param>
    public StaffKioskView(IKioskBackend backend, IFingerprintReader reader, Func<string> station, bool isSample)
    {
        ArgumentNullException.ThrowIfNull(backend);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(station);
        this.backend = backend;
        this.reader = reader;
        this.station = station;
        this.isSample = isSample;
        InitializeComponent();
        PresentList.ItemsSource = rows;

        typedTimer = new DispatcherTimer { Interval = ScanPause };
        typedTimer.Tick += (_, _) => OnTypingPaused();
        clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        clockTimer.Tick += (_, _) => RenderClock();
        resultTimer = new DispatcherTimer { Interval = ResultShownFor };
        resultTimer.Tick += (_, _) =>
        {
            resultTimer.Stop();
            Reset();
        };
        refreshTimer = new DispatcherTimer { Interval = RefreshEvery };
        refreshTimer.Tick += async (_, _) => await LoadAsync().ConfigureAwait(true);

        fingerLoop = new FingerprintScanLoop(
            reader,
            ct => backend.GetFingerprintTemplatesAsync(ct),
            id => Dispatcher.InvokeAsync(() => OnFingerAsync(id)).Task.Unwrap());
        reader.StateChanged += (_, _) => Dispatcher.InvokeAsync(RenderReader);

        Loaded += (_, _) => OnAttached();
        Unloaded += (_, _) => OnDetached();
        IsVisibleChanged += (_, _) => SyncWindow();
        ApplyLanguage();
    }

    /// <summary>The full screen button was pressed (or Esc in full screen): the host switches.</summary>
    public event EventHandler? FullScreenToggleRequested;

    /// <summary>The server PC kiosk shows a red banner when today's list cannot be loaded (not the server PC, server down).</summary>
    public bool ShowsLoadProblems { get; set; }

    /// <summary>The webcam picture (Reception), above who is in now. Null: none.</summary>
    public FrameworkElement? CameraContent
    {
        get => CameraHost.Content as FrameworkElement;
        set
        {
            CameraHost.Content = value;
            var has = value is not null;
            CameraHost.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
            CameraRow.Height = has ? new GridLength(0.85, GridUnitType.Star) : new GridLength(0);
            CameraRow.MinHeight = has ? 150 : 0;
            CameraGap.Height = new GridLength(has ? 12 : 0);
        }
    }

    /// <summary>Controls in the header before the full screen button (the server PC kiosk: EN / عربي and the theme).</summary>
    public FrameworkElement? HeaderExtra
    {
        get => HeaderExtraHost.Content as FrameworkElement;
        set
        {
            HeaderExtraHost.Content = value;
            HeaderExtraHost.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>The logo and "Staff attendance" in the header (a window of its own; the Reception page has the shell's title).</summary>
    public bool ShowsTitle
    {
        get => TitleText.Visibility == Visibility.Visible;
        set
        {
            TitleText.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            LogoTile.Visibility = TitleText.Visibility;
        }
    }

    public bool IsFullScreen
    {
        get => fullScreen;
        set
        {
            fullScreen = value;
            RenderFullScreenButton();
        }
    }

    /// <summary>What today's list load ran into, or null.</summary>
    public KioskProblem? LoadProblem => loadProblem?.Problem;

    /// <summary>The result on the card (null while waiting or for a problem).</summary>
    public PunchResultDto? ShownResult => shownResult;

    /// <summary>v0.8: a staff photo is kept this long, then asked for again (a new photo shows on the next punches).</summary>
    public static readonly TimeSpan PhotoMaxAge = TimeSpan.FromMinutes(5);

    /// <summary>v0.8: the photo of the result on the card (null: none, or not loaded yet).</summary>
    public System.Windows.Media.ImageSource? ShownPhoto { get; private set; }

    /// <summary>v0.8: the load of the shown result's photo (the smoke screenshots wait for it).</summary>
    public Task PhotoLoading { get; private set; } = Task.CompletedTask;

    public KioskProblem? ShownProblem => shownProblem?.Problem;

    /// <summary>Who is in now (for the hosts' smoke states and tests).</summary>
    public WhoIsIn WhoIsIn => whoIsIn;

    /// <summary>Loads today's list (who is in now). A failure is shown (banner or a line in the list), never thrown.</summary>
    public async Task LoadAsync(CancellationToken ct = default)
    {
        try
        {
            var today = await backend.GetTodayAsync(ct).ConfigureAwait(true);
            whoIsIn.Load(today);
            todayLoaded = true;
            loadProblem = null;
        }
        catch (Exception ex) when (KioskErrors.IsExpected(ex) && !ct.IsCancellationRequested)
        {
            if (ErrorText.IsSessionExpired(ex))
            {
                return;
            }

            loadProblem = (KioskErrors.Classify(ex), ErrorText.Describe(ex, UiLanguage.Current));
        }

        refreshTimer.Interval = loadProblem is null ? RefreshEvery : RetryEvery;
        RenderList();
        RenderProblem();
    }

    /// <summary>A code the webcam saw (it sees it in many frames: the first sighting punches).</summary>
    public void OnCameraCode(string code)
    {
        if (IsVisible && !string.IsNullOrWhiteSpace(code) && cameraDebouncer.ShouldPunch(code, DateTime.UtcNow))
        {
            _ = ScanAsync(code);
        }
    }

    /// <summary>Handles a scanned text: a staff card or an ID card punches; anything else shows why nothing happened.</summary>
    public Task ScanAsync(string text)
    {
        var scan = KioskInput.Classify(text);
        switch (scan.Kind)
        {
            case KioskScanKind.MemberCard:
                ShowProblem(KioskProblem.MemberCard);
                return Task.CompletedTask;
            case KioskScanKind.Unreadable:
                ShowProblem(KioskProblem.Unreadable);
                return Task.CompletedTask;
        }

        return KioskInput.RequestFor(scan, station()) is { } request ? PunchAsync(request) : Task.CompletedTask;
    }

    /// <summary>Sends a punch and shows the result (or the problem).</summary>
    public async Task PunchAsync(PunchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        await punchGate.WaitAsync().ConfigureAwait(true);
        try
        {
            var result = await backend.PunchAsync(request).ConfigureAwait(true);
            ShowResult(result);
        }
        catch (Exception ex) when (KioskErrors.IsExpected(ex))
        {
            if (!ErrorText.IsSessionExpired(ex))
            {
                ShowProblem(KioskErrors.Classify(ex), ErrorText.Describe(ex, UiLanguage.Current));
            }
        }
        finally
        {
            punchGate.Release();
        }
    }

    /// <summary>Shows a punch result (also used by the smoke screenshots for a punch made at a given time).</summary>
    public void ShowResult(PunchResultDto result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Punch is { } punch)
        {
            ApplyPunch(punch);
        }

        shownResult = result;
        shownProblem = null;
        ShownPhoto = null;
        Render();
        Announce(KioskCard.For(result, UiLanguage.Current).Sound);
        PhotoLoading = ShowPhotoAsync(result);
    }

    /// <summary>Shows a problem on the card (nothing was recorded).</summary>
    public void ShowProblem(KioskProblem problem, string? detail = null)
    {
        shownResult = null;
        ShownPhoto = null;
        shownProblem = (problem, detail);
        Render();
        Announce(KioskCard.For(problem, detail, UiLanguage.Current).Sound);
    }

    /// <summary>A punch from another desk (live event) or from this one: updates who is in now.</summary>
    public void ApplyPunch(PunchDto punch)
    {
        ArgumentNullException.ThrowIfNull(punch);
        if (whoIsIn.Apply(punch))
        {
            RenderList();
        }
    }

    /// <summary>Back to waiting for a scan.</summary>
    public void Reset()
    {
        resultTimer.Stop();
        shownResult = null;
        ShownPhoto = null;
        shownProblem = null;
        Render();
    }

    /// <summary>After the EN / عربي switch: every text set from code.</summary>
    public void ApplyLanguage()
    {
        RenderClock();
        RenderReader();
        RenderFullScreenButton();
        RenderProblem();
        RenderList();
        Render();
    }

    // Attached to a window: the scanner keys, the clock, the reload, the fingerprint reader.

    private void OnAttached()
    {
        SyncWindow();
        RenderClock();
        clockTimer.Start();
        if (!isSample)
        {
            refreshTimer.Start();
            fingerLoop.Start();
        }
    }

    private void OnDetached()
    {
        SyncWindow();
        clockTimer.Stop();
        refreshTimer.Stop();
        typedTimer.Stop();
        typed.Clear();
        wedge.Reset();
        _ = fingerLoop.StopAsync();
    }

    /// <summary>Hooks the keys of the window the view is in now (it moves to a full screen window and back).</summary>
    private void SyncWindow()
    {
        var current = isSample ? null : Window.GetWindow(this);
        if (ReferenceEquals(current, window))
        {
            return;
        }

        if (window is not null)
        {
            window.PreviewKeyDown -= OnWindowPreviewKeyDown;
            window.PreviewTextInput -= OnWindowPreviewTextInput;
        }

        window = current;
        if (window is not null)
        {
            window.PreviewKeyDown += OnWindowPreviewKeyDown;
            window.PreviewTextInput += OnWindowPreviewTextInput;
        }
    }

    /// <summary>Typing in a dialog over the page (a text box that is not ours) is not a scan.</summary>
    private bool IgnoresKeys() =>
        !IsVisible || (Keyboard.FocusedElement is DependencyObject focused && focused is TextBoxBase && !IsAncestorOf(focused));

    // A USB scanner in keyboard mode. A staff card ("TFS-…", or a member QR) is read by key position, so an Arabic
    // keyboard layout does not matter, and ends with Enter. An ID card is read from the typed text once the keys pause
    // (its fields may be split by Enter or Tab).
    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.IsRepeat || IgnoresKeys())
        {
            return;
        }

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Enter)
        {
            if (wedge.Enter(e.Timestamp) is { } code
                && KioskInput.Classify(code).Kind is KioskScanKind.StaffCard or KioskScanKind.MemberCard)
            {
                e.Handled = true;
                typedTimer.Stop();
                typed.Clear();
                _ = ScanAsync(code);
            }
            else if (typed.Length > 0)
            {
                e.Handled = true;
                typed.Append('\n');
                RestartTypedTimer();
            }

            return;
        }

        if (key == Key.Tab && typed.Length > 0)
        {
            e.Handled = true;
            typed.Append('\t');
            RestartTypedTimer();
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

    private void OnWindowPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (IgnoresKeys() || string.IsNullOrEmpty(e.Text) || (typed.Length == 0 && string.IsNullOrWhiteSpace(e.Text)))
        {
            return;
        }

        typed.Append(e.Text);
        RestartTypedTimer();
    }

    private void RestartTypedTimer()
    {
        typedTimer.Stop();
        typedTimer.Start();
    }

    private void OnTypingPaused()
    {
        typedTimer.Stop();
        var text = typed.ToString();
        typed.Clear();
        if (text.Trim().Length >= MinScanLength)
        {
            _ = ScanAsync(text);
        }
    }

    private async Task OnFingerAsync(long? templateId)
    {
        if (!IsVisible)
        {
            return;
        }

        if (templateId is { } id)
        {
            await PunchAsync(new PunchRequest(station(), FingerprintId: id)).ConfigureAwait(true);
        }
        else
        {
            ShowProblem(KioskProblem.FingerNotRecognised);
        }
    }

    /// <summary>
    /// v0.8: the staff member's photo on the card after his punch (kept a few minutes per person). A photo that cannot be
    /// loaded (none, not on this PC yet, the server away) leaves the card without one: the punch is what counts.
    /// </summary>
    private async Task ShowPhotoAsync(PunchResultDto result)
    {
        if (result.StaffId is not { } staffId)
        {
            return;
        }

        if (!photos.TryGetValue(staffId, out var cached) || DateTime.UtcNow - cached.At > PhotoMaxAge)
        {
            System.Windows.Media.ImageSource? photo = null;
            try
            {
                photo = Gym.UI.Controls.Images.FromBytes(await backend.GetStaffPhotoAsync(staffId).ConfigureAwait(true), 320);
            }
            catch (Exception ex) when (KioskErrors.IsExpected(ex))
            {
            }

            cached = (photo, DateTime.UtcNow);
            photos[staffId] = cached;
        }

        if (ReferenceEquals(shownResult, result))
        {
            ShownPhoto = cached.Photo;
            RenderPhoto();
        }
    }

    private void RenderPhoto()
    {
        ResultPhoto.Background = ShownPhoto is { } photo ? new System.Windows.Media.ImageBrush(photo) { Stretch = System.Windows.Media.Stretch.UniformToFill } : null;
        ResultPhoto.Visibility = ShownPhoto is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Announce(KioskSound sound)
    {
        if (isSample)
        {
            return;
        }

        KioskSounds.Play(sound);
        resultTimer.Stop();
        resultTimer.Start();
    }

    private void OnFullScreenClick(object sender, RoutedEventArgs e) => FullScreenToggleRequested?.Invoke(this, EventArgs.Empty);

    private async void OnRetryClick(object sender, RoutedEventArgs e) => await LoadAsync().ConfigureAwait(true);

    // Rendering

    private void Render()
    {
        var language = UiLanguage.Current;
        var model = shownResult is { } result ? KioskCard.For(result, language)
            : shownProblem is { } problem ? KioskCard.For(problem.Problem, problem.Detail, language)
            : null;
        RenderPhoto();
        if (model is null)
        {
            ResultPanel.Visibility = Visibility.Collapsed;
            WaitingPanel.Visibility = Visibility.Visible;
            ResultCard.SetResourceReference(Border.BorderBrushProperty, "Brush.Line");
            return;
        }

        ResultPanel.Visibility = Visibility.Visible;
        WaitingPanel.Visibility = Visibility.Collapsed;
        var (color, fill, soft, line) = ToneBrushes(model.Tone);
        ResultCard.SetResourceReference(Border.BorderBrushProperty, line);
        ResultStrip.SetResourceReference(Border.BackgroundProperty, soft);
        ResultBadge.SetResourceReference(Border.BackgroundProperty, fill);
        ResultHeadline.SetResourceReference(TextBlock.ForegroundProperty, color);
        ResultIcon.Data = model.Tone switch
        {
            KioskTone.Good => KioskIcons.ClockIn,
            KioskTone.Info => KioskIcons.ClockOut,
            KioskTone.Warning when model.Direction is not null => UiIcons.Clock,
            KioskTone.Warning => UiIcons.Alert,
            _ => UiIcons.Close,
        };
        ResultHeadline.Text = model.Headline;

        SetOptional(ResultName, model.Name);
        SetOptional(ResultPosition, model.Position);
        var hasPunch = model.Direction is not null;
        DirectionRow.Visibility = hasPunch ? Visibility.Visible : Visibility.Collapsed;
        FactsPanel.Visibility = hasPunch ? Visibility.Visible : Visibility.Collapsed;
        DirectionText.Text = model.Direction ?? "";
        DirectionText.SetResourceReference(TextBlock.ForegroundProperty, model.IsIn ? "Brush.Good" : "Brush.Accent");
        TimeText.Text = model.Time ?? "";
        BidiText.SetText(ShiftValue, model.Shift);
        WorkedFact.Visibility = model.Worked is null ? Visibility.Collapsed : Visibility.Visible;
        WorkedValue.Text = BidiText.FixNumbers(model.Worked, language);

        NotesPanel.Children.Clear();
        foreach (var note in model.Notes)
        {
            NotesPanel.Children.Add(NoteRow(note, language));
        }
    }

    private static void SetOptional(TextBlock block, string? text)
    {
        block.Visibility = string.IsNullOrWhiteSpace(text) ? Visibility.Collapsed : Visibility.Visible;
        BidiText.SetText(block, text);
    }

    private static (string Color, string Fill, string Soft, string Line) ToneBrushes(KioskTone tone) => tone switch
    {
        KioskTone.Good => ("Brush.Good", "Brush.GoodFill", "Brush.GoodSoft", "Brush.GoodLine"),
        KioskTone.Info => ("Brush.Accent", "Brush.AccentFill", "Brush.AccentSoft", "Brush.AccentLine"),
        KioskTone.Warning => ("Brush.Warning", "Brush.WarningFill", "Brush.WarningSoft", "Brush.WarningLine"),
        _ => ("Brush.Bad", "Brush.BadFill", "Brush.BadSoft", "Brush.BadLine"),
    };

    private static DockPanel NoteRow(KioskNote note, AppLanguage language)
    {
        var (color, _, _, _) = ToneBrushes(note.Tone);
        var row = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        var icon = new Icon
        {
            Data = note.Tone switch
            {
                KioskTone.Warning => UiIcons.Clock,
                KioskTone.Bad => UiIcons.Alert,
                _ => UiIcons.Info,
            },
            Size = 22,
            Margin = new Thickness(0, 2, 10, 0),
            VerticalAlignment = VerticalAlignment.Top,
        };
        icon.SetResourceReference(Icon.ForegroundProperty, color);
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);
        var text = new TextBlock { FontSize = 18, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        text.SetResourceReference(TextBlock.ForegroundProperty, color);
        text.Text = BidiText.FixNumbers(note.Text, language);
        row.Children.Add(text);
        return row;
    }

    private void RenderClock()
    {
        var now = DateTime.Now;
        ClockText.Text = now.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        DateLine.Text = DateText.LongDate(now, UiLanguage.Current);
    }

    private void RenderReader()
    {
        var language = UiLanguage.Current;
        var (text, brief, brush) = reader.State switch
        {
            FingerprintReaderState.Ready => (KioskText.ReaderReady, KioskText.MethodReady, "Brush.Good"),
            FingerprintReaderState.Error => (KioskText.ReaderError, KioskText.ReaderError, "Brush.Bad"),
            _ => (KioskText.ReaderNotConnected, KioskText.ReaderNotConnectedShort, "Brush.TextSecondary"),
        };
        ReaderText.Text = text.For(language);
        ReaderText.SetResourceReference(TextBlock.ForegroundProperty, brush);
        ReaderIcon.SetResourceReference(Icon.ForegroundProperty, brush);
        FingerMethodState.Text = brief.For(language);
        FingerMethodState.SetResourceReference(TextBlock.ForegroundProperty, brush);
        FingerMethodIcon.SetResourceReference(Icon.ForegroundProperty, reader.State == FingerprintReaderState.Ready ? "Brush.Accent" : brush);
    }

    private void RenderFullScreenButton()
    {
        var text = (fullScreen ? KioskText.ExitFullScreen : KioskText.FullScreen).For(UiLanguage.Current);
        ThemeAssist.SetIcon(FullScreenButton, fullScreen ? KioskIcons.ExitFullScreen : KioskIcons.FullScreen);
        FullScreenButton.ToolTip = text;
        AutomationProperties.SetName(FullScreenButton, text);
    }

    private void RenderProblem()
    {
        var language = UiLanguage.Current;
        if (!ShowsLoadProblems || loadProblem is not { } problem)
        {
            ProblemBanner.Visibility = Visibility.Collapsed;
            return;
        }

        var model = KioskCard.For(problem.Problem, problem.Detail, language);
        ProblemTitle.Text = model.Headline;
        ProblemText.Text = problem.Problem == KioskProblem.ServerDown
            ? KioskText.ServerDownBanner.For(language)
            : BidiText.FixNumbers(string.Join(" ", model.Notes.Select(n => n.Text)), language);
        ProblemBanner.Visibility = Visibility.Visible;
    }

    private void RenderList()
    {
        var language = UiLanguage.Current;
        rows.Clear();
        foreach (var person in whoIsIn.Present)
        {
            rows.Add(new PresentRow(person.Name, BidiText.FixNumbers(KioskText.Since.Format(language, DateText.Time(person.Since)), language)));
        }

        InNowTitle.Text = todayLoaded
            ? BidiText.FixNumbers(KioskText.InNow.Format(language, whoIsIn.Count), language)
            : KioskText.InNowTitle.For(language);
        var empty = rows.Count == 0;
        NobodyText.Text = (todayLoaded || loadProblem is null ? KioskText.NobodyIn : KioskText.ListNotLoaded).For(language);
        NobodyText.Visibility = empty && (todayLoaded || loadProblem is not null) ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>A person in the side list.</summary>
    public sealed class PresentRow(string name, string sinceText)
    {
        public string Name { get; } = name;

        public string SinceText { get; } = sinceText;

        /// <summary>The first letter of the name, in the round badge.</summary>
        public string Initial { get; } = string.IsNullOrWhiteSpace(name) ? "?" : name.Trim()[..1];

        public FlowDirection NameDirection => BidiText.HasRtl(Name) ? UiLanguage.Instance.FlowDirection : FlowDirection.LeftToRight;
    }
}
