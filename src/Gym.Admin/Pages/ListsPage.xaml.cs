using System.Windows;
using System.Windows.Controls;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Client;
using Gym.Contracts;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

public static class ListsText
{
    public static LocalText Nav { get; } = new("Lists", "القوائم");

    public static LocalText TabAllowances { get; } = new("Allowances & bonuses", "البدلات والمكافآت");

    public static LocalText TabDeductions { get; } = new("Deductions", "الحسميات");

    public static LocalText TabLeaveTypes { get; } = new("Leave types", "أنواع الإجازات");

    public static LocalText TabPaymentMethods { get; } = new("Payment methods", "طرق الدفع");

    public static LocalText Add { get; } = new("Add", "إضافة");

    public static LocalText TitleAllowances { get; } = new("Types of allowances and bonuses", "أنواع البدلات والمكافآت");

    public static LocalText TitleDeductions { get; } = new("Types of deductions", "أنواع الحسميات");

    public static LocalText TitleLeaveTypes { get; } = new("Leave types", "أنواع الإجازات");

    public static LocalText TitlePaymentMethods { get; } = new("Payment methods", "طرق الدفع");

    public static LocalText HelpAllowances { get; } = new(
        "Used for one-off bonuses and the recurring pay rules (e.g. a transport allowance). A type that is switched off stays on the rows that already use it.",
        "تُستخدم للمكافآت لمرة واحدة ولقواعد الأجور المتكررة (مثل بدل المواصلات). النوع الموقوف يبقى على السجلات التي تستخدمه.");

    public static LocalText HelpDeductions { get; } = new(
        "Used for one-off deductions and the recurring pay rules (e.g. social insurance, health insurance). A type that is switched off stays on the rows that already use it.",
        "تُستخدم للحسميات لمرة واحدة ولقواعد الأجور المتكررة (مثل التأمينات الاجتماعية والتأمين الصحي). النوع الموقوف يبقى على السجلات التي تستخدمه.");

    public static LocalText HelpLeaveTypes { get; } = new(
        "Annual, sick and unpaid leave are built in and always on. Your own types are paid or unpaid, and may count against the annual leave balance.",
        "الإجازة السنوية والمرضية وبلا أجر مدمجة ومفعّلة دائمًا. الأنواع التي تضيفها مدفوعة أو بلا أجر، وقد تُحسب من رصيد الإجازة السنوية.");

    public static LocalText HelpPaymentMethods { get; } = new(
        "Chosen when money is taken or paid (renewals, sales, expenses). Cash is built in and always on: a payment without a method is cash.",
        "تُختار عند استلام المال أو دفعه (التجديد والمبيعات والمصاريف). النقد مدمج ومفعّل دائمًا: الدفعة بلا طريقة تُعدّ نقدًا.");

    public static LocalText AboutTitle { get; } = new("About this list", "عن هذه القائمة");

    public static LocalText BuiltIn { get; } = new("Built-in", "مدمج");

    public static LocalText BuiltInLegend { get; } = new("comes with the system; it can be renamed.", "يأتي مع النظام؛ يمكن تغيير اسمه.");

    public static LocalText OffLegend { get; } = new(
        "Nothing is deleted: a row that is switched off is no longer offered, and the records that use it keep it.",
        "لا يُحذف شيء: السطر الموقوف لا يُعرض للاختيار، والسجلات التي تستخدمه تحتفظ به.");

    public static LocalText Paid { get; } = new("Paid", "مدفوعة");

    public static LocalText Unpaid { get; } = new("Unpaid", "بلا أجر");

    public static LocalText FromBalance { get; } = new("From the annual balance", "من الرصيد السنوي");

    public static LocalText AlwaysOn { get; } = new("Always on", "مفعّل دائمًا");

    public static LocalText Off { get; } = new("Off", "موقوف");

    public static LocalText CountText { get; } = new("{0} on · {1} off", "{0} مفعّل · {1} موقوف");

    public static LocalText Empty { get; } = new("Nothing here yet. Add the first one.", "لا يوجد شيء بعد. أضف الأول.");

    public static LocalText NewAllowance { get; } = new("New allowance or bonus type", "نوع بدل أو مكافأة جديد");

