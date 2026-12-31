using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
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
using Gym.UI.Station;
using Gym.UI.Updates;

namespace Gym.Reception.Pages;

/// <summary>
/// New member: ID scan (USB 2D scanner in keyboard mode, read by <see cref="IIdCardParser"/>), phone, webcam photo,
/// member type and plan, then Save creates the member with the first payment (and the private training service for a
/// private trainer) and shows the member QR. The raw scan text stays in the scan box only; nothing of it is stored.
/// </summary>
public partial class NewMemberPage : PageView, IUnfinishedWork
{
    /// <summary>A made-up scan for the smoke screenshots (no real person).</summary>
    internal const string SampleScan = "نور|خالد|المصري|هالة|14/03/1999|دمشق|01234567890";

    private readonly IIdCardParser parser = new TolerantIdCardParser();
    private readonly DispatcherTimer scanTimer;
    private readonly PhoneInput phone;
    private IReadOnlyList<PlanDto> plans = [];
    private PlanDto? selectedPlan;
    private decimal serviceFee;
    private byte[]? photo;
    private MemberDto? saved;
    private IdCardFields? lastScan;
    private bool cameraOwned;
    private (FingerPosition Finger, FingerprintEnrollment Enrollment)? pendingFinger;
    private readonly PageGate gate;
    private string? fieldsKey;

    public NewMemberPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
        phone = new PhoneInput(null);
        PhoneHost.Content = phone;
        QrView.Ui = Context.Ui;
        scanTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        scanTimer.Tick += (_, _) =>
        {
            scanTimer.Stop();
            ApplyScan(ScanBox.Text);
        };
        Unloaded += (_, _) => StopCamera();
        System.ComponentModel.PropertyChangedEventManager.AddHandler(ExchangeRates.Current, OnRateChanged, string.Empty);

