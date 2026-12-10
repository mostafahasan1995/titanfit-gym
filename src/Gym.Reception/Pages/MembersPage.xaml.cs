using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Gym.Camera;
using Gym.Client;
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
/// Members: search (name, phone, national number, member number, QR code typed or scanned), details with payments and
/// check-ins, renew, show or reissue the QR, change the phone and the photo. Follows live changes from the other desk.
/// </summary>
public partial class MembersPage : PageView
{
    private const int PageSize = 60;
    private const double DetailsMinHeight = 560;

    private readonly KeyboardWedge wedge = new();
    private readonly DispatcherTimer liveRefresh;
    private readonly List<MemberRow> rows = [];
    private readonly PageGate gate;
    private SubscriptionStatus? filter;
    private Guid? selectedId;
    private MemberDto? member;
    private ImageSource? memberPhoto;
    private IReadOnlyList<SubscriptionDto> payments = [];
    private IReadOnlyList<CheckInResultDto> visits = [];
    private IReadOnlyList<CustomFieldDto> customFields = [];
    private AcceptanceStatusDto? termsStatus;
    private bool deletedMode;
    private int total;
    private int searchVersion;
    private int detailVersion;
    private bool scanning;
    private bool sampleSelected;
    private Window? window;

    public MembersPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
        liveRefresh = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        liveRefresh.Tick += async (_, _) =>
        {
            liveRefresh.Stop();
            await RefreshAsync().ConfigureAwait(true);
        };
        Context.Live.MemberChanged += _ => Dispatcher.InvokeAsync(OnLiveChange);
        Context.Live.CheckInRecorded += checkIn => Dispatcher.InvokeAsync(() =>
        {
            if (checkIn.MemberId == selectedId)
            {
                OnLiveChange();
            }
        });
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;

