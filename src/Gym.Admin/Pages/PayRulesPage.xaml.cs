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

public static class PayRulesText
{
    public static LocalText Nav { get; } = new("Pay rules", "قواعد الأجور");

    public static LocalText Title { get; } = new("Recurring pay rules", "قواعد الأجور المتكررة");

    public static LocalText FilterCurrent { get; } = new("In effect", "السارية");

    public static LocalText FilterAll { get; } = new("All", "الكل");

    public static LocalText Add { get; } = new("Add rule", "إضافة قاعدة");

    public static LocalText KindAllowance { get; } = new("Allowance", "بدل");

    public static LocalText KindDeduction { get; } = new("Deduction", "حسم");

    public static LocalText PercentOfBase { get; } = new("{0} % of the base salary", "{0} % من الراتب الأساسي");

    public static LocalText ScopeAll { get; } = new("All staff", "كل الموظفين");

    public static LocalText ScopePosition { get; } = new("A position", "وظيفة");

    public static LocalText ScopeStaff { get; } = new("One staff member", "موظف واحد");

    public static LocalText ScopePositionOf { get; } = new("Position: {0}", "الوظيفة: {0}");

    public static LocalText FromMonth { get; } = new("From {0}", "من {0}");

    public static LocalText FromTo { get; } = new("{0} to {1}", "من {0} إلى {1}");

    public static LocalText OnlyMonth { get; } = new("{0} only", "{0} فقط");

    public static LocalText StateCurrent { get; } = new("In effect", "سارية");

    public static LocalText StateUpcoming { get; } = new("Upcoming", "قادمة");

    public static LocalText StateEnded { get; } = new("Ended", "انتهت");

    public static LocalText TypeLabel { get; } = new("Type (from Lists)", "النوع (من القوائم)");

    public static LocalText TypeChoice { get; } = new("{0} ({1})", "{0} ({1})");

    public static LocalText ValueKind { get; } = new("Amount or percent", "مبلغ أو نسبة");

    public static LocalText ModeAmount { get; } = new("Amount", "مبلغ");

    public static LocalText ModePercent { get; } = new("% of base salary", "% من الراتب الأساسي");

    public static LocalText PercentLabel { get; } = new("Percent of the base salary", "النسبة من الراتب الأساسي");

    public static LocalText AppliesTo { get; } = new("Applies to", "تُطبَّق على");

    public static LocalText FromLabel { get; } = new("First month", "الشهر الأول");

    public static LocalText ToLabel { get; } = new("Last month", "الشهر الأخير");

    public static LocalText NoEnd { get; } = new("No end", "بلا نهاية");

    public static LocalText ActiveLabel { get; } = new("In use (on)", "مستخدمة (مفعّلة)");

    public static LocalText NewTitle { get; } = new("New pay rule", "قاعدة أجر جديدة");

    public static LocalText EditTitle { get; } = new("Edit pay rule", "تعديل قاعدة الأجر");

    public static LocalText DialogNote { get; } = new(
        "Applied in every payroll draft of the months it covers, as its own line. Paid months stay as they were paid.",
        "تُطبَّق في كل مسودة رواتب للأشهر التي تشملها، كسطر مستقل. الأشهر المدفوعة تبقى كما دُفعت.");

    public static LocalText DeleteTitle { get; } = new("Delete this rule?", "حذف هذه القاعدة؟");

    public static LocalText DeleteText { get; } = new(
        "{0}: the payroll drafts lose its line; paid months keep it.", "{0}: تُحذف من مسودات الرواتب؛ والأشهر المدفوعة تحتفظ بها.");

    public static LocalText PercentInvalid { get; } = new(
        "Enter a percent above 0 and up to 100, e.g. 7 or 2.5.", "أدخل نسبة أكبر من 0 وحتى 100، مثل 7 أو 2.5.");

    public static LocalText ToBeforeFrom { get; } = new("The last month cannot be before the first month.", "لا يمكن أن يكون الشهر الأخير قبل الشهر الأول.");

    public static LocalText Empty { get; } = new(
        "No pay rules yet. Add one, e.g. social insurance 7 % for all staff.", "لا توجد قواعد بعد. أضف واحدة، مثل التأمينات الاجتماعية 7 % لكل الموظفين.");

    public static LocalText PayrollTitle { get; } = new("In the payroll", "في كشف الرواتب");

    public static LocalText PayrollHelp { get; } = new(
        "Each rule that covers a month is its own line in that month's payroll draft and on the payslip: allowances add to the pay, deductions take off. Paying a month freezes its lines; a rule changed later changes only the drafts.",
        "كل قاعدة تشمل شهرًا تظهر كسطر مستقل في مسودة رواتب ذلك الشهر وفي قسيمة الراتب: البدلات تُضاف والحسميات تُخصم. دفع الشهر يثبّت سطوره؛ وتعديل القاعدة لاحقًا يغيّر المسودات فقط.");