        // H1: the manager's permission for new members, and the fingerprint (members.edit, the reader).
        gate = new PageGate(this, PermissionNames.MembersCreate, ReceptionText.NewMember);
        gate.Access.Changed += async (_, _) =>
        {
            ShowFingerprint();
            if (IsVisible)
            {
                await OnShownAsync(CancellationToken.None).ConfigureAwait(true);
            }
        };
        FingerprintDevice.Reader.StateChanged += (_, _) => Dispatcher.InvokeAsync(ShowFingerprint);
        ShowPhoto();
        ShowScanStatus();
        ShowFingerprint();
    }

    /// <summary>Something was typed, scanned or photographed, and the member is not saved yet.</summary>
    public bool HasUnfinishedWork =>
        saved is null && (photo is not null || pendingFinger is not null
            || new[] { ScanBox, FirstBox, FatherBox, LastBox, MotherBox, BirthDateBox, BirthPlaceBox, NationalNoBox, phone.Box }.Any(box => box.Text.Length > 0));

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        if (!await gate.CheckAsync(cancellationToken).ConfigureAwait(true))
        {
            StopCamera();
            return;
        }

        ShowFingerprint();
        await LoadListsAsync(cancellationToken).ConfigureAwait(true);
        plans = await Context.Api.GetPlansAsync(ct: cancellationToken).ConfigureAwait(true);
        serviceFee = (await Context.Api.GetSettingsAsync(cancellationToken).ConfigureAwait(true)).PrivateTrainingMonthlyFee;
        selectedPlan = plans.FirstOrDefault(p => p.Id == selectedPlan?.Id) ?? plans.FirstOrDefault(p => p.Days == ReceptionDialogs.DefaultPlanDays) ?? plans.FirstOrDefault();
        BuildPlanChoices();
        UpdateSummary();

        if (Context.IsSample)
        {
            PhotoCamera.ShowSample();
        }
        else if (photo is null && saved is null)
        {
            StartCamera();
        }

        if (saved is null && ScanBox.Text.Length == 0)
        {
            ScanBox.Focus();
        }
    }

    /// <summary>
    /// H2: the manager's own member fields and the payment methods (this PC's copy, also offline). The fields keep what is
    /// typed when they did not change.
    /// </summary>
    private async Task LoadListsAsync(CancellationToken ct)
    {
        try
        {
            var fields = MemberFields.Active(await Context.Api.GetCustomFieldsAsync(CustomFieldEntity.Member, ct: ct).ConfigureAwait(true));
            var ids = string.Join(",", fields.Select(f => f.Id + ":" + (int)f.Kind + ":" + f.LabelEn + ":" + f.Options.Count));
            if (ids != fieldsKey)
            {
                fieldsKey = ids;
                FieldsForm.Load(fields, FieldsForm.HasFields ? FieldsForm.Read() : null);
            }

            FieldsCard.Visibility = FieldsForm.HasFields ? Visibility.Visible : Visibility.Collapsed;
            MethodPicker.Show(PaymentMethods.Offered(await Context.Api.GetPaymentMethodsAsync(ct: ct).ConfigureAwait(true)));
            ShowMethod();
        }
        catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException)
        {
            // Shown without them (cash); they come with the next visit.
        }
    }

    private void OnMethodChanged(object? sender, EventArgs e) => ShowMethod();

    /// <summary>The "Payment" fact: the method chosen (cash by default).</summary>
    private void ShowMethod() =>
        PaymentText.Text = MethodPicker.Selected is { } method ? PaymentMethods.Name(method, Context.Language) : ReceptionText.Cash.For(Context.Language);

    public override void OnLanguageChanged()
    {
        phone.ApplyLanguage();
        MethodPicker.ApplyLanguage();
        ShowMethod();
        PhotoCamera.ApplyLanguage();
        BuildPlanChoices();
        UpdateSummary();
        ShowPhoto();
        ShowScanStatus();
        ShowBirthDateHint();
        ShowFingerprint();
        gate.ApplyLanguage();
        if (saved is not null)
        {
            ShowSaved();
        }
    }

    /// <summary>Smoke screenshots: the form filled in from a sample scan, with a phone, a photo and the 3-month plan.</summary>
    internal Task FillSampleAsync()
    {
        RegularChoice.IsChecked = true;
        CurrencyChoice.Currency = Currency.Usd;
        ScanBox.Text = SampleScan;
        scanTimer.Stop();
        ApplyScan(ScanBox.Text);
        phone.Box.Text = "944 765 210";
        photo = PlaceholderPhoto.Create(7, 320);
        ShowPhoto();
        if (plans.FirstOrDefault(p => p.Days == 90) is { } ninetyDays)
        {
            selectedPlan = ninetyDays;
            BuildPlanChoices();
        }

        // H2: the manager's own fields filled in, and paid by card.
        FieldsForm.FillSample();
        MethodPicker.Choose(1);
        UpdateSummary();
        return Task.CompletedTask;
    }

    /// <summary>
    /// Smoke screenshots (H3): the member just saved; the membership terms step over the page, ticked and signed on the
    /// screen (the screenshot closes it; nothing is recorded).
    /// </summary>
    internal Task ShowTermsSampleAsync()
    {
        if (saved is { } member)
        {
            _ = TermsDialogs.AcceptAsync(Context, member, AcceptanceContext.Registration, sample: true);
        }

        return Task.CompletedTask;
    }

    /// <summary>Smoke screenshots: a new form (after a saved member), filled in as a private trainer paying in Syrian pounds.</summary>
    internal Task NewSampleSypAsync()
    {
        if (saved is not null)
        {
            OnAnotherClick(this, new RoutedEventArgs());
        }

        return FillSampleSypAsync();
    }

    /// <summary>Smoke screenshots: the filled-in form as a private trainer paying in Syrian pounds (membership + service).</summary>
    internal async Task FillSampleSypAsync()
    {
        await FillSampleAsync().ConfigureAwait(true);
        TrainerChoice.IsChecked = true;
        ServiceCheck.IsChecked = true;
        CurrencyChoice.Currency = Currency.Syp;
        UpdateSummary();
    }

    /// <summary>Smoke screenshots: saves the filled-in sample form (creates the member in the sample data; no terms step).</summary>
    internal Task SaveSampleAsync() => SaveAsync(askTerms: false);

    // ID scan

    private void OnScanTextChanged(object sender, TextChangedEventArgs e)
    {
        scanTimer.Stop();
        if (ScanBox.Text.Length > 0)
        {
            scanTimer.Start();
        }
    }

    private void OnRescanClick(object sender, RoutedEventArgs e)
    {
        ScanBox.Clear();
        lastScan = null;
        ShowScanStatus();
        ScanBox.Focus();
    }

    /// <summary>Fills the fields found in the scan; fields it does not find keep what is typed.</summary>
    private void ApplyScan(string raw)
    {
        var fields = parser.Parse(raw);
        lastScan = fields;
        Fill(FirstBox, fields.FirstName);
        Fill(FatherBox, fields.FatherName);
        Fill(LastBox, fields.LastName);
        Fill(MotherBox, fields.MotherName);
        Fill(BirthPlaceBox, fields.BirthPlace);
        Fill(NationalNoBox, fields.NationalNo);
        if (fields.BirthDate is { } birth)
        {
            BirthDateBox.Text = birth.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        }

        ShowScanStatus();
    }

    private static void Fill(TextBox box, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            box.Text = value;
        }
    }

    private void ShowScanStatus()
    {
        var language = Context.Language;
        var (text, icon, brush) = lastScan switch
        {
            null => (ReceptionText.ScanHint.For(language), UiIcons.Info, "Brush.TextSecondary"),
            { IsEmpty: true } => (ReceptionText.ScanNotRecognised.For(language), UiIcons.Alert, "Brush.Warning"),
            { } read => (ReceptionText.ScanRead.Format(language, read.Count), UiIcons.Check, "Brush.Good"),
        };
        ScanStatus.Text = BidiText.FixNumbers(text, language);
        ScanStatusIcon.Data = icon;
        ScanStatusIcon.SetResourceReference(Icon.ForegroundProperty, brush);
    }

    private void OnBirthDateChanged(object sender, TextChangedEventArgs e) => ShowBirthDateHint();

    private void ShowBirthDateHint()
    {
        var language = Context.Language;
        var text = BirthDateBox.Text.Trim();
        BirthDateField.Error = null;
        BirthDateField.Hint = text.Length > 0 && TolerantIdCardParser.ReadDate(text) is { } date ? DateText.ShortDate(date, language) : null;
    }

    // Photo

    private void StartCamera()
    {
        CameraFeed.Shared.Acquire(this, Context.Station.CameraName, decodeQr: false);
        PhotoCamera.Attach(CameraFeed.Shared);
        cameraOwned = true;
    }

    private void StopCamera()
    {
        if (cameraOwned)
        {
            PhotoCamera.Detach();
            CameraFeed.Shared.Release(this);
            cameraOwned = false;
        }
    }

    private void OnPhotoClick(object sender, RoutedEventArgs e)
    {
        if (photo is not null)
        {
            photo = null;
            ShowPhoto();
            if (!Context.IsSample)
            {
                StartCamera();
            }

            return;
        }

        var jpeg = Context.IsSample ? null : CameraFeed.Shared.CaptureSquareJpeg();
        if (jpeg is null)
        {
            PhotoStatus.Text = ReceptionText.NoCameraPicture.For(Context.Language);
            return;
        }

        photo = jpeg;
        StopCamera();
        ShowPhoto();
    }

    private void ShowPhoto()
    {
        var language = Context.Language;
        PhotoImage.Source = Images.FromBytes(photo);
        PhotoFrame.Visibility = photo is null ? Visibility.Collapsed : Visibility.Visible;
        PhotoButton.Content = (photo is null ? ReceptionText.TakePhoto : ReceptionText.Retake).For(language);
        PhotoButton.SetResourceReference(StyleProperty, photo is null ? "Button.Primary" : "Button.Secondary");
        PhotoStatus.Text = photo is null ? ReceptionText.PhotoHint.For(language) : ReceptionText.PhotoTaken.For(language);
    }

    // Fingerprint (H1): read before saving, enrolled on the server right after the member is created.

    private async void OnEnrollFingerClick(object sender, RoutedEventArgs e)
    {
        if (await FingerprintDialogs.ReadAsync(Context, FingerprintDevice.Reader).ConfigureAwait(true) is { } read)
        {
            pendingFinger = read;
            ShowFingerprint();
        }
    }

    private void ShowFingerprint()
    {
        var language = Context.Language;
        var ready = FingerprintDevice.Reader.State == FingerprintReaderState.Ready;
        var edit = gate.Access.Allows(PermissionNames.MembersEdit);
        FingerprintStatus.Text = pendingFinger is { } finger
            ? ReceptionHrText.EnrolledPending.Format(language, ReceptionHrText.FingerName(finger.Finger).For(language))
            : ReceptionHrText.NotEnrolled.For(language);
        FingerprintReaderText.Text = ready ? "" : KioskText.ReaderNotConnected.For(language);
        FingerprintReaderText.Visibility = ready ? Visibility.Collapsed : Visibility.Visible;
        EnrollFingerButton.IsEnabled = ready && edit && saved is null;
        ToolTipService.SetShowOnDisabled(EnrollFingerButton, true);
        EnrollFingerButton.ToolTip = !edit ? ReceptionHrText.ActionNotAllowed.For(language)
            : !ready ? KioskText.ReaderNotConnected.For(language)
            : null;
    }

    // Type and plan

    private void BuildPlanChoices()
    {
        PlanChoices.ItemsSource = PlanCards(plans, selectedPlan?.Id, Context.Language, saved is null, plan =>
        {
            selectedPlan = plan;
            UpdateSummary();
        });
    }

    /// <summary>
    /// One card per plan, one chosen at a time. The group name is needed: cards given to an ItemsControl as its source have
    /// no logical parent, and without one WPF does not know that they belong together. Until 0.9.0 every card that was
    /// pressed stayed chosen, and going back to an earlier one did nothing.
    /// </summary>
    internal static IReadOnlyList<RadioButton> PlanCards(
        IReadOnlyList<PlanDto> plans, int? selectedId, AppLanguage language, bool enabled, Action<PlanDto> choose)
    {
        var buttons = new List<RadioButton>();
        foreach (var plan in plans)
        {
            var content = new StackPanel();
            content.Children.Add(new TextBlock { Text = PlanLengthText.Days(plan.Days, language), FontWeight = FontWeights.SemiBold, FontSize = 15 });
            content.Children.Add(new MoneyText { Amount = plan.Price, FontSize = 14, Margin = new Thickness(0, 4, 0, 0) });
            content.Children.Add(new SypText { Amount = plan.Price, FontSize = 12, Margin = new Thickness(0, 2, 0, 0) });
            var button = new RadioButton { Content = content, GroupName = "NewMemberPlan", Margin = new Thickness(0, 0, 8, 8), Tag = plan, IsEnabled = enabled };
            button.SetResourceReference(StyleProperty, "Choice.Card");
            button.IsChecked = plan.Id == selectedId;
            button.Checked += (_, _) => choose(plan);
            buttons.Add(button);
        }

        return buttons;
    }

    private void OnTypeChecked(object sender, RoutedEventArgs e)
    {
        if (IsInitialized)
        {
            UpdateSummary();
        }
    }

    private void OnServiceChanged(object sender, RoutedEventArgs e)
    {
        if (IsInitialized)
        {
            UpdateSummary();
        }
    }

    private void OnCurrencyChanged(object? sender, EventArgs e)
    {
        if (IsInitialized)
        {
            UpdateSummary();
        }
    }

    private void OnRateChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => UpdateSummary();

    private bool IsTrainer => TrainerChoice?.IsChecked == true;

    private bool PaysService => IsTrainer && ServiceCheck.IsChecked == true;

    private void UpdateSummary()
    {
        if (StartsText is null || ServicePanel is null || TotalOther is null || CurrencyChoice is null)
        {
            return; // still loading the XAML
        }

        var language = Context.Language;
        var today = ReceptionDialogs.Today;
        if (selectedPlan is { } plan)
        {
            var preview = RenewPreview.For(null, today, plan.Days);
            StartsText.Text = DateText.ShortDate(preview.Start, language);
            EndsText.Text = DateText.ShortDate(preview.End, language);
        }
        else
        {
            StartsText.Text = "—";
            EndsText.Text = "—";
        }

        // The service a new private trainer pays with his first plan: the plan's length in months (v0.8, see PLAN.md).
        var months = selectedPlan is { } chosen ? PrivateTrainingRules.MonthsForPlanDays(chosen.Days) : 1;
        var serviceTotal = PrivateTrainingRules.CalculatePrice(months, serviceFee);
        ServicePanel.Visibility = IsTrainer ? Visibility.Visible : Visibility.Collapsed;
        ServiceAmount.Amount = serviceTotal;
        ServiceSyp.Amount = serviceTotal;
        ServiceDetail.Text = BidiText.FixNumbers(
            ReceptionText.ServiceDetail.Format(language, ReceptionFormat.Months(months, language), ExchangeRates.Current.Format(serviceFee, language)), language);

        // Each payment is converted on its own (as the server stores it); the total is their sum.
        var payments = new List<decimal> { selectedPlan?.Price ?? 0m };
        if (PaysService)
        {
            payments.Add(serviceTotal);
        }

        var due = PaymentDue.Now(payments, CurrencyChoice.Currency);
        TotalText.Currency = due.Currency;
        TotalText.Amount = due.Amount;
        TotalOther.Text = selectedPlan is null && !PaysService
            ? ""
            : PaymentDue.OtherLine(payments.Sum(), due, ExchangeRates.Current.RoundingStep, language);
    }

    // Save

    private async void OnSaveClick(object sender, RoutedEventArgs e) => await SaveAsync(askTerms: true).ConfigureAwait(true);

    /// <param name="askTerms">After saving, the membership terms step (H3; never required).</param>
    private async Task SaveAsync(bool askTerms)
    {
        var language = Context.Language;
        FirstField.Error = null;
        LastField.Error = null;
        BirthDateField.Error = null;
        NationalNoField.Error = null;
        SaveError.Visibility = Visibility.Collapsed;

        var first = Clean(FirstBox.Text);
        var last = Clean(LastBox.Text);
        var valid = true;
        if (first.Length == 0)
        {
            FirstField.Error = ReceptionText.Required.For(language);
            valid = false;
        }

        if (last.Length == 0)
        {
            LastField.Error = ReceptionText.Required.For(language);
            valid = false;
        }

        DateOnly? birthDate = null;
        if (Clean(BirthDateBox.Text).Length > 0)
        {
            birthDate = TolerantIdCardParser.ReadDate(BirthDateBox.Text);
            if (birthDate is null)
            {
                BirthDateField.Error = BidiText.FixNumbers(ReceptionText.DateInvalid.For(language), language);
                valid = false;
            }
        }

        // H2: the manager's own fields (optional; a value that does not fit its field is shown under it).
        IReadOnlyList<CustomFieldValueDto>? fields = FieldsForm.HasFields ? FieldsForm.Read() : Array.Empty<CustomFieldValueDto>();
        if (fields is null)
        {
            valid = false;
        }

        if (!valid)
        {
            SaveError.Text = ReceptionText.FixFields.For(language);
            SaveError.Visibility = Visibility.Visible;
            return;
        }

        if (photo is null && !Context.IsSample
            && !await Context.Ui.ConfirmAsync(ReceptionText.NoPhotoTitle, ReceptionText.NoPhotoText, ReceptionText.SaveWithoutPhoto).ConfigureAwait(true))
        {
            return;
        }

        var trainer = IsTrainer;
        var request = new CreateMemberRequest(
            first,
            last,
            Optional(FatherBox.Text),
            Optional(MotherBox.Text),
            birthDate,
            Optional(BirthPlaceBox.Text),
            Optional(NationalNoBox.Text),
            phone.Phone,
            null,
            trainer ? MemberType.PrivateTrainer : MemberType.Regular,
            selectedPlan?.Id,
            Payment: Payment(),
            Fields: fields is { Count: > 0 } ? fields : null);

        MemberDto member;
        try
        {
            member = await Context.Ui.RunBusyAsync(() => Context.Api.CreateMemberAsync(request), ReceptionText.Saving).ConfigureAwait(true);
        }
        catch (GymApiException ex) when (ex.Code == "duplicate_national_no")
        {
            NationalNoField.Error = ReceptionErrors.Describe(ex, language);
            return;
        }
        catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            SaveError.Text = ReceptionErrors.Describe(ex, language);
            SaveError.Visibility = Visibility.Visible;
            return;
        }

        // The member exists now: a failed photo or service payment is reported, not undone.
        if (photo is not null)
        {
            try
            {
                await Context.Api.UploadMemberPhotoAsync(member.Id, photo, "image/jpeg").ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
            {
                Context.Ui.Toast(ReceptionText.PhotoUploadFailed.Format(language, ReceptionErrors.Describe(ex, language)), ToastKind.Warning);
            }
        }

        if (trainer && ServiceCheck.IsChecked == true && selectedPlan is { } plan)
        {
            try
            {
                await Context.Api.AddPrivateServiceAsync(member.Id, PrivateTrainingRules.MonthsForPlanDays(plan.Days), Payment()).ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
            {
                Context.Ui.Toast(ReceptionText.ServicePaymentFailed.Format(language, ReceptionErrors.Describe(ex, language)), ToastKind.Warning);
            }
        }

        if (pendingFinger is { } read)
        {
            await FingerprintDialogs.SaveAsync(Context, member.Id, read.Finger, read.Enrollment).ConfigureAwait(true);
        }

        saved = member;
        StopCamera();
        ShowSaved();
        Context.Ui.Toast(BidiText.FixNumbers(ReceptionText.MemberSaved.Format(language, SyncText.MemberNumberText(member.MemberNoText, language)), language));

        // H3: the membership terms with the member (an "accepted" tick and an optional signature; Skip is always there).
        if (askTerms)
        {
            await TermsDialogs.AcceptAsync(Context, member, AcceptanceContext.Registration).ConfigureAwait(true);
        }
    }

    /// <summary>The payment: the currency and the rate shown, and the payment method (H2).</summary>
    private PaymentRequest Payment() => ExchangeRates.Current.Payment(CurrencyChoice.Currency) with { PaymentMethodId = MethodPicker.MethodId };

    private void ShowSaved()
    {
        if (saved is not { } member)
        {
            return;
        }

        var language = Context.Language;
        QrView.Show(member.QrCode, SyncText.MemberNumberText(member.MemberNoText, language), member.FullName);
        QrWaiting.Visibility = Visibility.Collapsed;
        QrView.Visibility = Visibility.Visible;
        SavePanel.Visibility = Visibility.Collapsed;
        SavedPanel.Visibility = Visibility.Visible;
        SavedText.Text = BidiText.FixNumbers(ReceptionText.MemberSaved.Format(language, SyncText.MemberNumberText(member.MemberNoText, language)), language);
        IdColumn.IsEnabled = false;
        TypeChoices.IsEnabled = false;
        PlanChoices.IsEnabled = false;
        ServicePanel.IsEnabled = false;
        CurrencyChoice.IsEnabled = false;
        MethodPicker.IsEnabled = false;
        PhotoButton.IsEnabled = false;
        ShowFingerprint();
    }

    private void OnAnotherClick(object sender, RoutedEventArgs e)
    {
        saved = null;
        photo = null;
        lastScan = null;
        pendingFinger = null;
        foreach (var box in new[] { ScanBox, FirstBox, FatherBox, LastBox, MotherBox, BirthDateBox, BirthPlaceBox, NationalNoBox, phone.Box })
        {
            box.Clear();
        }

        FirstField.Error = null;
        LastField.Error = null;
        NationalNoField.Error = null;
        RegularChoice.IsChecked = true;
        ServiceCheck.IsChecked = true;
        QrWaiting.Visibility = Visibility.Visible;
        QrView.Visibility = Visibility.Collapsed;
        SavePanel.Visibility = Visibility.Visible;
        SavedPanel.Visibility = Visibility.Collapsed;
        IdColumn.IsEnabled = true;
        TypeChoices.IsEnabled = true;
        PlanChoices.IsEnabled = true;
        ServicePanel.IsEnabled = true;
        CurrencyChoice.IsEnabled = true;
        CurrencyChoice.Currency = Currency.Usd;
        MethodPicker.IsEnabled = true;
        MethodPicker.Reset();
        FieldsForm.Clear();
        PhotoButton.IsEnabled = true;
        selectedPlan = plans.FirstOrDefault(p => p.Days == ReceptionDialogs.DefaultPlanDays) ?? plans.FirstOrDefault();
        BuildPlanChoices();
        UpdateSummary();
        ShowPhoto();
        ShowScanStatus();
        ShowFingerprint();
        if (!Context.IsSample)
        {
            StartCamera();
        }

        ScanBox.Focus();
    }

    private static string Clean(string? text) => string.Join(' ', (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private static string? Optional(string? text) => Clean(text) is { Length: > 0 } value ? value : null;
}