    public static LocalText NewDeduction { get; } = new("New deduction type", "نوع حسم جديد");

    public static LocalText NewLeaveType { get; } = new("New leave type", "نوع إجازة جديد");

    public static LocalText NewPaymentMethod { get; } = new("New payment method", "طريقة دفع جديدة");

    public static LocalText EditTitle { get; } = new("Rename", "إعادة التسمية");

    public static LocalText PaidLabel { get; } = new("Paid leave (the days are paid)", "إجازة مدفوعة (الأيام مدفوعة الأجر)");

    public static LocalText FromBalanceLabel { get; } = new("Counts against the annual leave balance", "تُحسب من رصيد الإجازة السنوية");

    public static LocalText BuiltInFlagsNote { get; } = new(
        "A built-in leave type keeps its rules; only its names change.",
        "نوع الإجازة المدمج يحتفظ بقواعده؛ يتغير اسمه فقط.");
}

/// <summary>
/// Admin > Lists (H2): the types of allowances and bonuses, of deductions, the leave types and the payment methods; add,
/// rename, switch off / on; built-in rows marked.
/// </summary>
public partial class ListsPage : PageView
{
    private ListTab tab = ListTab.Allowances;
    private IReadOnlyList<PayItemTypeDto> payTypes = [];
    private IReadOnlyList<LeaveTypeDto> leaveTypes = [];
    private IReadOnlyList<PaymentMethodDto> methods = [];
    private bool updating;

