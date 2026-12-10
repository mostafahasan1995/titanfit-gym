using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

/// <summary>
/// Documents &amp; contracts > Staff contracts (H3, docs/PLAN.md "Documents and contracts (H3)"): the list with the
/// states and filters, the selected contract with its signatures and the employee's other contracts, and the actions
/// of its state (edit, sign, delete a draft; renew, end early; print / PDF).
/// </summary>
public partial class ContractsPage : PageView
{
    private IReadOnlyList<StaffContractDto> contracts = [];
    private IReadOnlyList<StaffDto> staff = [];
    private IReadOnlyList<PlaceholderInfo> placeholders = DocumentPlaceholders.All;
    private DocumentSettingsDto settings = new(GymSettings.DefaultGymName);
    private ContractStatus? statusFilter;
    private int? staffFilter;
    private int? selectedId;
    private bool filling;
    private int version;

    public ContractsPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
    }

    private StaffContractDto? Selected => contracts.FirstOrDefault(c => c.Id == selectedId);

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        if (DocumentsUi.PendingContracts is { } pending)
        {
            DocumentsUi.PendingContracts = null;
            statusFilter = null;
            staffFilter = pending.StaffId;
            selectedId = pending.ContractId;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(true);
    }

    public override void OnLanguageChanged() => Render();

    // Smoke screenshots

    /// <summary>Smoke screenshots: the list filtered on a state (null: all) with its first contract selected.</summary>
    internal async Task ShowForSmokeAsync(ContractStatus? status, int? staffId = null)
    {
        statusFilter = status;
        staffFilter = staffId;
        selectedId = null;
        await LoadAsync(CancellationToken.None).ConfigureAwait(true);
    }

    /// <summary>Smoke screenshots: the contracts of the employee of the renewed contract (his history: renewed, active).</summary>
    internal async Task ShowStaffHistoryForSmokeAsync()
    {
        await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        if (contracts.FirstOrDefault(c => c.Status == ContractStatus.Renewed) is { } renewed)
        {
            await ShowForSmokeAsync(null, renewed.StaffId).ConfigureAwait(true);
        }
    }

    /// <summary>Smoke screenshots: the draft with an extra clause and an own value (not the renewal draft).</summary>
    internal async Task ShowDraftForSmokeAsync()
    {
        await ShowForSmokeAsync(ContractStatus.Draft).ConfigureAwait(true);
        if (contracts.FirstOrDefault(c => c.Status == ContractStatus.Draft && c.PreviousContractId is null) is { } draft)
        {
            selectedId = draft.Id;
            Render();
        }
    }

    internal async Task NewForSmokeAsync()
    {
        await ShowForSmokeAsync(null).ConfigureAwait(true);
        _ = NewAsync();
    }

    internal async Task EditForSmokeAsync(int tab)
    {
        await ShowDraftForSmokeAsync().ConfigureAwait(true);
        _ = EditAsync(tab);
    }

    internal async Task SignForSmokeAsync(bool onPaper)
    {
        await ShowDraftForSmokeAsync().ConfigureAwait(true);
        _ = SignAsync(onPaper ? ContractSignMethod.Paper : ContractSignMethod.OnScreen, drawForSmoke: !onPaper);
    }

    /// <summary>Smoke screenshots: the draft signed on the screen (the text frozen), shown in the list.</summary>
    internal async Task SignedForSmokeAsync()
    {
        await ShowDraftForSmokeAsync().ConfigureAwait(true);
        if (Selected is { } draft)
        {
            await Context.Api.SignStaffContractAsync(
                draft.Id, new SignStaffContractRequest(ContractSignMethod.OnScreen, FinanceUi.Today, Gym.Client.Sample.SampleSignature.Png(), Gym.Client.Sample.SampleSignature.Png())).ConfigureAwait(true);
            statusFilter = null;
            selectedId = draft.Id;
            await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        }
    }

    internal async Task RenewForSmokeAsync()
    {
        await ShowForSmokeAsync(ContractStatus.Expired).ConfigureAwait(true);
        _ = RenewAsync();
    }

    internal async Task TerminateForSmokeAsync()
    {
        await ShowForSmokeAsync(ContractStatus.Active).ConfigureAwait(true);
        _ = TerminateAsync();
    }

    internal async Task DeleteForSmokeAsync()
    {
        await ShowDraftForSmokeAsync().ConfigureAwait(true);
        _ = DeleteAsync();
    }

    /// <summary>Smoke screenshots: the A4 preview of a contract (an active one with its screen signatures, or a draft).</summary>
    internal async Task PrintForSmokeAsync(ContractStatus status)
    {
        if (status == ContractStatus.Draft)
        {
            await ShowDraftForSmokeAsync().ConfigureAwait(true);
        }
        else
        {
            await ShowForSmokeAsync(status).ConfigureAwait(true);
        }

        _ = PrintAsync();
    }

    // Loading and drawing

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var mine = ++version;
        var list = await Context.Api.GetStaffContractsAsync(null, null, cancellationToken).ConfigureAwait(true);
        if (staff.Count == 0)
        {
            staff = await Context.Api.GetStaffAsync(includeInactive: true, ct: cancellationToken).ConfigureAwait(true);
            placeholders = await Context.Api.GetDocumentPlaceholdersAsync(cancellationToken).ConfigureAwait(true);
        }

        settings = await Context.Api.GetDocumentSettingsAsync(cancellationToken).ConfigureAwait(true);
        if (mine != version)
        {
            return;
        }

        contracts = list;
        Render();
        await ShowSignaturesAsync().ConfigureAwait(true);
    }

    private async Task ReloadAsync()
    {
        try
        {
            await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Any failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.Toast(DocumentErrors.Describe(ex, Context.Language), ToastKind.Error);
        }
    }

    private void Render()
    {
        var language = Context.Language;
        filling = true;
        var counts = ContractView.Counts(contracts.Where(c => staffFilter is null || c.StaffId == staffFilter));
        StatusList.ItemsSource = new[] { new StatusRow(null, ContractsText.AllStates.For(language), NumberText.Format(counts.Values.Sum()), statusFilter is null) }
            .Concat(ContractView.States.Select(s => new StatusRow(s, ContractView.Name(s).For(language), NumberText.Format(counts[s]), statusFilter == s)))
            .ToList();

        var people = new List<Choice> { new(null, ContractsText.AllStaff.For(language)) };
        people.AddRange(staff
            .Where(s => contracts.Any(c => c.StaffId == s.Id) || (s.IsActive && !s.IsDeleted))
            .OrderBy(s => s.FullName, StringComparer.CurrentCulture)
            .Select(s => new Choice(s.Id, s.FullName)));
        StaffFilter.ItemsSource = people;
        StaffFilter.SelectedItem = people.FirstOrDefault(p => Equals(p.Value, staffFilter)) ?? people[0];
        filling = false;

        var today = FinanceUi.Today;
        var rows = ContractView.Filter(contracts, statusFilter, staffFilter).Select(c => Row(c, today, language)).ToList();
        ContractGrid.ItemsSource = rows;
        if (selectedId is null || rows.All(r => r.Contract.Id != selectedId))
        {
            selectedId = rows.FirstOrDefault()?.Contract.Id;
        }

        ContractGrid.SelectedItem = rows.FirstOrDefault(r => r.Contract.Id == selectedId);
        if (ContractGrid.SelectedItem is { } item)
        {
            ContractGrid.ScrollIntoView(item);
        }

        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Title = ContractsText.EmptyTitle.For(language);
        EmptyText.Text = (contracts.Count == 0 ? ContractsText.EmptyText : ContractsText.EmptyFiltered).For(language);
        NewButton.IsEnabled = DocumentsUi.CanManageContracts(Context);
        RenderDetail();
    }

    private static ContractRow Row(StaffContractDto c, DateOnly today, AppLanguage language) => new(
        c,
        c.Number,
        (c.Language == DocumentLanguage.Ar ? ContractsText.InArabic : ContractsText.InEnglish).For(language),
        c.StaffName,
        ContractView.Position(c, language),
        ContractView.Period(c, language),
        AdminText.Months(c.Months, language),
        ContractView.Tone(c.Status),
        ContractView.Name(c.Status).For(language),
        ContractView.Days(c, today, language));

    private void RenderDetail()
    {
        var language = Context.Language;
        DetailPanel.Children.Clear();
        if (Selected is not { } c)
        {
            DetailView.Visibility = Visibility.Collapsed;
            NoSelection.Visibility = Visibility.Visible;
            NoSelection.Title = ContractsText.PickTitle.For(language);
            NoSelection.Text = ContractsText.PickText.For(language);
            return;
        }

        DetailView.Visibility = Visibility.Visible;
        NoSelection.Visibility = Visibility.Collapsed;
        var today = FinanceUi.Today;

        // Number and state, the employee.
        var head = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
        var number = new TextBlock { Text = c.Number, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        number.SetResourceReference(StyleProperty, "Text.H2");
        head.Children.Add(number);
        head.Children.Add(new StatusPill { Tone = ContractView.Tone(c.Status), Text = ContractView.Name(c.Status).For(language), VerticalAlignment = VerticalAlignment.Center });
        DetailPanel.Children.Add(head);
        DetailPanel.Children.Add(DocumentsUi.Strong(c.StaffName, 17));
        DetailPanel.Children.Add(DocumentsUi.Caption(ContractView.Position(c, language)));
        var days = DocumentsUi.Caption(ContractView.Days(c, today, language), c.Status switch
        {
            ContractStatus.Expiring => "Brush.Warning",
            ContractStatus.Expired => "Brush.Bad",
            ContractStatus.Active => "Brush.Good",
            _ => null,
        });
        days.Margin = new Thickness(0, 6, 0, 0);
        days.FontSize = 14;
        DetailPanel.Children.Add(days);

        if (c.Status == ContractStatus.Expiring && c.RenewalId is null)
        {
            DetailPanel.Children.Add(Notice(ContractsText.ExpiringNotice.For(language), "Warning"));
        }
        else if (c.Status == ContractStatus.Expired && c.RenewalId is null)
        {
            DetailPanel.Children.Add(Notice(ContractsText.ExpiredNotice.For(language), "Bad"));
        }
        else if (c.Status == ContractStatus.Draft)
        {
            DetailPanel.Children.Add(Notice(ContractsText.DraftNotice.For(language), "Accent"));
        }

        // The facts.
        var facts = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        facts.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        facts.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        void Fact(LocalText label, string value)
        {
            facts.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var row = facts.RowDefinitions.Count - 1;
            var name = new TextBlock { Text = label.For(language), Margin = new Thickness(0, 4, 14, 4), VerticalAlignment = VerticalAlignment.Top };
            name.SetResourceReference(StyleProperty, "Text.Caption");
            var text = new TextBlock { Text = value, Margin = new Thickness(0, 4, 0, 4), TextWrapping = TextWrapping.Wrap };
            text.SetResourceReference(StyleProperty, "Text.Body");
            text.FontSize = 14;
            Grid.SetRow(name, row);
            Grid.SetRow(text, row);
            Grid.SetColumn(text, 1);
            facts.Children.Add(name);
            facts.Children.Add(text);
        }

        Fact(ContractsText.FactStart, DateText.ShortDate(c.StartDate, language));
        Fact(ContractsText.FactEnd, DateText.ShortDate(c.EndDate, language) + " · " + AdminText.Months(c.Months, language));
        Fact(ContractsText.FactProbation, c.ProbationEnd is { } probationEnd
            ? ContractsText.ProbationUntil.Format(language, DateText.ShortDate(probationEnd, language)) + " · " + AdminText.Months(c.ProbationMonths, language)
            : ContractsText.NoProbation.For(language));
        Fact(ContractsText.FactLanguage, (c.Language == DocumentLanguage.Ar ? ContractsText.InArabic : ContractsText.InEnglish).For(language));
        Fact(ContractsText.FactTemplate, AcceptanceList.Version(c.TemplateVersion, language));
        Fact(ContractsText.FactSigned, ContractView.Signed(c, language) is { } signed
            ? signed + (c.SignedBy is { Length: > 0 } by ? " · " + by : "")
            : ContractsText.NotSigned.For(language));
        if (c.TerminatedOn is { } ended)
        {
            Fact(ContractsText.FactEnded, DateText.ShortDate(ended, language) + (string.IsNullOrWhiteSpace(c.TerminationNote) ? "" : " · " + c.TerminationNote));
        }

        if (!string.IsNullOrWhiteSpace(c.Note))
        {
            Fact(ContractsText.FactNote, c.Note);
        }

        Fact(ContractsText.FactCreated, c.CreatedBy + " · " + DateText.DateAndTime(c.CreatedAt, language));
        DetailPanel.Children.Add(facts);

        // The renewal chain.
        if (c.PreviousContractId is { } previousId && contracts.FirstOrDefault(p => p.Id == previousId) is { } previous)
        {
            DetailPanel.Children.Add(Link(ContractsText.RenewalOf.Format(language, ContractView.NumberText(previous.Number, language)), previous.Id));
        }

        if (c.RenewalId is { } renewalId && contracts.FirstOrDefault(r => r.Id == renewalId) is { } renewal)
        {
            DetailPanel.Children.Add(Link(ContractsText.RenewedBy.Format(language, ContractView.NumberText(renewal.Number, language), ContractView.Name(renewal.Status).For(language)), renewal.Id));
        }

        // The signatures drawn on the screen (filled in by ShowSignaturesAsync).
        if (c.HasEmployeeSignature || c.HasManagerSignature)
        {
            var heading = DocumentsUi.Strong(ContractsText.Signatures.For(language));
            heading.Margin = new Thickness(0, 14, 0, 6);
            DetailPanel.Children.Add(heading);
            var images = new WrapPanel { Tag = "signatures" };
            DetailPanel.Children.Add(images);
        }

        // The employee's contracts.
        var his = contracts.Where(o => o.StaffId == c.StaffId).OrderByDescending(o => o.StartDate).ToList();
        var historyTitle = DocumentsUi.Strong(ContractsText.HisContracts.Format(language, c.StaffName));
        historyTitle.Margin = new Thickness(0, 16, 0, 6);
        DetailPanel.Children.Add(historyTitle);
        foreach (var other in his)
        {
            var line = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var pill = new StatusPill { Tone = ContractView.Tone(other.Status), Text = ContractView.Name(other.Status).For(language), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(pill, Dock.Right);
            line.Children.Add(pill);
            var open = new Button
            {
                Content = ContractView.NumberText(other.Number, language) + " · " + ContractView.Period(other, language),
                HorizontalAlignment = HorizontalAlignment.Left,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                FontWeight = other.Id == c.Id ? FontWeights.Bold : FontWeights.Normal,
                Tag = other.Id,
                MinHeight = 40,
                Height = 40,
                Margin = new Thickness(0, 0, 8, 0),
            };
            open.SetResourceReference(StyleProperty, "Button.Ghost");
            open.Click += OnHistoryClick;
            line.Children.Add(open);
            DetailPanel.Children.Add(line);
        }

        var allStaff = new Button { Content = ContractsText.OnlyHis.Format(language, c.StaffName), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 0), Tag = c.StaffId };
        allStaff.SetResourceReference(StyleProperty, "Button.Ghost");
        allStaff.Click += OnOnlyHisClick;
        if (staffFilter != c.StaffId)
        {
            DetailPanel.Children.Add(allStaff);
        }

        // The actions of its state.
        var actions = ContractView.Actions(c);
        var manage = DocumentsUi.CanManageContracts(Context);
        SignButton.Visibility = Show(actions.Sign && manage);
        EditButton.Visibility = Show(actions.Edit && manage);
        DeleteButton.Visibility = Show(actions.Delete && manage);
        RenewButton.Visibility = Show(actions.Renew && manage);
        OpenRenewalButton.Visibility = Show(actions.OpenRenewal);
        TerminateButton.Visibility = Show(actions.Terminate && manage);

        static Visibility Show(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>The signature images of the selected contract on white (they are dark ink on a transparent background).</summary>
    private async Task ShowSignaturesAsync()
    {
        if (Selected is not { } c || DetailPanel.Children.OfType<WrapPanel>().FirstOrDefault(p => Equals(p.Tag, "signatures")) is not { } images)
        {
            return;
        }

        var language = Context.Language;
        foreach (var (has, signer, label) in new[]
                 {
                     (c.HasEmployeeSignature, ContractSigner.Employee, ContractsText.EmployeeSignature),
                     (c.HasManagerSignature, ContractSigner.Manager, ContractsText.ManagerSignature),
                 })
        {
            if (!has)
            {
                continue;
            }

            byte[]? png;
            try
            {
                png = await Context.Api.GetContractSignatureAsync(c.Id, signer).ConfigureAwait(true);
            }
            catch (GymApiException)
            {
                png = null;
            }

            if (Selected?.Id != c.Id)
            {
                return; // another contract was picked meanwhile
            }

            var panel = new StackPanel { Margin = new Thickness(0, 0, 12, 8) };
            panel.Children.Add(DocumentsUi.Caption(label.For(language)));
            var paper = new Border
            {
                Width = 160,
                Height = 64,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 4, 0, 0),
                Padding = new Thickness(6),
                Child = Images.FromBytes(png) is { } image ? new Image { Source = image, Stretch = Stretch.Uniform } : null,
            };
            paper.SetResourceReference(Border.BackgroundProperty, "Brush.Paper");
            paper.SetResourceReference(Border.BorderBrushProperty, "Brush.Border");
            panel.Children.Add(paper);
            images.Children.Add(panel);
        }
    }

    private Border Notice(string text, string tone)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        block.SetResourceReference(TextBlock.ForegroundProperty, tone == "Accent" ? "Brush.Accent" : "Brush." + tone);
        block.FontSize = 13;
        var border = new Border { Child = block, CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 10, 0, 0) };
        border.SetResourceReference(Border.BackgroundProperty, "Brush." + tone + "Soft");
        border.SetResourceReference(Border.BorderBrushProperty, "Brush." + tone + "Line");
        return border;
    }

    private Button Link(string text, int contractId)
    {
        var button = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0), Tag = contractId, Padding = new Thickness(12, 0, 12, 0) };
        button.SetResourceReference(StyleProperty, "Button.Ghost");
        button.Click += OnHistoryClick;
        return button;
    }

    private async Task SelectAsync(int contractId)
    {
        if (!ContractView.Filter(contracts, statusFilter, staffFilter).Any(c => c.Id == contractId))
        {
            statusFilter = null;
            staffFilter = null;
        }

        selectedId = contractId;
        Render();
        await ShowSignaturesAsync().ConfigureAwait(true);
    }

    // Actions

    private async Task NewAsync(int? forStaff = null)
    {
        var created = await ContractDialogs.NewAsync(this, Context, staff, contracts, forStaff ?? staffFilter).ConfigureAwait(true);
        if (created is { } id)
        {
            selectedId = id;
            statusFilter = null;
            await ReloadAsync().ConfigureAwait(true);
        }
    }

    private async Task EditAsync(int tab = 0)
    {
        if (Selected is not { IsSigned: false } c)
        {
            return;
        }

        StaffContractDetailDto detail;
        try
        {
            detail = await Context.Api.GetStaffContractAsync(c.Id).ConfigureAwait(true);
        }
        catch (GymApiException ex)
        {
            Context.Ui.Toast(DocumentErrors.Describe(ex, Context.Language), ToastKind.Error);
            await ReloadAsync().ConfigureAwait(true);
            return;
        }

        if (await ContractDialogs.EditAsync(this, Context, detail, placeholders, tab).ConfigureAwait(true))
        {
            await ReloadAsync().ConfigureAwait(true);
        }
    }

    private async Task SignAsync(ContractSignMethod method = ContractSignMethod.OnScreen, bool drawForSmoke = false)
    {
        if (Selected is not { IsSigned: false } c)
        {
            return;
        }

        if (await ContractDialogs.SignAsync(this, Context, c, settings, method, drawForSmoke).ConfigureAwait(true))
        {
            await ReloadAsync().ConfigureAwait(true);
        }
    }

    private async Task RenewAsync()
    {
        if (Selected is not { } c)
        {
            return;
        }

        if (await ContractDialogs.RenewAsync(this, Context, c).ConfigureAwait(true) is { } renewalId)
        {
            selectedId = renewalId;
            statusFilter = null;
            await ReloadAsync().ConfigureAwait(true);
        }
    }

    private async Task TerminateAsync()
    {
        if (Selected is not { } c)
        {
            return;
        }

        if (await ContractDialogs.TerminateAsync(this, Context, c).ConfigureAwait(true))
        {
            await ReloadAsync().ConfigureAwait(true);
        }
    }

    private async Task DeleteAsync()
    {
        if (Selected is not { IsSigned: false } c)
        {
            return;
        }

        var language = Context.Language;
        var ok = await Context.Ui.ConfirmAsync(
            ContractsText.DeleteTitle,
            FinanceUi.Both(l => ContractsText.DeleteMessage.Format(l, ContractView.NumberText(c.Number, l), c.StaffName)),
            ContractsText.DeleteDraft,
            danger: true).ConfigureAwait(true);
        if (!ok)
        {
            return;
        }

        try
        {
            await Context.Api.DeleteStaffContractAsync(c.Id).ConfigureAwait(true);
            Context.Ui.Toast(ContractsText.Deleted.Format(language, ContractView.NumberText(c.Number, language)));
            selectedId = null;
        }
        catch (GymApiException ex)
        {
            Context.Ui.Toast(DocumentErrors.Describe(ex, language), ToastKind.Error);
        }

        await ReloadAsync().ConfigureAwait(true);
    }

    private async Task PrintAsync()
    {
        if (Selected is not { } c)
        {
            return;
        }

        var preview = new DocumentPrintPreview(
            this,
            Context,
            c.Language,
            choice => Context.Api.PrintStaffContractAsync(c.Id, choice.Language, choice.Logo),
            choice => Context.Api.ExportStaffContractAsync(c.Id, DocumentExportFormat.Html, choice.Language))
        {
            Note = c.IsSigned ? null : ContractsText.PrintDraftNote.For(Context.Language),
        };
        await preview.ShowAsync(FinanceUi.Both(l => PrintText.PrintTitle.Format(l, ContractsText.ContractTitle.Format(l, ContractView.NumberText(c.Number, l), c.StaffName)))).ConfigureAwait(true);
    }

    // Events

    private async void OnStatusChecked(object sender, RoutedEventArgs e)
    {
        if (filling || sender is not FrameworkElement { Tag: StatusRow row } || row.Status == statusFilter)
        {
            return;
        }

        statusFilter = row.Status;
        selectedId = null;
        Render();
        await ShowSignaturesAsync().ConfigureAwait(true);
    }

    private async void OnStaffFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (filling)
        {
            return;
        }

        var picked = StaffFilter.SelectedItem is Choice { Value: int id } ? id : (int?)null;
        if (picked == staffFilter)
        {
            return;
        }

        staffFilter = picked;
        selectedId = null;
        Render();
        await ShowSignaturesAsync().ConfigureAwait(true);
    }

    private async void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (filling || ContractGrid.SelectedItem is not ContractRow row || row.Contract.Id == selectedId)
        {
            return;
        }

        selectedId = row.Contract.Id;
        RenderDetail();
        await ShowSignaturesAsync().ConfigureAwait(true);
    }

    private async void OnHistoryClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: int id })
        {
            await SelectAsync(id).ConfigureAwait(true);
        }
    }

    private async void OnOnlyHisClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: int staffId })
        {
            staffFilter = staffId;
            statusFilter = null;
            Render();
            await ShowSignaturesAsync().ConfigureAwait(true);
        }
    }

    private async void OnNewClick(object sender, RoutedEventArgs e) => await NewAsync().ConfigureAwait(true);

    private async void OnEditClick(object sender, RoutedEventArgs e) => await EditAsync().ConfigureAwait(true);

    private async void OnSignClick(object sender, RoutedEventArgs e) => await SignAsync().ConfigureAwait(true);

    private async void OnRenewClick(object sender, RoutedEventArgs e) => await RenewAsync().ConfigureAwait(true);

    private async void OnOpenRenewalClick(object sender, RoutedEventArgs e)
    {
        if (Selected?.RenewalId is { } id)
        {
            await SelectAsync(id).ConfigureAwait(true);
        }
    }

    private async void OnTerminateClick(object sender, RoutedEventArgs e) => await TerminateAsync().ConfigureAwait(true);

    private async void OnDeleteClick(object sender, RoutedEventArgs e) => await DeleteAsync().ConfigureAwait(true);

    private async void OnPrintClick(object sender, RoutedEventArgs e) => await PrintAsync().ConfigureAwait(true);

    /// <summary>A state chip of the filter.</summary>
    public sealed record StatusRow(ContractStatus? Status, string Name, string Count, bool IsSelected);

    /// <summary>A contract in the list.</summary>
    public sealed record ContractRow(
        StaffContractDto Contract,
        string Number,
        string Language,
        string Staff,
        string Position,
        string Period,
        string Length,
        PillTone Tone,
        string State,
        string Days);
}