    public static LocalText ThisMonth { get; } = new("This month's draft · {0}", "مسودة هذا الشهر · {0}");

    public static LocalText MonthTotal { get; } = new("{0} staff", "عدد الموظفين {0}");

    public static LocalText NoLines { get; } = new("No rule lines in this month's draft.", "لا توجد سطور قواعد في مسودة هذا الشهر.");

    public static LocalText CountText { get; } = new("Rules: {0}", "عدد القواعد: {0}");

    public static LocalText Deleted { get; } = new("Rule deleted.", "تم حذف القاعدة.");
}

/// <summary>
/// Finance > Pay rules (H2): the recurring allowances and deductions (amount or % of the base salary; all staff, a
/// position or one person; from a month, optional last month); add, edit, delete; this month's draft lines.
/// </summary>
public partial class PayRulesPage : PageView
{
    private IReadOnlyList<PayRuleDto> rules = [];
    private IReadOnlyList<PayItemTypeDto> types = [];
    private IReadOnlyList<PositionDto> positions = [];
    private IReadOnlyList<EmployeeDto> employees = [];
    private PayrollDto? month;
    private bool all;
    private bool updating;

    public PayRulesPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
    }

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        rules = await Context.Api.GetPayRulesAsync(includeInactive: true, ct: cancellationToken).ConfigureAwait(true);
        types = await Context.Api.GetPayItemTypesAsync(includeInactive: true, ct: cancellationToken).ConfigureAwait(true);
        positions = await Context.Api.GetPositionsAsync(includeInactive: true, ct: cancellationToken).ConfigureAwait(true);
        employees = await Context.Api.GetEmployeesAsync(includeInactive: false, ct: cancellationToken).ConfigureAwait(true);
        await LoadMonthAsync(cancellationToken).ConfigureAwait(true);
        Render();
    }

    public override void OnLanguageChanged() => Render();

    /// <summary>Smoke screenshots: every rule, also the ended and switched-off ones.</summary>
    internal void ShowAllForSmoke()
    {
        all = true;
        updating = true;
        AllTab.IsChecked = true;
        updating = false;
        Render();
    }

    /// <summary>Smoke screenshots: a new rule filled in (2.5 % of the base salary for one position, from next month).</summary>
    internal void AddForSmoke() => _ = EditAsync(null, fill: true);

    /// <summary>Smoke screenshots: the edit form of an amount rule for a position.</summary>
    internal void EditForSmoke()
    {
        if ((rules.FirstOrDefault(r => r.Scope == PayRuleScope.Position && r.Amount is not null) ?? rules.FirstOrDefault()) is { } rule)
        {
            _ = EditAsync(rule);
        }
    }

    private async Task LoadMonthAsync(CancellationToken cancellationToken)
    {
        var today = FinanceUi.Today;
        try
        {
            month = await Context.Api.GetPayrollAsync(today.Year, today.Month, cancellationToken).ConfigureAwait(true);
        }
        catch (GymApiException)
        {
            month = null; // the payroll needs its own permission: the rules page works without it
        }
    }

    private void Render()
    {
        var language = Context.Language;
        var today = FinanceUi.Today;
        var listed = PayRuleLogic.Listed(rules, all, today);
        CountText.Text = PayRulesText.CountText.Format(language, NumberText.Format(listed.Count));
        ListPanel.Children.Clear();
        foreach (var rule in listed)
        {
            ListPanel.Children.Add(Row(rule, today, language));
        }

        EmptyText.Visibility = listed.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        RenderMonth(language);
    }

    private Border Row(PayRuleDto rule, DateOnly today, AppLanguage language)
    {
        var edit = new Button { Content = CommonText.Edit.For(language) };
        edit.SetResourceReference(StyleProperty, "Button.Ghost");
        edit.Click += async (_, _) => await RunAsync(() => EditAsync(rule)).ConfigureAwait(true);
        var delete = new Button { Margin = new Thickness(6, 0, 0, 0), ToolTip = CommonText.Delete.For(language) };
        delete.SetResourceReference(StyleProperty, "Button.Icon");
        ThemeAssist.SetIcon(delete, UiIcons.Trash);
        delete.Click += async (_, _) => await RunAsync(() => DeleteAsync(rule)).ConfigureAwait(true);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        buttons.Children.Add(edit);
        buttons.Children.Add(delete);
        DockPanel.SetDock(buttons, Dock.Right);

        var name = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 4), TextWrapping = TextWrapping.Wrap, FontSize = 15 };
        name.SetResourceReference(StyleProperty, "Text.Strong");
        BidiText.SetText(name, PayRuleLogic.TypeName(rule, language));
        var (stateText, stateTone) = PayRuleLogic.StateLabel(PayRuleLogic.State(rule, today));
        var title = new WrapPanel();
        title.Children.Add(name);
        title.Children.Add(Pill(PayRuleLogic.KindName(rule.Kind), rule.Kind == PayItemKind.Deduction ? PillTone.Warning : PillTone.Good, language));
        title.Children.Add(Pill(stateText, stateTone, language));

        var value = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 14, Margin = new Thickness(0, 0, 0, 2) };
        value.SetResourceReference(StyleProperty, "Text.Body");
        value.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextTertiary");
        BidiText.SetText(value, BidiText.FixNumbers(PayRuleLogic.ValueText(rule, language) + " · " + PayRuleLogic.ScopeText(rule, language), language));
        var months = new TextBlock { TextWrapping = TextWrapping.Wrap };
        months.SetResourceReference(StyleProperty, "Text.Caption");
        var monthsText = PayRuleLogic.MonthsText(rule.FromMonth, rule.ToMonth, language);
        BidiText.SetText(months, BidiText.FixNumbers(string.IsNullOrWhiteSpace(rule.Note) ? monthsText : monthsText + " · " + rule.Note, language));

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(title);
        text.Children.Add(value);
        text.Children.Add(months);
        var line = new DockPanel();
        line.Children.Add(buttons);
        line.Children.Add(text);
        var border = new Border
        {
            Child = line,
            Padding = new Thickness(14, 8, 8, 8),
            Margin = new Thickness(0, 0, 0, 8),
            Opacity = PayRuleLogic.State(rule, today) is PayRuleState.Ended or PayRuleState.Off ? 0.8 : 1,
        };
        border.SetResourceReference(StyleProperty, "Card.Inset");
        return border;
    }

    private static StatusPill Pill(LocalText text, PillTone tone, AppLanguage language) =>
        new() { Text = text.For(language), Tone = tone, Margin = new Thickness(0, 0, 6, 4), VerticalAlignment = VerticalAlignment.Center };

    /// <summary>This month's draft: each rule type's lines, total and staff count (the payroll permission is needed).</summary>
    private void RenderMonth(AppLanguage language)
    {
        MonthPanel.Children.Clear();
        if (month is not { } payroll)
        {
            MonthSection.Visibility = Visibility.Collapsed;
            return;
        }

        MonthSection.Visibility = Visibility.Visible;
        MonthTitle.Text = PayRulesText.ThisMonth.Format(language, FinanceMonths.Name(payroll.Year, payroll.Month, language));
        var totals = PayRuleLogic.MonthTotals(payroll);
        if (totals.Count == 0)
        {
            MonthPanel.Children.Add(FinanceUi.Caption(PayRulesText.NoLines.For(language)));
            return;
        }

        foreach (var total in totals)
        {
            var amount = new TextBlock
            {
                Text = (total.Kind == PayItemKind.Deduction ? "− " : "+ ") + Money.Format(payroll.Currency, total.Total, language),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Top,
                FontSize = 14,
            };
            amount.SetResourceReference(StyleProperty, "Text.Strong");
            amount.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Gold");
            DockPanel.SetDock(amount, Dock.Right);
            var name = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 14 };
            name.SetResourceReference(StyleProperty, "Text.Body");
            BidiText.SetText(name, HrFormat.Name(total.NameEn, total.NameAr, language));
            var count = FinanceUi.Caption(PayRulesText.MonthTotal.Format(language, NumberText.Format(total.StaffCount)));
            var texts = new StackPanel();
            texts.Children.Add(name);
            texts.Children.Add(count);
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            row.Children.Add(amount);
            row.Children.Add(texts);
            MonthPanel.Children.Add(row);
        }
    }

    /// <summary>Adds (<paramref name="rule"/> null) or edits a rule.</summary>
    private async Task EditAsync(PayRuleDto? rule, bool fill = false)
    {
        var language = Context.Language;
        var currency = ExchangeRates.Current.InputCurrency;
        var today = FinanceUi.Today;

        var typeChoices = types
            .Where(t => t.IsActive || t.Id == rule?.TypeId)
            .OrderBy(t => t.Kind).ThenBy(t => t.SortOrder).ThenBy(t => t.Id)
            .Select(t => new Choice(t.Id, PayRulesText.TypeChoice.Format(language, HrFormat.Name(t.NameEn, t.NameAr, language), PayRuleLogic.KindName(t.Kind).For(language))))
            .ToList();
        var type = Forms.Pick(PayRulesText.TypeLabel, typeChoices, rule?.TypeId);

        var (modeFrame, amountMode, percentMode) = FinanceUi.Segment("pay-rule-mode", PayRulesText.ModeAmount, PayRulesText.ModePercent, rule?.Percent is null);
        string? initial = null;
        if (rule?.Percent is { } percent)
        {
            initial = PayRuleLogic.PercentText(percent);
        }
        else if (rule?.Amount is { } amount && rule.Currency == currency)
        {
            initial = Money.FormatAmount(currency, amount).Replace(",", "", StringComparison.Ordinal);
        }

        var value = Forms.Text(FinanceText.AmountLabel(currency), initial, leftToRight: true, maxLength: 18);
        void ShowMode() => value.Field.Label = (percentMode.IsChecked == true ? PayRulesText.PercentLabel : FinanceText.AmountLabel(currency)).For(language);
        amountMode.Checked += (_, _) => ShowMode();
        percentMode.Checked += (_, _) => ShowMode();

        var (scopeFrame, scopes) = HrForms.Segmented("pay-rule-scope", PayRulesText.ScopeAll, PayRulesText.ScopePosition, PayRulesText.ScopeStaff);
        var position = Forms.Pick(
            FinanceText.ColumnPosition,
            positions.Where(p => p.IsActive || p.Id == rule?.PositionId).Select(p => new Choice(p.Id, HrFormat.PositionName(p, language))),
            rule?.PositionId);
        var person = Forms.Pick(FinanceText.ColumnStaff, FinanceUi.StaffChoices(employees, rule?.StaffId), rule?.StaffId);
        PayRuleScope Scope() => scopes[1].IsChecked == true ? PayRuleScope.Position : scopes[2].IsChecked == true ? PayRuleScope.Staff : PayRuleScope.All;
        void ShowScope()
        {
            position.Field.Visibility = Scope() == PayRuleScope.Position ? Visibility.Visible : Visibility.Collapsed;
            person.Field.Visibility = Scope() == PayRuleScope.Staff ? Visibility.Visible : Visibility.Collapsed;
        }

        foreach (var scope in scopes)
        {
            scope.Checked += (_, _) => ShowScope();
        }

        scopes[rule?.Scope switch { PayRuleScope.Position => 1, PayRuleScope.Staff => 2, _ => 0 }].IsChecked = true;

        var from = Forms.Pick(
            PayRulesText.FromLabel,
            PayRuleLogic.Months(today, rule?.FromMonth).Select(m => new Choice(m, FinanceMonths.Name(m, language))),
            ListRules.MonthOf(rule?.FromMonth ?? today));
        var toChoices = new List<Choice> { new(null, PayRulesText.NoEnd.For(language)) };
        toChoices.AddRange(PayRuleLogic.Months(today, rule?.ToMonth).Select(m => new Choice(m, FinanceMonths.Name(m, language))));
        var to = Forms.Pick(PayRulesText.ToLabel, toChoices, rule?.ToMonth is { } last ? ListRules.MonthOf(last) : null);
        var note = Forms.Text(FinanceText.NoteOptional, rule?.Note, maxLength: 200);
        var active = Forms.Check(PayRulesText.ActiveLabel, rule?.IsActive ?? true);

        if (fill)
        {
            var deduction = types.FirstOrDefault(t => t.IsActive && t.Kind == PayItemKind.Deduction && !t.IsBuiltIn)
                ?? types.FirstOrDefault(t => t.IsActive && t.Kind == PayItemKind.Deduction);
            type.Box.SelectedItem = typeChoices.FirstOrDefault(c => Equals(c.Value, deduction?.Id)) ?? type.Box.SelectedItem;
            percentMode.IsChecked = true;
            value.Box.Text = "2.5";
            scopes[1].IsChecked = true;
            var head = positions.FirstOrDefault(p => p.Code == PositionCodes.HeadTrainer) ?? positions.FirstOrDefault(p => p.IsActive);
            position.Box.SelectedItem = (position.Box.ItemsSource as IEnumerable<Choice>)?.FirstOrDefault(c => Equals(c.Value, head?.Id)) ?? position.Box.SelectedItem;
            from.Box.SelectedItem = (from.Box.ItemsSource as IEnumerable<Choice>)?.FirstOrDefault(c => Equals(c.Value, ListRules.MonthOf(today).AddMonths(1)))
                ?? from.Box.SelectedItem;
            note.Box.Text = language == AppLanguage.Arabic ? "تأمين صحي للمدربين الرئيسيين" : "Health insurance for head trainers";
        }

        ShowMode();
        ShowScope();

        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = rule is null ? PayRulesText.NewTitle : PayRulesText.EditTitle,
            Content = Forms.Stack(
                type.Field,
                FinanceUi.Labelled(PayRulesText.ValueKind, modeFrame),
                value.Field,
                FinanceUi.Labelled(PayRulesText.AppliesTo, scopeFrame),
                position.Field,
                person.Field,
                Forms.Columns(from.Field, to.Field),
                note.Field,
                active,
                Forms.Note(PayRulesText.DialogNote.For(language))),
            PrimaryText = CommonText.Save,
            Tone = DialogTone.Gold,
            Width = 680,
            OnPrimary = async () =>
            {
                var scope = Scope();
                var result = PayRuleLogic.Validate(
                    FinanceUi.SelectedId(type.Box),
                    percentMode.IsChecked == true,
                    value.Box.Text,
                    currency,
                    scope,
                    FinanceUi.SelectedId(position.Box),
                    FinanceUi.SelectedId(person.Box),
                    from.Box.SelectedItem is Choice { Value: DateOnly first } ? first : null,
                    to.Box.SelectedItem is Choice { Value: DateOnly end } ? end : null,
                    note.Box.Text,
                    active.IsChecked == true);
                type.Field.Error = result.TypeError?.For(language);
                value.Field.Error = result.ValueError?.For(language);
                position.Field.Error = scope == PayRuleScope.Position ? result.TargetError?.For(language) : null;
                person.Field.Error = scope == PayRuleScope.Staff ? result.TargetError?.For(language) : null;
                from.Field.Error = result.FromError?.For(language);
                to.Field.Error = result.ToError?.For(language);
                if (result.Request is not { } request)
                {
                    return false;
                }

                try
                {
                    _ = rule is null
                        ? await Context.Api.CreatePayRuleAsync(request).ConfigureAwait(true)
                        : await Context.Api.UpdatePayRuleAsync(rule.Id, request).ConfigureAwait(true);
                    await ReloadAsync().ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    Context.Ui.Toast(H2Errors.Describe(ex, language), ToastKind.Error);
                    return false;
                }

                Context.Ui.Toast(AdminText.Saved);
                return true;
            },
        }).ConfigureAwait(true);
    }

    private async Task DeleteAsync(PayRuleDto rule)
    {
        var confirmed = await Context.Ui.ConfirmAsync(
            PayRulesText.DeleteTitle,
            FinanceUi.Both(l => BidiText.FixNumbers(
                PayRulesText.DeleteText.Format(l, PayRuleLogic.TypeName(rule, l) + " · " + PayRuleLogic.ValueText(rule, l)), l)),
            CommonText.Delete,
            danger: true).ConfigureAwait(true);
        if (!confirmed)
        {
            return;
        }

        try
        {
            await Context.Api.DeletePayRuleAsync(rule.Id).ConfigureAwait(true);
            Context.Ui.Toast(PayRulesText.Deleted);
        }
        catch (GymApiException ex)
        {
            Context.Ui.Toast(H2Errors.Describe(ex, Context.Language), ToastKind.Error);
        }

        await ReloadAsync().ConfigureAwait(true);
    }

    private async Task ReloadAsync()
    {
        rules = await Context.Api.GetPayRulesAsync(includeInactive: true).ConfigureAwait(true);
        await LoadMonthAsync(CancellationToken.None).ConfigureAwait(true);
        Render();
    }

    private async Task RunAsync(Func<Task> work)
    {
        try
        {
            await work().ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Any failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }
    }

    private void OnFilterChecked(object sender, RoutedEventArgs e)
    {
        if (updating || !IsLoaded)
        {
            return;
        }

        all = ReferenceEquals(sender, AllTab);
        Render();
    }

    private async void OnAddClick(object sender, RoutedEventArgs e) => await RunAsync(() => EditAsync(null)).ConfigureAwait(true);
}

/// <summary>The H2 strings of the payroll sheet and the payslip: the recurring pay rule lines.</summary>
public static class PayrollH2Text
{
    public static LocalText CsvRuleAllowances { get; } = new("Recurring allowances", "البدلات المتكررة");

    public static LocalText CsvRuleDeductions { get; } = new("Recurring deductions", "الحسميات المتكررة");

    public static LocalText RuleDetail { get; } = new("Recurring (pay rule)", "متكرر (قاعدة أجر)");

    public static LocalText RuleDetailPercent { get; } = new("{0} % of the base salary · recurring", "{0} % من الراتب الأساسي · متكرر");
}