    public ListsPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
    }

    private IReadOnlyList<ListEntry> Entries => ListsLogic.Entries(tab, payTypes, leaveTypes, methods);

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken).ConfigureAwait(true);
        Render();
    }

    public override void OnLanguageChanged() => Render();

    /// <summary>Smoke screenshots: one of the lists.</summary>
    internal Task ShowTabForSmokeAsync(ListTab shown)
    {
        SetTab(shown);
        return Task.CompletedTask;
    }

    /// <summary>Smoke screenshots: a new leave type, filled in (paid, not from the balance).</summary>
    internal void AddLeaveTypeForSmoke()
    {
        SetTab(ListTab.LeaveTypes);
        _ = EditAsync(null, fill: true);
    }

    private void SetTab(ListTab shown)
    {
        tab = shown;
        updating = true;
        AllowancesTab.IsChecked = shown == ListTab.Allowances;
        DeductionsTab.IsChecked = shown == ListTab.Deductions;
        LeaveTab.IsChecked = shown == ListTab.LeaveTypes;
        MethodsTab.IsChecked = shown == ListTab.PaymentMethods;
        updating = false;
        Render();
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        payTypes = await Context.Api.GetPayItemTypesAsync(includeInactive: true, ct: cancellationToken).ConfigureAwait(true);
        leaveTypes = await Context.Api.GetLeaveTypesAsync(includeInactive: true, ct: cancellationToken).ConfigureAwait(true);
        methods = await Context.Api.GetPaymentMethodsAsync(includeInactive: true, ct: cancellationToken).ConfigureAwait(true);
    }

    private void Render()
    {
        var language = Context.Language;
        var entries = Entries;
        ListTitle.Text = (tab switch
        {
            ListTab.Allowances => ListsText.TitleAllowances,
            ListTab.Deductions => ListsText.TitleDeductions,
            ListTab.LeaveTypes => ListsText.TitleLeaveTypes,
            _ => ListsText.TitlePaymentMethods,
        }).For(language);
        HelpText.Text = (tab switch
        {
            ListTab.Allowances => ListsText.HelpAllowances,
            ListTab.Deductions => ListsText.HelpDeductions,
            ListTab.LeaveTypes => ListsText.HelpLeaveTypes,
            _ => ListsText.HelpPaymentMethods,
        }).For(language);
        CountText.Text = BidiText.FixNumbers(ListsLogic.CountText(entries, language), language);
        ListPanel.Children.Clear();
        foreach (var entry in entries)
        {
            ListPanel.Children.Add(Row(entry, language));
        }

        EmptyText.Visibility = entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>One row: the name with its marks, the other language's name, Rename and Switch off / on.</summary>
    private Border Row(ListEntry entry, AppLanguage language)
    {
        var rename = new Button { Content = ExpensesText.Rename.For(language) };
        rename.SetResourceReference(StyleProperty, "Button.Ghost");
        rename.Click += async (_, _) => await RunAsync(() => EditAsync(entry)).ConfigureAwait(true);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        buttons.Children.Add(rename);
        if (entry.CanDeactivate)
        {
            var toggle = new Button { Content = (entry.IsActive ? ExpensesText.Deactivate : ExpensesText.Activate).For(language), Margin = new Thickness(6, 0, 0, 0) };
            toggle.SetResourceReference(StyleProperty, "Button.Ghost");
            toggle.Click += async (_, _) => await RunAsync(() => ToggleAsync(entry)).ConfigureAwait(true);
            buttons.Children.Add(toggle);
        }

        DockPanel.SetDock(buttons, Dock.Right);

        var name = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 4), TextWrapping = TextWrapping.Wrap };
        name.SetResourceReference(StyleProperty, "Text.Strong");
        name.FontSize = 15;
        BidiText.SetText(name, ListsLogic.Name(entry, language));
        var title = new WrapPanel();
        title.Children.Add(name);
        if (entry.IsBuiltIn)
        {
            title.Children.Add(Pill(ListsText.BuiltIn, PillTone.Info, language));
        }

        if (entry.Paid is { } paid)
        {
            title.Children.Add(Pill(paid ? ListsText.Paid : ListsText.Unpaid, paid ? PillTone.Good : PillTone.Warning, language));
        }

        if (entry.FromAnnualBalance == true)
        {
            title.Children.Add(Pill(ListsText.FromBalance, PillTone.Neutral, language));
        }

        if (!entry.IsActive)
        {
            title.Children.Add(Pill(ListsText.Off, PillTone.Neutral, language));
        }
        else if (!entry.CanDeactivate)
        {
            title.Children.Add(Pill(ListsText.AlwaysOn, PillTone.Good, language));
        }

        var other = new TextBlock { TextWrapping = TextWrapping.Wrap };
        other.SetResourceReference(StyleProperty, "Text.Caption");
        BidiText.SetText(other, ListsLogic.OtherName(entry, language));

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(title);
        text.Children.Add(other);

        var line = new DockPanel();
        line.Children.Add(buttons);
        line.Children.Add(text);
        var border = new Border { Child = line, Padding = new Thickness(14, 8, 8, 8), Margin = new Thickness(0, 0, 0, 8), Opacity = entry.IsActive ? 1 : 0.8 };
        border.SetResourceReference(StyleProperty, "Card.Inset");
        return border;
    }

    private static StatusPill Pill(LocalText text, PillTone tone, AppLanguage language) =>
        new() { Text = text.For(language), Tone = tone, Margin = new Thickness(0, 0, 6, 4), VerticalAlignment = VerticalAlignment.Center };

    /// <summary>Adds (<paramref name="entry"/> null) or renames a row of the current list.</summary>
    private async Task EditAsync(ListEntry? entry, bool fill = false)
    {
        var language = Context.Language;
        var shown = tab;
        var next = ListsLogic.NextSortOrder(Entries);
        var en = Forms.Text(ExpensesText.NameEn, entry?.NameEn, leftToRight: true, maxLength: 64);
        var ar = Forms.Text(ExpensesText.NameAr, entry?.NameAr, maxLength: 64);
        ar.Box.FlowDirection = FlowDirection.RightToLeft;
        var paid = Forms.Check(ListsText.PaidLabel, entry?.Paid ?? true);
        var fromBalance = Forms.Check(ListsText.FromBalanceLabel, entry?.FromAnnualBalance ?? false);
        var builtInLeave = shown == ListTab.LeaveTypes && entry is { IsBuiltIn: true };
        paid.IsEnabled = !builtInLeave;
        fromBalance.IsEnabled = !builtInLeave;
        if (fill)
        {
            en.Box.Text = "Marriage leave";
            ar.Box.Text = "إجازة زواج";
            paid.IsChecked = true;
            fromBalance.IsChecked = false;
        }

        var parts = new List<UIElement> { en.Field, ar.Field };
        if (shown == ListTab.LeaveTypes)
        {
            parts.Add(paid);
            parts.Add(fromBalance);
            if (builtInLeave)
            {
                parts.Add(Forms.Note(ListsText.BuiltInFlagsNote.For(language)));
            }
        }

        var title = entry is not null ? ListsText.EditTitle : shown switch
        {
            ListTab.Allowances => ListsText.NewAllowance,
            ListTab.Deductions => ListsText.NewDeduction,
            ListTab.LeaveTypes => ListsText.NewLeaveType,
            _ => ListsText.NewPaymentMethod,
        };
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = title,
            Content = Forms.Stack([.. parts]),
            PrimaryText = CommonText.Save,
            OnPrimary = async () =>
            {
                var names = ListsLogic.Names(en.Box.Text, ar.Box.Text);
                en.Field.Error = names.EnError?.For(language);
                ar.Field.Error = names.ArError?.For(language);
                if (names.En is not { } nameEn || names.Ar is not { } nameAr)
                {
                    return false;
                }

                return await SaveAsync(shown, entry, nameEn, nameAr, paid.IsChecked == true, fromBalance.IsChecked == true, next, null).ConfigureAwait(true);
            },
        }).ConfigureAwait(true);
    }

    private Task<bool> ToggleAsync(ListEntry entry) =>
        SaveAsync(tab, entry, entry.NameEn, entry.NameAr, entry.Paid ?? true, entry.FromAnnualBalance ?? false, entry.SortOrder, !entry.IsActive);

    /// <summary>Creates or updates a row of a list, reloads the lists and shows them. True when saved.</summary>
    private async Task<bool> SaveAsync(
        ListTab shown, ListEntry? entry, string nameEn, string nameAr, bool paid, bool fromBalance, int nextSortOrder, bool? isActive)
    {
        try
        {
            switch (shown)
            {
                case ListTab.Allowances or ListTab.Deductions:
                {
                    var request = ListsLogic.PayItemType(shown, nameEn, nameAr, entry, nextSortOrder, isActive);
                    _ = entry is null
                        ? await Context.Api.CreatePayItemTypeAsync(request).ConfigureAwait(true)
                        : await Context.Api.UpdatePayItemTypeAsync(entry.Id, request).ConfigureAwait(true);
                    break;
                }

                case ListTab.LeaveTypes:
                {
                    var request = ListsLogic.LeaveType(nameEn, nameAr, paid, fromBalance, entry, nextSortOrder, isActive);
                    _ = entry is null
                        ? await Context.Api.CreateLeaveTypeAsync(request).ConfigureAwait(true)
                        : await Context.Api.UpdateLeaveTypeAsync(entry.Id, request).ConfigureAwait(true);
                    break;
                }

                default:
                {
                    var request = ListsLogic.PaymentMethod(nameEn, nameAr, entry, nextSortOrder, isActive);
                    _ = entry is null
                        ? await Context.Api.CreatePaymentMethodAsync(request).ConfigureAwait(true)
                        : await Context.Api.UpdatePaymentMethodAsync(entry.Id, request).ConfigureAwait(true);
                    break;
                }
            }

            await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        }
        catch (GymApiException ex)
        {
            Context.Ui.Toast(H2Errors.Describe(ex, Context.Language), ToastKind.Error);
            return false;
        }

        Context.Ui.Toast(AdminText.Saved);
        Render();
        return true;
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

    private void OnTabChecked(object sender, RoutedEventArgs e)
    {
        if (updating || !IsLoaded)
        {
            return;
        }

        tab = sender switch
        {
            _ when ReferenceEquals(sender, DeductionsTab) => ListTab.Deductions,
            _ when ReferenceEquals(sender, LeaveTab) => ListTab.LeaveTypes,
            _ when ReferenceEquals(sender, MethodsTab) => ListTab.PaymentMethods,
            _ => ListTab.Allowances,
        };
        Render();
    }

    private async void OnAddClick(object sender, RoutedEventArgs e) => await RunAsync(() => EditAsync(null)).ConfigureAwait(true);
}
