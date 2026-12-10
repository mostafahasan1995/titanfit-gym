using System.Windows;
using System.Windows.Controls;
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
/// The dialogs of the staff contracts (H3): a new draft for a staff member, editing a draft (dates and values, the text,
/// extra clauses), signing (two signature pads, or signed on paper), renewing and ending early. Each returns what changed;
/// the server's checks come back as plain messages. Nothing here blocks the manager beyond the contract's own rules.
/// </summary>
internal static class ContractDialogs
{
    /// <summary>A new draft from the contract template; returns its id.</summary>
    public static async Task<int?> NewAsync(FrameworkElement owner, PageContext context, IReadOnlyList<StaffDto> staff, IReadOnlyList<StaffContractDto> contracts, int? forStaff)
    {
        var language = context.Language;
        var today = FinanceUi.Today;
        var people = staff
            .Where(s => s.IsActive && !s.IsDeleted)
            .OrderBy(s => s.FullName, StringComparer.CurrentCulture)
            .Select(s => new Choice(s.Id, s.FullName))
            .ToList();
        if (people.Count == 0)
        {
            context.Ui.Toast(ContractsText.NoStaff, ToastKind.Warning);
            return null;
        }

        var who = Forms.Pick(ContractsText.FieldStaff, people, forStaff ?? people[0].Value);
        var start = Forms.Date(ContractsText.FieldStart, today);
        var months = Forms.Text(ContractsText.FieldMonths, "12", leftToRight: true, maxLength: 3);
        var probation = Forms.Text(ContractsText.FieldProbation, "3", leftToRight: true, hint: ContractsText.ProbationHint, maxLength: 2);
        var lang = Forms.Pick(ContractsText.FieldLanguage, LanguageChoices(language), DocumentPreview.LanguageOf(language));
        var note = Forms.Text(ContractsText.FieldNote, hint: TemplatesText.Optional, maxLength: StaffContract.NoteMaxLength);
        var ends = DocumentsUi.Caption("", "Brush.Accent");
        ends.FontSize = 14;
        var history = DocumentsUi.Caption("");

        void Defaults()
        {
            var id = Forms.Selected<int>(who.Box);
            var his = contracts.Where(c => c.StaffId == id).ToList();
            var (from, length, trial) = ContractView.NewDefaults(his, today);
            start.Box.SelectedDate = from.ToDateTime(TimeOnly.MinValue);
            months.Box.Text = length.ToString(System.Globalization.CultureInfo.InvariantCulture);
            probation.Box.Text = trial.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var last = his.OrderByDescending(c => c.EndDate).FirstOrDefault();
            history.Text = last is null
                ? ContractsText.FirstContract.For(language)
                : ContractsText.LastContract.Format(language, ContractView.NumberText(last.Number, language), ContractView.Name(last.Status).For(language), DateText.ShortDate(last.EndDate, language));
        }

        void ShowEnds()
        {
            var day = FinanceUi.SelectedDay(start.Box) ?? today;
            ends.Text = ContractView.EndsLine(day, ContractView.Months(months.Box.Text).Value, ContractView.Probation(probation.Box.Text).Value, language);
        }

        who.Box.SelectionChanged += (_, _) => Defaults();
        start.Box.SelectedDateChanged += (_, _) => ShowEnds();
        months.Box.TextChanged += (_, _) => ShowEnds();
        probation.Box.TextChanged += (_, _) => ShowEnds();
        Defaults();
        ShowEnds();

        int? created = null;
        await context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = ContractsText.NewTitle,
            Message = ContractsText.NewMessage,
            Content = Forms.Stack(who.Field, history, Forms.Columns(start.Field, months.Field, probation.Field), ends, lang.Field, note.Field),
            PrimaryText = ContractsText.CreateDraft,
            Width = 640,
            OnPrimary = async () =>
            {
                var (m, monthsError) = ContractView.Months(months.Box.Text);
                var (p, probationError) = ContractView.Probation(probation.Box.Text);
                var day = FinanceUi.SelectedDay(start.Box);
                months.Field.Error = monthsError?.For(language);
                probation.Field.Error = probationError?.For(language);
                start.Field.Error = day is null ? AdminText.Required.For(language) : null;
                if (m is not { } monthCount || p is not { } trialMonths || day is not { } startDay)
                {
                    return false;
                }

                try
                {
                    var detail = await context.Api.CreateStaffContractAsync(new CreateStaffContractRequest(
                        Forms.Selected<int>(who.Box), startDay, monthCount, trialMonths, Forms.Selected<DocumentLanguage>(lang.Box), FormChecks.Optional(note.Box.Text))).ConfigureAwait(true);
                    created = detail.Contract.Id;
                    context.Ui.Toast(ContractsText.Created.Format(language, ContractView.NumberText(detail.Contract.Number, language)));
                    return true;
                }
                catch (GymApiException ex)
                {
                    context.Ui.Toast(DocumentErrors.Describe(ex, language), ToastKind.Error);
                    return false;
                }
            },
        }).ConfigureAwait(true);
        return created;
    }

    /// <summary>
    /// Edits a draft: tab 0 the dates and the values (filled from the data, the manager's own values beside them), tab 1
    /// the contract's text, tab 2 the extra clauses (both in Arabic and English). True when saved.
    /// </summary>
    public static async Task<bool> EditAsync(FrameworkElement owner, PageContext context, StaffContractDetailDto detail, IReadOnlyList<PlaceholderInfo> placeholders, int tab)
    {
        var language = context.Language;
        var c = detail.Contract;
        var start = Forms.Date(ContractsText.FieldStart, c.StartDate);
        var months = Forms.Text(ContractsText.FieldMonths, c.Months.ToString(System.Globalization.CultureInfo.InvariantCulture), leftToRight: true, maxLength: 3);
        var probation = Forms.Text(
            ContractsText.FieldProbation, c.ProbationMonths.ToString(System.Globalization.CultureInfo.InvariantCulture), leftToRight: true, hint: ContractsText.ProbationHint, maxLength: 2);
        var lang = Forms.Pick(ContractsText.FieldLanguage, LanguageChoices(language), c.Language);
        var note = Forms.Text(ContractsText.FieldNote, c.Note, hint: TemplatesText.Optional, maxLength: StaffContract.NoteMaxLength);
        var ends = DocumentsUi.Caption("", "Brush.Accent");
        ends.FontSize = 14;
        void ShowEnds() => ends.Text = ContractView.EndsLine(
            FinanceUi.SelectedDay(start.Box) ?? c.StartDate, ContractView.Months(months.Box.Text).Value, ContractView.Probation(probation.Box.Text).Value, language);
        start.Box.SelectedDateChanged += (_, _) => ShowEnds();
        months.Box.TextChanged += (_, _) => ShowEnds();
        probation.Box.TextChanged += (_, _) => ShowEnds();
        ShowEnds();

        // The values: filled from the data now, the manager's own value beside each.
        var own = new List<(string Key, TextBox Box)>();
        var values = new StackPanel();
        foreach (var row in ContractView.ValueRows(detail, placeholders, language))
        {
            var label = new TextBlock { Text = row.Label, TextWrapping = TextWrapping.Wrap };
            label.SetResourceReference(FrameworkElement.StyleProperty, "Text.Label");
            var now = DocumentsUi.Caption(ContractsText.ValueNow.Format(language, row.Now));
            var box = new TextBox { Text = row.Own ?? "", MaxLength = 200 };
            ThemeAssist.SetPlaceholder(box, ContractsText.OwnValueHint.For(language));
            own.Add((row.Key, box));
            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(label);
            left.Children.Add(now);
            var line = Forms.Columns(left, box);
            line.Margin = new Thickness(0, 0, 0, 10);
            values.Children.Add(line);
        }

        var reload = new Button { Content = ContractsText.ReloadText.For(language), HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(14, 0, 14, 0) };
        reload.SetResourceReference(FrameworkElement.StyleProperty, "Button.Secondary");
        ThemeAssist.SetIcon(reload, UiIcons.Renew);

        var datesTab = Forms.Stack(
            Forms.Columns(start.Field, months.Field, probation.Field),
            ends,
            Forms.Columns(lang.Field, note.Field),
            Heading(ContractsText.ValuesTitle.For(language), ContractsText.ValuesHint.For(language)),
            values.Children.Count == 0 ? DocumentsUi.Caption(ContractsText.NoValues.For(language)) : (UIElement)values,
            Heading(ContractsText.TextSource.Format(language, AcceptanceList.Version(c.TemplateVersion, language)), ContractsText.ReloadHint.For(language)),
            reload);

        // The text and the extra clauses: the same editor as the templates, both languages.
        var groups = DocumentPreview.Groups(DocumentCodes.EmploymentContract);
        var text = new DocumentTextEditor();
        text.Load(detail.SectionsAr, detail.SectionsEn, placeholders, groups);
        var extra = new DocumentTextEditor();
        extra.Load(detail.ExtraClausesAr, detail.ExtraClausesEn, placeholders, groups);
        var (textLanguage, textButtons) = DocumentsUi.Segment("ContractTextLanguage", c.Language == DocumentLanguage.Ar ? 0 : 1, TemplatesText.TabArabic, TemplatesText.TabEnglish);
        var (extraLanguage, extraButtons) = DocumentsUi.Segment("ContractExtraLanguage", c.Language == DocumentLanguage.Ar ? 0 : 1, TemplatesText.TabArabic, TemplatesText.TabEnglish);
        text.TextLanguage = c.Language;
        extra.TextLanguage = c.Language;
        foreach (var button in textButtons)
        {
            button.Checked += (_, _) => text.TextLanguage = textButtons[0].IsChecked == true ? DocumentLanguage.Ar : DocumentLanguage.En;
        }

        foreach (var button in extraButtons)
        {
            button.Checked += (_, _) => extra.TextLanguage = extraButtons[0].IsChecked == true ? DocumentLanguage.Ar : DocumentLanguage.En;
        }

        var textTab = Forms.Stack(textLanguage, DocumentsUi.Caption(ContractsText.TextHint.For(language)), text);
        var extraTab = Forms.Stack(extraLanguage, DocumentsUi.Caption(ContractsText.ExtraHint.For(language)), extra);

        reload.Click += async (_, _) =>
        {
            if (!await context.Ui.ConfirmAsync(ContractsText.ReloadTitle, ContractsText.ReloadMessage, ContractsText.ReloadText).ConfigureAwait(true))
            {
                return;
            }

            try
            {
                var fresh = await context.Api.ReloadStaffContractTextAsync(c.Id).ConfigureAwait(true);
                text.Load(fresh.SectionsAr, fresh.SectionsEn, placeholders, groups);
                context.Ui.Toast(ContractsText.Reloaded.Format(language, AcceptanceList.Version(fresh.Contract.TemplateVersion, language)));
            }
            catch (GymApiException ex)
            {
                context.Ui.Toast(DocumentErrors.Describe(ex, language), ToastKind.Error);
            }
        };

        var (tabs, tabButtons) = DocumentsUi.Segment("ContractEditTab", Math.Clamp(tab, 0, 2), ContractsText.TabDates, ContractsText.TabText, ContractsText.TabExtra);
        var host = new Border { Margin = new Thickness(0, 14, 0, 0) };
        void ShowTab() => host.Child = tabButtons[1].IsChecked == true ? textTab : tabButtons[2].IsChecked == true ? extraTab : datesTab;
        foreach (var button in tabButtons)
        {
            button.Checked += (_, _) => ShowTab();
        }

        ShowTab();
        var content = new StackPanel();
        content.Children.Add(tabs);
        content.Children.Add(host);

        return await context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = FinanceUi.Both(l => ContractsText.EditTitle.Format(l, ContractView.NumberText(c.Number, l), c.StaffName)),
            Message = ContractsText.EditMessage,
            Content = content,
            PrimaryText = ContractsText.SaveDraft,
            Width = 880,
            OnPrimary = async () =>
            {
                var (m, monthsError) = ContractView.Months(months.Box.Text);
                var (p, probationError) = ContractView.Probation(probation.Box.Text);
                var day = FinanceUi.SelectedDay(start.Box);
                months.Field.Error = monthsError?.For(language);
                probation.Field.Error = probationError?.For(language);
                start.Field.Error = day is null ? AdminText.Required.For(language) : null;
                if (m is not { } monthCount || p is not { } trialMonths || day is not { } startDay)
                {
                    tabButtons[0].IsChecked = true;
                    return false;
                }

                try
                {
                    await context.Api.UpdateStaffContractAsync(c.Id, new UpdateStaffContractRequest(
                        startDay,
                        monthCount,
                        trialMonths,
                        Forms.Selected<DocumentLanguage>(lang.Box),
                        text.SectionsAr,
                        text.SectionsEn,
                        extra.SectionsAr,
                        extra.SectionsEn,
                        ContractView.Overrides(own.Select(o => (o.Key, (string?)o.Box.Text))),
                        FormChecks.Optional(note.Box.Text))).ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    context.Ui.Toast(DocumentErrors.Describe(ex, language), ToastKind.Error);
                    return false;
                }

                context.Ui.Toast(ContractsText.DraftSaved.Format(language, ContractView.NumberText(c.Number, language)));
                return true;
            },
        }).ConfigureAwait(true);
    }

    /// <summary>
    /// Signs a draft: two signature pads (the employee and the manager, at least one) or "signed on paper" with the day.
    /// The filled text is frozen. True when signed.
    /// </summary>
    public static async Task<bool> SignAsync(
        FrameworkElement owner, PageContext context, StaffContractDto c, DocumentSettingsDto settings, ContractSignMethod method, bool drawForSmoke)
    {
        var language = context.Language;
        var (segment, buttons) = DocumentsUi.Segment("SignMethod", method == ContractSignMethod.Paper ? 1 : 0, ContractsText.OnScreen, ContractsText.OnPaper);
        var employee = new SignaturePad(ContractsText.EmployeeSignature.For(language), c.StaffName);
        var manager = new SignaturePad(ContractsText.ManagerSignature.For(language), string.IsNullOrWhiteSpace(settings.ManagerName) ? null : settings.ManagerName);
        if (drawForSmoke)
        {
            employee.DrawSampleForSmoke(0);
            manager.DrawSampleForSmoke(1);
        }

        var pads = new ResponsiveColumns { Columns = 2, MinColumnWidth = 280, Gap = 16, RowGap = 14 };
        pads.Children.Add(employee);
        pads.Children.Add(manager);
        var paper = DocumentsUi.Caption(ContractsText.PaperHint.For(language));
        paper.FontSize = 14;
        var day = Forms.Date(ContractsText.FieldSignedOn, FinanceUi.Today);
        var frozen = DocumentsUi.Caption(ContractsText.FrozenWarning.For(language), "Brush.Warning");
        void ShowMethod()
        {
            var onScreen = buttons[0].IsChecked == true;
            pads.Visibility = onScreen ? Visibility.Visible : Visibility.Collapsed;
            paper.Visibility = onScreen ? Visibility.Collapsed : Visibility.Visible;
        }

        foreach (var button in buttons)
        {
            button.Checked += (_, _) => ShowMethod();
        }

        ShowMethod();
        var content = Forms.Stack(segment, pads, paper, day.Field, frozen);

        return await context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = FinanceUi.Both(l => ContractsText.SignTitle.Format(l, ContractView.NumberText(c.Number, l), c.StaffName)),
            Message = FinanceUi.Both(l => ContractsText.SignMessage.Format(
                l, DateText.ShortDate(c.StartDate, l), DateText.ShortDate(c.EndDate, l), AdminText.Months(c.Months, l))),
            Content = content,
            PrimaryText = ContractsText.SignContract,
            Width = 760,
            OnPrimary = async () =>
            {
                var how = buttons[0].IsChecked == true ? ContractSignMethod.OnScreen : ContractSignMethod.Paper;
                var signedOn = FinanceUi.SelectedDay(day.Box);
                day.Field.Error = signedOn is null ? AdminText.Required.For(language) : null;
                if (signedOn is null)
                {
                    return false;
                }

                byte[]? employeePng = null;
                byte[]? managerPng = null;
                if (how == ContractSignMethod.OnScreen)
                {
                    employeePng = employee.ToPng();
                    managerPng = manager.ToPng();
                    if (ContractView.SignProblem(how, employeePng is not null, managerPng is not null) is { } problem)
                    {
                        context.Ui.Toast(problem, ToastKind.Warning);
                        return false;
                    }
                }

                try
                {
                    await context.Api.SignStaffContractAsync(c.Id, new SignStaffContractRequest(how, signedOn, employeePng, managerPng)).ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    context.Ui.Toast(DocumentErrors.Describe(ex, language), ToastKind.Error);
                    return false;
                }

                context.Ui.Toast(ContractsText.Signed.Format(language, ContractView.NumberText(c.Number, language)));
                return true;
            },
        }).ConfigureAwait(true);
    }

    /// <summary>A renewal: a new draft linked to the contract (the day after its end, as long, no probation unless given). Returns its id.</summary>
    public static async Task<int?> RenewAsync(FrameworkElement owner, PageContext context, StaffContractDto c)
    {
        var language = context.Language;
        var start = Forms.Date(ContractsText.FieldStart, ContractRules.RenewalStart(c.EndDate));
        var months = Forms.Text(ContractsText.FieldMonths, c.Months.ToString(System.Globalization.CultureInfo.InvariantCulture), leftToRight: true, maxLength: 3);
        var probation = Forms.Text(ContractsText.FieldProbation, "0", leftToRight: true, hint: ContractsText.ProbationHint, maxLength: 2);
        var note = Forms.Text(ContractsText.FieldNote, hint: TemplatesText.Optional, maxLength: StaffContract.NoteMaxLength);
        var ends = DocumentsUi.Caption("", "Brush.Accent");
        ends.FontSize = 14;
        void ShowEnds() => ends.Text = ContractView.EndsLine(
            FinanceUi.SelectedDay(start.Box) ?? ContractRules.RenewalStart(c.EndDate), ContractView.Months(months.Box.Text).Value, ContractView.Probation(probation.Box.Text).Value, language);
        start.Box.SelectedDateChanged += (_, _) => ShowEnds();
        months.Box.TextChanged += (_, _) => ShowEnds();
        probation.Box.TextChanged += (_, _) => ShowEnds();
        ShowEnds();

        int? renewal = null;
        await context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = FinanceUi.Both(l => ContractsText.RenewTitle.Format(l, ContractView.NumberText(c.Number, l), c.StaffName)),
            Message = ContractsText.RenewMessage,
            Content = Forms.Stack(Forms.Columns(start.Field, months.Field, probation.Field), ends, note.Field),
            PrimaryText = ContractsText.CreateRenewal,
            Width = 620,
            OnPrimary = async () =>
            {
                var (m, monthsError) = ContractView.Months(months.Box.Text);
                var (p, probationError) = ContractView.Probation(probation.Box.Text);
                months.Field.Error = monthsError?.For(language);
                probation.Field.Error = probationError?.For(language);
                if (m is not { } monthCount || p is not { } trialMonths)
                {
                    return false;
                }

                try
                {
                    var detail = await context.Api.RenewStaffContractAsync(
                        c.Id, new RenewStaffContractRequest(FinanceUi.SelectedDay(start.Box), monthCount, trialMonths, FormChecks.Optional(note.Box.Text))).ConfigureAwait(true);
                    renewal = detail.Contract.Id;
                    context.Ui.Toast(ContractsText.RenewalCreated.Format(language, ContractView.NumberText(detail.Contract.Number, language)));
                    return true;
                }
                catch (GymApiException ex)
                {
                    context.Ui.Toast(DocumentErrors.Describe(ex, language), ToastKind.Error);
                    return false;
                }
            },
        }).ConfigureAwait(true);
        return renewal;
    }

    /// <summary>Ends a signed contract early (a day and a note). True when ended.</summary>
    public static async Task<bool> TerminateAsync(FrameworkElement owner, PageContext context, StaffContractDto c)
    {
        var language = context.Language;
        var day = Forms.Date(ContractsText.FieldEndedOn, FinanceUi.Today);
        var note = Forms.Text(ContractsText.FieldReason, hint: TemplatesText.Optional, maxLength: StaffContract.NoteMaxLength);
        return await context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = FinanceUi.Both(l => ContractsText.TerminateTitle.Format(l, ContractView.NumberText(c.Number, l), c.StaffName)),
            Message = ContractsText.TerminateMessage,
            Content = Forms.Stack(day.Field, note.Field),
            PrimaryText = ContractsText.Terminate,
            Tone = DialogTone.Danger,
            Width = 560,
            OnPrimary = async () =>
            {
                var endedOn = FinanceUi.SelectedDay(day.Box);
                day.Field.Error = endedOn is null ? AdminText.Required.For(language) : null;
                if (endedOn is not { } ended)
                {
                    return false;
                }

                try
                {
                    await context.Api.TerminateStaffContractAsync(c.Id, new TerminateStaffContractRequest(ended, FormChecks.Optional(note.Box.Text))).ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    context.Ui.Toast(DocumentErrors.Describe(ex, language), ToastKind.Error);
                    return false;
                }

                context.Ui.Toast(ContractsText.Terminated.Format(language, ContractView.NumberText(c.Number, language)));
                return true;
            },
        }).ConfigureAwait(true);
    }

    private static IReadOnlyList<Choice> LanguageChoices(AppLanguage language) =>
    [
        new(DocumentLanguage.Ar, ContractsText.InArabic.For(language)),
        new(DocumentLanguage.En, ContractsText.InEnglish.For(language)),
    ];

    private static StackPanel Heading(string title, string hint)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        panel.Children.Add(DocumentsUi.Strong(title, 16));
        var caption = DocumentsUi.Caption(hint);
        caption.Margin = new Thickness(0, 2, 0, 0);
        panel.Children.Add(caption);
        return panel;
    }
}