        // H1: the manager's permissions (members.view for the page; renew, edit, QR for the actions) and the fingerprint.
        gate = new PageGate(this, PermissionNames.MembersView, ReceptionText.Members);
        gate.Access.Changed += async (_, _) =>
        {
            ApplyPermissions();
            if (IsVisible)
            {
                await OnShownAsync(CancellationToken.None).ConfigureAwait(true);
            }
        };
        FingerprintDevice.Reader.StateChanged += (_, _) => Dispatcher.InvokeAsync(ShowFingerprint);
        HeaderCard.SizeChanged += (_, _) => FitDetails();
        FactsCard.SizeChanged += (_, _) => FitDetails();
        ShowDetails();
    }

    /// <summary>The tables below keep at least 200 px: on a short window the details scroll instead of squeezing them.</summary>
    private void FitDetails() =>
        DetailsPanel.MinHeight = Math.Max(DetailsMinHeight, HeaderCard.ActualHeight + FactsCard.ActualHeight + 32 + 200);

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        if (!await gate.CheckAsync(cancellationToken).ConfigureAwait(true))
        {
            ScanToggle.IsChecked = false;
            return;
        }

        ApplyPermissions();
        try
        {
            // H2: the manager's own member fields (this PC's copy, also offline).
            customFields = MemberFields.Active(await Context.Api.GetCustomFieldsAsync(CustomFieldEntity.Member, ct: cancellationToken).ConfigureAwait(true));
        }
        catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            // Shown without them; they come with the next visit.
        }

        await SearchAsync(cancellationToken).ConfigureAwait(true);
        if (selectedId is { } id)
        {
            await LoadDetailsAsync(id).ConfigureAwait(true);
        }
    }

    public override void OnLanguageChanged()
    {
        foreach (var row in rows)
        {
            row.ApplyLanguage(Context.Language);
        }

        ShowCount();
        ShowDetails();
        ScanCamera.ApplyLanguage();
        gate.ApplyLanguage();
        ApplyPermissions();
    }

    /// <summary>Smoke screenshots (H2): the Deleted filter with a deleted member's details (when, who, the note, Restore).</summary>
    internal async Task ShowDeletedSampleAsync()
    {
        FilterDeleted.IsChecked = true;
        deletedMode = true;
        filter = null;
        Search.Text = "";
        await SearchAsync(CancellationToken.None).ConfigureAwait(true);
        if (rows.FirstOrDefault() is { } row)
        {
            await LoadDetailsAsync(row.Summary.Id).ConfigureAwait(true);
        }
    }

    /// <summary>Smoke screenshots (H2): the delete dialog with its optional note.</summary>
    internal async Task ShowDeleteSampleAsync()
    {
        await SelectSampleAsync(SubscriptionStatus.Expired).ConfigureAwait(true);
        if (member is not null)
        {
            _ = DeleteAsync(member, "سجل مكرر");
        }
    }

    /// <summary>Smoke screenshots (H2): a member with custom field values, the edit dialog open.</summary>
    internal async Task ShowFieldsSampleAsync()
    {
        UseAllFilter();
        var page = await Context.Api.SearchMembersAsync(pageSize: 60).ConfigureAwait(true);
        foreach (var pick in page.Items)
        {
            var loaded = await Context.Api.GetMemberAsync(pick.Id).ConfigureAwait(true);
            if (loaded.Fields?.Any(f => f.Value is { Length: > 0 }) == true)
            {
                Search.Text = pick.FullName;
                await SearchAsync(CancellationToken.None).ConfigureAwait(true);
                await LoadDetailsAsync(pick.Id).ConfigureAwait(true);
                break;
            }
        }

        if (member is not null)
        {
            _ = EditFieldsAsync(member);
        }
    }

    /// <summary>Smoke screenshots (H3): a member who accepted an older version; the terms step of a renewal.</summary>
    internal async Task ShowRenewTermsSampleAsync()
    {
        UseAllFilter();
        var page = await Context.Api.SearchMembersAsync(pageSize: 60).ConfigureAwait(true);
        foreach (var pick in page.Items)
        {
            var status = TermsStatus.Terms(await Context.Api.GetAcceptanceStatusAsync(memberId: pick.Id).ConfigureAwait(true));
            if (status is { Latest: not null, AcceptedCurrent: false })
            {
                Search.Text = pick.FullName;
                await SearchAsync(CancellationToken.None).ConfigureAwait(true);
                await LoadDetailsAsync(pick.Id).ConfigureAwait(true);
                break;
            }
        }

        if (member is not null)
        {
            _ = TermsDialogs.AcceptAsync(Context, member, AcceptanceContext.Renewal, termsStatus, sample: true);
        }
    }

    /// <summary>The smoke screenshots go back to the list of all members (after the Deleted filter).</summary>
    private void UseAllFilter()
    {
        deletedMode = false;
        filter = null;
        FilterAll.IsChecked = true;
    }

    /// <summary>Smoke screenshots: a member with enrolled fingerprints (the fingerprint line in the details).</summary>
    internal async Task ShowFingerprintSampleAsync()
    {
        UseAllFilter();
        var page = await Context.Api.SearchMembersAsync(pageSize: 60).ConfigureAwait(true);
        foreach (var pick in page.Items)
        {
            if ((await Context.Api.GetMemberAsync(pick.Id).ConfigureAwait(true)).FingerprintCount > 0)
            {
                Search.Text = pick.FullName;
                await SearchAsync(CancellationToken.None).ConfigureAwait(true);
                await LoadDetailsAsync(pick.Id).ConfigureAwait(true);
                return;
            }
        }
    }

    /// <summary>Smoke screenshots: an expired member with the renew dialog open (paid in <paramref name="currency"/>).</summary>
    internal async Task ShowRenewSampleAsync(Currency currency = Currency.Usd)
    {
        await SelectSampleAsync(SubscriptionStatus.Expired).ConfigureAwait(true);
        if (member is not null)
        {
            _ = ReceptionDialogs.RenewAsync(Context, member, memberPhoto, currency);
        }
    }

    /// <summary>Smoke screenshots: a member who paid in Syrian pounds (the payments list shows the pounds).</summary>
    internal async Task ShowSypPaymentSampleAsync()
    {
        UseAllFilter();
        foreach (var status in new[] { SubscriptionStatus.Active, SubscriptionStatus.ExpiringSoon, SubscriptionStatus.Expired })
        {
            var page = await Context.Api.SearchMembersAsync(status: status, pageSize: 50).ConfigureAwait(true);
            foreach (var pick in page.Items)
            {
                var paidInSyp = (await Context.Api.GetMemberSubscriptionsAsync(pick.Id).ConfigureAwait(true)).Any(s => s.Currency == Currency.Syp);
                if (paidInSyp)
                {
                    Search.Text = pick.FullName;
                    await SearchAsync(CancellationToken.None).ConfigureAwait(true);
                    await LoadDetailsAsync(pick.Id).ConfigureAwait(true);
                    return;
                }
            }
        }
    }

    /// <summary>Smoke screenshots: the member QR dialog.</summary>
    internal async Task ShowQrSampleAsync()
    {
        await SelectSampleAsync(SubscriptionStatus.Active).ConfigureAwait(true);
        if (member is not null)
        {
            _ = ReceptionDialogs.ShowQrAsync(Context, member);
        }
    }

    private async Task SelectSampleAsync(SubscriptionStatus status)
    {
        UseAllFilter();
        var page = await Context.Api.SearchMembersAsync(status: status, pageSize: 50).ConfigureAwait(true);
        if ((page.Items.FirstOrDefault(m => m.PhotoUrl is not null) ?? page.Items.FirstOrDefault()) is { } pick)
        {
            Search.Text = pick.FullName;
            await SearchAsync(CancellationToken.None).ConfigureAwait(true);
            await LoadDetailsAsync(pick.Id).ConfigureAwait(true);
        }
    }

    // Search

    private async void OnSearchChanged(object? sender, EventArgs e) => await SearchAsync(CancellationToken.None).ConfigureAwait(true);

    private async void OnFilterChecked(object sender, RoutedEventArgs e)
    {
        filter = sender switch
        {
            _ when ReferenceEquals(sender, FilterActive) => SubscriptionStatus.Active,
            _ when ReferenceEquals(sender, FilterExpiring) => SubscriptionStatus.ExpiringSoon,
            _ when ReferenceEquals(sender, FilterExpired) => SubscriptionStatus.Expired,
            _ => null,
        };
        deletedMode = ReferenceEquals(sender, FilterDeleted);
        if (IsLoaded)
        {
            await SearchAsync(CancellationToken.None).ConfigureAwait(true);
        }
    }

    private async Task SearchAsync(CancellationToken ct)
    {
        var mine = ++searchVersion;
        PagedResult<MemberSummary> page;
        try
        {
            // H2: the Deleted filter lists the deleted members (hidden from the normal search).
            page = deletedMode
                ? await Context.Api.SearchDeletedMembersAsync(Search.Text, 1, PageSize, ct).ConfigureAwait(true)
                : await Context.Api.SearchMembersAsync(Search.Text, filter, null, 1, PageSize, ct).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException)
        {
            ReceptionErrors.Show(Context, ex);
            return;
        }

        if (mine != searchVersion)
        {
            return;
        }

        rows.Clear();
        rows.AddRange(page.Items.Select(m => new MemberRow(m, Context.Language)));
        total = page.Total;
        MembersList.ItemsSource = null;
        MembersList.ItemsSource = rows;
        NoResults.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        NoResults.Title = (deletedMode && string.IsNullOrWhiteSpace(Search.Text) ? ReceptionStationText.NoDeleted : CommonText.NoResults).For(Context.Language);
        ShowCount();
        foreach (var row in rows)
        {
            _ = row.LoadPhotoAsync(Context.Api);
        }

        // Keep the member on screen; otherwise show the first one (in the sample data: one with a photo).
        var keep = rows.FirstOrDefault(r => r.Summary.Id == selectedId);
        if (keep is null && Context.IsSample && !sampleSelected)
        {
            sampleSelected = true;
            keep = rows.FirstOrDefault(r => r.Summary.PhotoUrl is not null && r.Summary.Membership?.Status == SubscriptionStatus.Active);
        }

        keep ??= rows.FirstOrDefault();
        MembersList.SelectedItem = keep;
        if (keep is not null)
        {
            MembersList.ScrollIntoView(keep);
        }
    }

    private void ShowCount()
    {
        var language = Context.Language;
        CountText.Text = BidiText.FixNumbers(
            total > rows.Count ? ReceptionText.MembersShown.Format(language, rows.Count, total)
                : total == 1 ? ReceptionText.MembersFoundOne.For(language) : ReceptionText.MembersFound.Format(language, total),
            language);
    }

    private async void OnMemberSelected(object sender, SelectionChangedEventArgs e)
    {
        if (MembersList.SelectedItem is MemberRow row && row.Summary.Id != member?.Id)
        {
            await LoadDetailsAsync(row.Summary.Id).ConfigureAwait(true);
        }
        else if (MembersList.SelectedItem is null && rows.Count == 0)
        {
            selectedId = null;
            member = null;
            ShowDetails();
        }
    }

    // Details

    private async Task LoadDetailsAsync(Guid id)
    {
        var mine = ++detailVersion;
        selectedId = id;
        try
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var memberTask = Context.Api.GetMemberAsync(id);
            var paymentsTask = Context.Api.GetMemberSubscriptionsAsync(id);
            var visitsTask = Context.Api.GetCheckInsAsync(today.AddDays(-90), today, id);
            var loaded = await memberTask.ConfigureAwait(true);
            var loadedPayments = await paymentsTask.ConfigureAwait(true);
            var loadedVisits = await visitsTask.ConfigureAwait(true);
            var photo = await PhotoCache.GetAsync(Context.Api, loaded.PhotoUrl).ConfigureAwait(true);
            var terms = await LoadTermsStatusAsync(id).ConfigureAwait(true);
            if (mine != detailVersion)
            {
                return;
            }

            member = loaded;
            termsStatus = terms;
            payments = loadedPayments;
            visits = loadedVisits.OrderByDescending(c => c.At).Take(30).ToList();
            memberPhoto = photo;
            ShowDetails();
        }
        catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            ReceptionErrors.Show(Context, ex);
        }
    }

    /// <summary>H3: the member's status with the membership terms (this PC's copy, also offline); null when not known.</summary>
    private async Task<AcceptanceStatusDto?> LoadTermsStatusAsync(Guid id)
    {
        try
        {
            return TermsStatus.Terms(await Context.Api.GetAcceptanceStatusAsync(memberId: id).ConfigureAwait(true));
        }
        catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            return null;
        }
    }

    private void ShowDetails()
    {
        if (member is not { } m)
        {
            DetailsPanel.Visibility = Visibility.Collapsed;
            NoMember.Visibility = Visibility.Visible;
            return;
        }

        var language = Context.Language;
        DetailsPanel.Visibility = Visibility.Visible;
        NoMember.Visibility = Visibility.Collapsed;
        DetailPhoto.Source = memberPhoto;
        BidiText.SetText(DetailName, m.FullName);
        DetailIdLine.Text = Parts.IdLine(m.MemberNoText, m.Phone, language);
        DetailPill.Status = m.Membership?.Status;
        DetailPill.Visibility = m.IsDeleted ? Visibility.Collapsed : Visibility.Visible;
        DeletedPill.Visibility = m.IsDeleted ? Visibility.Visible : Visibility.Collapsed;
        DeletedBanner.Visibility = m.IsDeleted ? Visibility.Visible : Visibility.Collapsed;
        DeletedText.Text = CheckInCard.DeletedText(m.Deleted, language);
        DetailStatus.Text = BidiText.FixNumbers(ReceptionDialogs.CurrentLine(m.Membership, language), language);
        TypePill.Visibility = m.Type == MemberType.PrivateTrainer ? Visibility.Visible : Visibility.Collapsed;
        TypePill.Text = ReceptionText.TypeTrainer.For(language);
        RenewButton.Content = (m.Membership is null ? ReceptionText.FirstPayment : ReceptionText.Renew).For(language);
        ShowFingerprint();

        FactsGrid.Children.Clear();
        AddFact(ReceptionText.FatherName, m.FatherName);
        AddFact(ReceptionText.MotherName, m.MotherName);
        AddFact(ReceptionText.BirthDate, m.BirthDate is { } birth ? DateText.ShortDate(birth, language) : null);
        AddFact(ReceptionText.BirthPlace, m.BirthPlace);
        AddFact(ReceptionText.NationalNo, m.NationalNo, leftToRight: true);
        AddFact(ReceptionText.MobileNumber, ReceptionPhone.Format(m.Phone), leftToRight: true);
        AddFact(ReceptionText.MemberSince, DateText.ShortDate(DateOnly.FromDateTime(m.CreatedAt.ToLocalTime()), language));
        if (m.Type == MemberType.PrivateTrainer)
        {
            AddFact(ReceptionText.PrivateTrainingFact, ReceptionDialogs.ServiceLine(m.PrivateService, language));
        }
        else
        {
            AddFact(ReceptionText.TrainerFact, m.PrivateTrainerName ?? ReceptionText.NoTrainer.For(language));
        }

        // H2: the manager's own member fields, after the fixed facts (the grid grows a row per four).
        foreach (var (label, value) in MemberFields.Facts(customFields, m.Fields, language))
        {
            AddFact(label, value);
        }

        FactsGrid.Rows = Math.Max(2, (FactsGrid.Children.Count + 3) / 4);

        // H3: the membership terms (a notice; the Terms button prints them or records an acceptance).
        TermsText.Text = TermsStatus.Line(termsStatus, language);
        TermsIcon.SetResourceReference(Icon.ForegroundProperty, TermsStatus.Tone(termsStatus) switch
        {
            PillTone.Good => "Brush.Good",
            PillTone.Warning => "Brush.Warning",
            _ => "Brush.TextSecondary",
        });

        PaymentsGrid.ItemsSource = payments
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new PaymentRow(
                (p.Kind == SubscriptionKind.Membership ? ReceptionText.KindMembership : ReceptionText.KindPrivate).For(language),
                BidiText.FixNumbers(PlanLengthText.Of(p, language), language),
                BidiText.FixNumbers(ReceptionText.PeriodFrom.Format(language, DateText.ShortDate(p.StartDate, language)), language),
                BidiText.FixNumbers(ReceptionText.PeriodTo.Format(language, DateText.ShortDate(p.EndDate, language)), language),
                p.PricePaid,
                PaymentDue.PaidLine(p.Currency, p.PaidAmount, language, p.PriceCurrency),
                PaymentDue.PaidDetail(p.Currency, p.PaidAmount, p.ExchangeRate, language),
                p.PriceCurrency,
                p.Id))
            .ToList();
        ReceiptButton.IsEnabled = payments.Count > 0;
        CheckInsGrid.ItemsSource = visits
            .Select(c => new VisitRow(
                BidiText.FixNumbers(DateText.ShortDate(DateOnly.FromDateTime(c.At.ToLocalTime()), language), language),
                BidiText.FixNumbers($"{DateText.Time(c.At)} · {c.Station}", language),
                CheckInCard.ShortLabel(c).For(language),
                CheckInCard.PillToneOf(c)))
            .ToList();
        ApplyPermissions();
    }

    private void AddFact(LocalText caption, string? value, bool leftToRight = false) => AddFact(caption.For(Context.Language), value, leftToRight);

    private void AddFact(string caption, string? value, bool leftToRight = false)
    {
        var fact = Parts.Fact(caption, "", out var valueText);
        fact.Margin = new Thickness(0, 0, 12, 10);
        if (string.IsNullOrWhiteSpace(value))
        {
            valueText.Text = "—";
        }
        else if (leftToRight)
        {
            valueText.Text = value;
            valueText.FlowDirection = FlowDirection.LeftToRight;
            valueText.HorizontalAlignment = HorizontalAlignment.Left;
        }
        else
        {
            valueText.HorizontalAlignment = HorizontalAlignment.Left;
            BidiText.SetText(valueText, BidiText.FixNumbers(value, Context.Language));
        }

        FactsGrid.Children.Add(fact);
    }

    // Actions

    // v0.8: the receipt of the selected payment (or the newest), as it prints: in Syrian pounds.
    private async void OnReceiptClick(object sender, RoutedEventArgs e) => await RunAsync(ShowReceiptAsync).ConfigureAwait(true);

    private async Task ShowReceiptAsync(MemberDto m)
    {
        if (PaymentReceipt.Pick(payments, (PaymentsGrid.SelectedItem as PaymentRow)?.Id) is not { } payment)
        {
            Context.Ui.Toast(ReceptionReceiptText.NoPayments, ToastKind.Info);
            return;
        }

        await ReceptionDialogs.ShowReceiptAsync(Context, m, payment).ConfigureAwait(true);
    }

    /// <summary>Smoke screenshots (v0.8): the receipt of an active member's newest payment, as it prints (pounds only).</summary>
    internal async Task ShowReceiptSampleAsync()
    {
        await SelectSampleAsync(SubscriptionStatus.Active).ConfigureAwait(true);
        if (member is { } m)
        {
            _ = ShowReceiptAsync(m);
        }
    }

    private async void OnRenewClick(object sender, RoutedEventArgs e) => await RunAsync(async m =>
    {
        if (await ReceptionDialogs.RenewAsync(Context, m, memberPhoto).ConfigureAwait(true) is not null)
        {
            await RefreshAsync().ConfigureAwait(true);
        }
    }).ConfigureAwait(true);

    private async void OnQrClick(object sender, RoutedEventArgs e) => await RunAsync(async m =>
    {
        if (await ReceptionDialogs.ShowQrAsync(Context, m).ConfigureAwait(true))
        {
            await RefreshAsync().ConfigureAwait(true);
        }
    }).ConfigureAwait(true);

    private async void OnPhoneClick(object sender, RoutedEventArgs e) => await RunAsync(async m =>
    {
        if (await ReceptionDialogs.EditPhoneAsync(Context, m).ConfigureAwait(true) is not null)
        {
            await RefreshAsync().ConfigureAwait(true);
        }
    }).ConfigureAwait(true);

    private async void OnPhotoClick(object sender, RoutedEventArgs e) => await RunAsync(async m =>
    {
        if (await ReceptionDialogs.ChangePhotoAsync(Context, m).ConfigureAwait(true))
        {
            await RefreshAsync().ConfigureAwait(true);
        }
    }).ConfigureAwait(true);

    private async void OnEnrollFingerClick(object sender, RoutedEventArgs e) => await RunAsync(async m =>
    {
        if (await FingerprintDialogs.EnrollAsync(Context, FingerprintDevice.Reader, m.Id).ConfigureAwait(true))
        {
            await RefreshAsync().ConfigureAwait(true);
        }
    }).ConfigureAwait(true);

    private async void OnFingerprintsClick(object sender, RoutedEventArgs e) => await RunAsync(async m =>
    {
        if (await FingerprintDialogs.ManageAsync(Context, m).ConfigureAwait(true))
        {
            await RefreshAsync().ConfigureAwait(true);
        }
    }).ConfigureAwait(true);

    /// <summary>The actions the manager allows reception (an admin may do everything); the others are off with the reason.</summary>
    private void ApplyPermissions()
    {
        var access = gate.Access;
        var renew = access.Allows(PermissionNames.MembersRenew);
        var edit = access.Allows(PermissionNames.MembersEdit);
        var qr = access.Allows(PermissionNames.MembersQr);
        var delete = access.Allows(PermissionNames.MembersDelete);
        PageGate.ApplyAction(RenewButton, renew);
        PageGate.ApplyAction(QrButton, qr);
        PageGate.ApplyAction(PhoneButton, edit);
        PageGate.ApplyAction(PhotoButton, edit);
        PageGate.ApplyAction(FieldsButton, edit);
        PageGate.ApplyAction(RestoreButton, delete);

        // H2: a deleted member only shows the banner with Restore; Delete is there for a login with members.delete.
        var deleted = member?.IsDeleted == true;
        ActionsPanel.Visibility = deleted ? Visibility.Collapsed : Visibility.Visible;
        TermsRow.Visibility = deleted ? Visibility.Collapsed : Visibility.Visible;
        FieldsButton.Visibility = customFields.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        DeleteButton.Visibility = delete ? Visibility.Visible : Visibility.Collapsed;
        PermissionNote.Visibility = renew && edit && qr || deleted ? Visibility.Collapsed : Visibility.Visible;
        ShowFingerprint();
    }

    // H2: delete (soft, with an optional note) and restore; the manager's own fields. H3: the membership terms.

    private async void OnDeleteClick(object sender, RoutedEventArgs e) => await RunAsync(m => DeleteAsync(m, null)).ConfigureAwait(true);

    private async Task DeleteAsync(MemberDto m, string? sampleNote)
    {
        var language = Context.Language;
        var note = new TextBox { Text = sampleNote ?? "", MaxLength = 500 };
        System.Windows.Automation.AutomationProperties.SetName(note, ReceptionStationText.DeleteNote.For(language));
        var content = new StackPanel();
        content.Children.Add(Parts.Person(m.FullName, Parts.IdLine(m.MemberNoText, m.Phone, language), memberPhoto, ReceptionDialogs.CurrentLine(m.Membership, language)));
        content.Children.Add(new FormField
        {
            Label = ReceptionStationText.DeleteNote.For(language),
            Hint = ReceptionStationText.DeleteNoteHint.For(language),
            Content = note,
            Margin = new Thickness(0, 18, 0, 0),
        });
        MemberDto? deleted = null;
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = ReceptionStationText.DeleteTitle,
            Message = ReceptionStationText.DeleteText,
            Content = content,
            PrimaryText = ReceptionStationText.DeleteConfirm,
            Tone = DialogTone.Danger,
            Width = 560,
            OnPrimary = async () =>
            {
                try
                {
                    deleted = await Context.Api.DeleteMemberAsync(m.Id, string.IsNullOrWhiteSpace(note.Text) ? null : note.Text.Trim()).ConfigureAwait(true);
                    return true;
                }
                catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
                {
                    ReceptionErrors.Show(Context, ex);
                    return false;
                }
            },
        }).ConfigureAwait(true);

        if (deleted is not null)
        {
            Context.Ui.Toast(ReceptionStationText.DeletedToast.Format(Context.Language, deleted.FullName));
            selectedId = null;
            member = null;
            await RefreshAsync().ConfigureAwait(true);
        }
    }

    private async void OnRestoreClick(object sender, RoutedEventArgs e) => await RunAsync(async m =>
    {
        var restored = await Context.Api.RestoreMemberAsync(m.Id).ConfigureAwait(true);
        Context.Ui.Toast(ReceptionStationText.Restored.Format(Context.Language, restored.FullName));

        // Back in the normal list, still selected.
        deletedMode = false;
        filter = null;
        FilterAll.IsChecked = true;
        Search.Text = restored.FullName;
        selectedId = restored.Id;
        await RefreshAsync().ConfigureAwait(true);
    }).ConfigureAwait(true);

    private async void OnFieldsClick(object sender, RoutedEventArgs e) => await RunAsync(EditFieldsAsync).ConfigureAwait(true);

    /// <summary>The manager's own member fields in a dialog (saved through the outbox, also offline).</summary>
    private async Task EditFieldsAsync(MemberDto m)
    {
        var form = new MemberFieldsForm();
        form.Load(customFields, m.Fields);
        MemberDto? updated = null;
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = ReceptionStationText.MoreDetails,
            Message = ReceptionStationText.MoreDetailsHint,
            Content = form,
            PrimaryText = CommonText.Save,
            Width = 620,
            OnPrimary = async () =>
            {
                if (form.Read() is not { } values)
                {
                    return false;
                }

                try
                {
                    updated = await Context.Api.UpdateMemberAsync(m.Id, ReceptionDialogs.ToUpdate(m) with { Fields = values }).ConfigureAwait(true);
                    return true;
                }
                catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
                {
                    ReceptionErrors.Show(Context, ex);
                    return false;
                }
            },
        }).ConfigureAwait(true);

        if (updated is not null)
        {
            Context.Ui.Toast(ReceptionStationText.DetailsSaved);
            await RefreshAsync().ConfigureAwait(true);
        }
    }

    private async void OnTermsClick(object sender, RoutedEventArgs e) => await RunAsync(async m =>
    {
        if (await TermsDialogs.AcceptAsync(Context, m, AcceptanceContext.Other, termsStatus).ConfigureAwait(true))
        {
            await RefreshAsync().ConfigureAwait(true);
        }
    }).ConfigureAwait(true);

    /// <summary>"Fingerprint: not enrolled / N fingers enrolled", Enroll (needs the reader and members.edit), Fingerprints (members.edit).</summary>
    private void ShowFingerprint()
    {
        var language = Context.Language;
        var count = member?.FingerprintCount ?? 0;
        var ready = FingerprintDevice.Reader.State == FingerprintReaderState.Ready;
        var edit = gate.Access.Allows(PermissionNames.MembersEdit);
        var line = ReceptionHrText.FingerprintLine.Format(language, ReceptionHrText.Enrolment(count, language));
        FingerprintText.Text = BidiText.FixNumbers(ready ? line : line + " · " + KioskText.ReaderNotConnected.For(language), language);
        EnrollFingerButton.IsEnabled = ready && edit;
        ToolTipService.SetShowOnDisabled(EnrollFingerButton, true);
        EnrollFingerButton.ToolTip = !edit ? ReceptionHrText.ActionNotAllowed.For(language)
            : !ready ? KioskText.ReaderNotConnected.For(language)
            : null;
        // v0.8 part 4: the enrolled fingers (and their removal) follow members.edit like the enrolment, not the admin role.
        FingerprintsButton.Visibility = edit && count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async Task RunAsync(Func<MemberDto, Task> action)
    {
        if (member is not { } m)
        {
            return;
        }

        try
        {
            await action(m).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            ReceptionErrors.Show(Context, ex);
        }
    }

    private async Task RefreshAsync()
    {
        await SearchAsync(CancellationToken.None).ConfigureAwait(true);
        if (selectedId is { } id)
        {
            await LoadDetailsAsync(id).ConfigureAwait(true);
        }
    }

    private void OnLiveChange()
    {
        if (IsVisible && gate.IsAllowed)
        {
            liveRefresh.Stop();
            liveRefresh.Start();
        }
    }

    // QR: the webcam, or a USB scanner typing the code (anywhere on the page)

    private void OnScanToggled(object sender, RoutedEventArgs e)
    {
        var on = ScanToggle.IsChecked == true;
        ScanToggle.SetResourceReference(BackgroundProperty, on ? "Brush.AccentSoft" : "Brush.Panel");
        ScanPanel.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        if (on)
        {
            StartScan();
        }
        else
        {
            StopScan();
        }
    }

    private void StartScan()
    {
        if (Context.IsSample)
        {
            ScanCamera.ShowSample();
            return;
        }

        if (!scanning)
        {
            CameraFeed.Shared.Acquire(this, Context.Station.CameraName, decodeQr: true);
            CameraFeed.Shared.QrCodeFound += OnQrCodeFound;
            ScanCamera.Attach(CameraFeed.Shared);
            scanning = true;
        }
    }

    private void StopScan()
    {
        if (scanning)
        {
            CameraFeed.Shared.QrCodeFound -= OnQrCodeFound;
            ScanCamera.Detach();
            CameraFeed.Shared.Release(this);
            scanning = false;
        }
    }

    private async void OnQrCodeFound(string code)
    {
        ScanToggle.IsChecked = false;
        Search.Text = MemberQrCode.Normalize(code);
        await SearchAsync(CancellationToken.None).ConfigureAwait(true);
    }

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

        ScanToggle.IsChecked = false;
        StopScan();
        wedge.Reset();
    }

    private async void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!IsVisible || e.IsRepeat || (Keyboard.FocusedElement is DependencyObject focused && focused is TextBoxBase && !IsAncestorOf(focused)))
        {
            return;
        }

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Enter)
        {
            if (wedge.Enter(e.Timestamp) is { } scanned)
            {
                e.Handled = true;
                Search.Text = MemberQrCode.Normalize(scanned);
                await SearchAsync(CancellationToken.None).ConfigureAwait(true);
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

    /// <summary>A search result.</summary>
    public sealed class MemberRow : ObservableObject
    {
        private ImageSource? photo;
        private string idLine;

        public MemberRow(MemberSummary summary, AppLanguage language)
        {
            Summary = summary;
            idLine = Parts.IdLine(summary.MemberNoText, summary.Phone, language);
        }

        public MemberSummary Summary { get; }

        public string Name => Summary.FullName;

        public FlowDirection NameDirection => BidiText.HasRtl(Name) ? UiLanguage.Instance.FlowDirection : FlowDirection.LeftToRight;

        public string IdLine
        {
            get => idLine;
            private set => SetProperty(ref idLine, value);
        }

        public SubscriptionStatus? Status => Summary.Membership?.Status;

        /// <summary>H2: a deleted member shows the red "Deleted" pill instead of his status.</summary>
        public Visibility StatusVisibility => Summary.IsDeleted ? Visibility.Collapsed : Visibility.Visible;

        public Visibility DeletedVisibility => Summary.IsDeleted ? Visibility.Visible : Visibility.Collapsed;

        public string DeletedLabel { get; private set; } = ReceptionStationText.StatusDeleted.Current;

        public ImageSource? Photo
        {
            get => photo;
            private set => SetProperty(ref photo, value);
        }

        public void ApplyLanguage(AppLanguage language)
        {
            IdLine = Parts.IdLine(Summary.MemberNoText, Summary.Phone, language);
            DeletedLabel = ReceptionStationText.StatusDeleted.For(language);
            OnPropertyChanged(nameof(NameDirection));
            OnPropertyChanged(nameof(DeletedLabel));
        }

        public async Task LoadPhotoAsync(IGymApi api) => Photo = await PhotoCache.GetAsync(api, Summary.PhotoUrl).ConfigureAwait(true);
    }

    /// <summary>
    /// A payment in the details, in the currency it was recorded in (<see cref="PaidCurrency"/>); for a dollar price paid
    /// in pounds also the pounds paid (the rate in the tooltip).
    /// </summary>
    public sealed record PaymentRow(
        string What, string Months, string From, string To, decimal Paid, string PaidInSyp, string? PaidDetail, Currency PaidCurrency = Currency.Usd, int Id = 0)
    {
        public Visibility PaidInSypVisibility => PaidInSyp.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>A check-in in the details.</summary>
    public sealed record VisitRow(string Day, string Detail, string Result, PillTone Tone);
}
