using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

/// <summary>The H2 strings of the Expenses page: the payment method.</summary>
public static class ExpensesH2Text
{
    public static LocalText Method { get; } = new("Paid by", "طريقة الدفع");

    public static LocalText DateAndMethod { get; } = new("{0} · {1}", "{0} · {1}");
}

/// <summary>
/// Finance > Expenses (H1): list with period and category filters, totals per category, add / edit / delete, categories.
/// H2: how each expense was paid (the payment methods of Lists; none means cash).
/// </summary>
public partial class ExpensesPage : PageView
{
    private IReadOnlyList<PaymentMethodDto> methods = [];
    private ExpensePreset preset = ExpensePreset.ThisMonth;
    private int? categoryId;
    private IReadOnlyList<ExpenseCategoryDto> categories = [];
    private IReadOnlyList<ExpenseDto> expenses = [];
    private bool updating;
    private int version;

    public ExpensesPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
        updating = true;
        ThisMonthButton.IsChecked = true;
        updating = false;
    }

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        categories = await Context.Api.GetExpenseCategoriesAsync(includeInactive: true, ct: cancellationToken).ConfigureAwait(true);
        methods = await Context.Api.GetPaymentMethodsAsync(includeInactive: true, ct: cancellationToken).ConfigureAwait(true);
        FillCategories();
        if (preset != ExpensePreset.Custom)
        {
            SetDates(ExpenseTotals.Period(preset, FinanceUi.Today));
        }

        await LoadAsync(cancellationToken).ConfigureAwait(true);
    }

    public override void OnLanguageChanged()
    {
        FillCategories();
        Render();
    }

    /// <summary>Smoke screenshots: last month's raw materials.</summary>
    internal async Task ShowFilteredForSmokeAsync()
    {
        updating = true;
        LastMonthButton.IsChecked = true;
        preset = ExpensePreset.LastMonth;
        categoryId = categories.FirstOrDefault(c => c.Code == ExpenseCategoryCodes.RawMaterials)?.Id;
        FillCategories();
        SetDates(ExpenseTotals.Period(preset, FinanceUi.Today));
        updating = false;
        await LoadAsync(CancellationToken.None).ConfigureAwait(true);
    }

    /// <summary>Smoke screenshots: the add form, filled in (in the input currency).</summary>
    internal void AddForSmoke() => _ = EditAsync(null, fill: true);

    /// <summary>Smoke screenshots (H2): the add form, filled in, paid by card.</summary>
    internal void AddWithMethodForSmoke() => _ = EditAsync(null, fill: true, method: methods.FirstOrDefault(m => m.Code == PaymentMethodCodes.Card)?.Id);

    /// <summary>Smoke screenshots: this month, every category, and the add form filled in (prices in pounds after the switch).</summary>
    internal async Task AddAfterResetForSmokeAsync()
    {
        updating = true;
        ThisMonthButton.IsChecked = true;
        preset = ExpensePreset.ThisMonth;
        categoryId = null;
        FillCategories();
        SetDates(ExpenseTotals.Period(preset, FinanceUi.Today));
        updating = false;
        await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        AddForSmoke();
    }

    /// <summary>Smoke screenshots: the categories.</summary>
    internal void CategoriesForSmoke() => _ = CategoriesAsync();

    private (DateOnly From, DateOnly To) SelectedRange() => (
        FinanceUi.SelectedDay(FromPicker) ?? FinanceUi.Today,
        FinanceUi.SelectedDay(ToPicker) ?? FinanceUi.Today);

    private void SetDates((DateOnly From, DateOnly To) range)
    {
        var was = updating;
        updating = true;
        FromPicker.SelectedDate = range.From.ToDateTime(TimeOnly.MinValue);
        ToPicker.SelectedDate = range.To.ToDateTime(TimeOnly.MinValue);
        updating = was;
    }

    private void FillCategories()
    {
        var language = Context.Language;
        var was = updating;
        updating = true;
        var choices = new List<Choice> { new(null, ExpensesText.AllCategories.For(language)) };
        choices.AddRange(categories.Select(c => new Choice(c.Id, c.IsActive
            ? ExpenseTotals.CategoryName(c, language)
            : FinanceText.MonthWithStatus.Format(language, ExpenseTotals.CategoryName(c, language), AdminText.Inactive.For(language)))));
        CategoryBox.ItemsSource = choices;
        CategoryBox.SelectedItem = choices.FirstOrDefault(c => Equals(c.Value, categoryId)) ?? choices[0];
        updating = was;
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var (from, to) = SelectedRange();
        var valid = ReportPeriod.IsValid(from, to);
        RangeErrorText.Visibility = valid ? Visibility.Collapsed : Visibility.Visible;
        if (!valid)
        {
            return;
        }

        var mine = ++version;
        var result = await Context.Api.GetExpensesAsync(from, to, categoryId, cancellationToken).ConfigureAwait(true);
        if (mine != version)
        {
            return; // a newer request is on its way
        }

        expenses = result;
        Render();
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
            Context.Ui.ShowError(ex);
        }
    }

    private void Render()
    {
        var language = Context.Language;
        var (from, to) = SelectedRange();
        RangeText.Text = ReportTables.RangeText(from, to, language);
        CountText.Text = ExpenseTotals.CountText(expenses.Count, language);
        var rows = expenses.Select(x => new ExpenseRow(
                x,
                ListsLogic.MethodOf(methods, x.PaymentMethodId) is { } paidBy
                    ? ExpensesH2Text.DateAndMethod.Format(language, DateText.ShortDate(x.Date, language), HrFormat.Name(paidBy.NameEn, paidBy.NameAr, language))
                    : DateText.ShortDate(x.Date, language),
                ExpenseTotals.CategoryName(x, language),
                Money.Format(x.Currency, x.Amount, language),
                x.Note ?? "",
                string.IsNullOrEmpty(x.Note) ? null : x.Note,
                x.IsFromPayroll ? Visibility.Collapsed : Visibility.Visible,
                x.IsFromPayroll ? Visibility.Visible : Visibility.Collapsed))
            .ToList();
        ExpensesGrid.ItemsSource = rows;
        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        var preferred = ExchangeRates.Current.InputCurrency;
        var total = ExpenseTotals.Total(expenses);
        CategoryTotals.ItemsSource = ExpenseTotals.ByCategory(expenses, categories)
            .Select(t => new CategoryRow(
                t.Name(language),
                ExpenseTotals.CountText(t.Count, language),
                t.Total.Format(language, preferred),
                new GridLength(t.Share, GridUnitType.Star),
                new GridLength(Math.Max(0d, 1d - t.Share), GridUnitType.Star)))
            .ToList();
        GrandTotal.Text = total.Format(language, preferred);
        MixedText.Visibility = total.IsMixed ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Adds (<paramref name="expense"/> null) or edits an expense: day, category, amount in the input currency, note.</summary>
    private async Task EditAsync(ExpenseDto? expense, bool fill = false, int? method = null)
    {
        var language = Context.Language;
        var currency = ExchangeRates.Current.InputCurrency;
        var active = categories.Where(c => c.IsActive || c.Id == expense?.CategoryId).ToList();
        var defaultCategory = expense?.CategoryId
            ?? categoryId
            ?? active.FirstOrDefault(c => fill ? c.Code == ExpenseCategoryCodes.Maintenance : !c.IsSalaries)?.Id
            ?? active.FirstOrDefault()?.Id;
        var category = Forms.Pick(ExpensesText.Category, active.Select(c => new Choice(c.Id, ExpenseTotals.CategoryName(c, language))), defaultCategory);
        var date = Forms.Date(AdminText.Date, expense?.Date ?? FinanceUi.Today);
        var amount = AmountInput.Create(value: expense is not null && expense.Currency == currency ? expense.Amount : null);
        var note = Forms.Text(FinanceText.NoteOptional, expense?.Note, maxLength: 300);

        // H2: how it was paid (cash when none was picked).
        var paidBy = Forms.Pick(
            ExpensesH2Text.Method,
            ListsLogic.PickerMethods(methods, expense?.PaymentMethodId).Select(m => new Choice(m.Id, HrFormat.Name(m.NameEn, m.NameAr, language))),
            method ?? expense?.PaymentMethodId ?? ListsLogic.MethodOf(methods, null)?.Id);
        if (fill)
        {
            amount.Box.Text = currency == Currency.Syp ? "450000" : "45";
            note.Box.Text = language == AppLanguage.Arabic ? "تصليح باب غرفة الملابس" : "Locker room door repair";
        }

        var parts = new List<UIElement> { Forms.Columns(category.Field, date.Field), Forms.Columns(amount.Field, paidBy.Field), note.Field };
        if (expense is not null && expense.Currency != currency)
        {
            parts.Insert(1, FinanceUi.Caption(Money.Format(expense.Currency, expense.Amount, language), "Brush.Warning"));
        }

        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = expense is null ? ExpensesText.Add : ExpensesText.Edit,
            Content = Forms.Stack(parts.ToArray()),
            PrimaryText = CommonText.Save,
            OnPrimary = async () =>
            {
                var result = FinanceForms.Expense(
                    FinanceUi.SelectedId(category.Box), FinanceUi.SelectedDay(date.Box), amount.Box.Text, note.Box.Text, currency, FinanceUi.SelectedId(paidBy.Box));
                category.Field.Error = result.CategoryError?.For(language);
                date.Field.Error = result.DateError?.For(language);
                amount.Field.Error = result.AmountError?.For(language);
                if (result.Request is not { } request)
                {
                    return false;
                }

                try
                {
                    _ = expense is null
                        ? await Context.Api.CreateExpenseAsync(request).ConfigureAwait(true)
                        : await Context.Api.UpdateExpenseAsync(expense.Id, request).ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    Context.Ui.Toast(H2Errors.Describe(ex, language), ToastKind.Error);
                    return false;
                }

                Context.Ui.Toast(AdminText.Saved);
                await ReloadAsync().ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    private async Task DeleteAsync(ExpenseDto expense)
    {
        var language = Context.Language;
        var confirmed = await Context.Ui.ConfirmAsync(
            ExpensesText.DeleteTitle,
            FinanceUi.Both(l => ExpensesText.DeleteMessage.Format(
                l, ExpenseTotals.CategoryName(expense, l), Money.Format(expense.Currency, expense.Amount, l), DateText.ShortDate(expense.Date, l))),
            CommonText.Delete,
            danger: true).ConfigureAwait(true);
        if (!confirmed)
        {
            return;
        }

        try
        {
            await Context.Api.DeleteExpenseAsync(expense.Id).ConfigureAwait(true);
            Context.Ui.Toast(FinanceText.Deleted);
        }
        catch (GymApiException ex)
        {
            Context.Ui.Toast(FinanceForms.Describe(ex, language), ToastKind.Error);
        }

        await ReloadAsync().ConfigureAwait(true);
    }

    /// <summary>The categories: list, add, rename, deactivate / activate. Salaries is filled by the payroll.</summary>
    private async Task CategoriesAsync()
    {
        var language = Context.Language;
        var list = new StackPanel();

        void Fill()
        {
            list.Children.Clear();
            foreach (var category in categories)
            {
                list.Children.Add(CategoryLine(category, language, Fill));
            }
        }

        Fill();
        var add = new Button { Content = ExpensesText.AddCategory.For(language), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0) };
        add.SetResourceReference(StyleProperty, "Button.Secondary");
        ThemeAssist.SetIcon(add, UiIcons.Plus);
        add.Click += async (_, _) =>
        {
            if (await RenameAsync(null).ConfigureAwait(true))
            {
                Fill();
            }
        };

        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = ExpensesText.CategoriesTitle,
            Message = ExpensesText.CategoriesMessage,
            Content = Forms.Stack(list, add),
            PrimaryText = CommonText.Close,
            SecondaryText = null,
            Width = 600,
        }).ConfigureAwait(true);
        FillCategories();
        await ReloadAsync().ConfigureAwait(true);
    }

    /// <summary>One category in the dialog: names, status, Rename and Deactivate / Activate.</summary>
    private Border CategoryLine(ExpenseCategoryDto category, AppLanguage language, Action refresh)
    {
        var rename = new Button { Content = ExpensesText.Rename.For(language) };
        rename.SetResourceReference(StyleProperty, "Button.Ghost");
        rename.Click += async (_, _) =>
        {
            if (await RenameAsync(category).ConfigureAwait(true))
            {
                refresh();
            }
        };
        var toggle = new Button { Content = (category.IsActive ? ExpensesText.Deactivate : ExpensesText.Activate).For(language), Margin = new Thickness(6, 0, 0, 0) };
        toggle.SetResourceReference(StyleProperty, "Button.Ghost");
        toggle.Click += async (_, _) =>
        {
            if (await SaveCategoryAsync(category.Id, FinanceForms.Toggle(category)).ConfigureAwait(true))
            {
                refresh();
            }
        };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        buttons.Children.Add(rename);
        buttons.Children.Add(toggle);
        DockPanel.SetDock(buttons, Dock.Right);

        var name = new TextBlock { Text = ExpenseTotals.CategoryName(category, language), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        name.SetResourceReference(StyleProperty, "Text.Strong");
        var pill = new StatusPill
        {
            Tone = category.IsActive ? PillTone.Good : PillTone.Neutral,
            Text = (category.IsActive ? AdminText.Active : AdminText.Inactive).For(language),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var title = new WrapPanel();
        title.Children.Add(name);
        title.Children.Add(pill);
        var other = language == AppLanguage.Arabic ? category.NameEn : category.NameAr;
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(title);
        text.Children.Add(FinanceUi.Caption(category.IsSalaries ? $"{other} · {ExpensesText.Automatic.For(language)}" : other));

        var line = new DockPanel();
        line.Children.Add(buttons);
        line.Children.Add(text);
        var border = new Border { Child = line, Padding = new Thickness(12, 8, 8, 8), Margin = new Thickness(0, 0, 0, 8) };
        border.SetResourceReference(StyleProperty, "Card.Inset");
        return border;
    }

    /// <summary>Adds (<paramref name="category"/> null) or renames a category. True when saved.</summary>
    private async Task<bool> RenameAsync(ExpenseCategoryDto? category)
    {
        var language = Context.Language;
        var en = Forms.Text(ExpensesText.NameEn, category?.NameEn, leftToRight: true, maxLength: 60);
        var ar = Forms.Text(ExpensesText.NameAr, category?.NameAr, maxLength: 60);
        ar.Box.FlowDirection = FlowDirection.RightToLeft;
        var saved = false;
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = category is null ? ExpensesText.NewCategoryTitle : ExpensesText.RenameTitle,
            Content = Forms.Stack(en.Field, ar.Field),
            PrimaryText = CommonText.Save,
            OnPrimary = async () =>
            {
                var result = FinanceForms.Category(en.Box.Text, ar.Box.Text, category, ExpenseTotals.NextSortOrder(categories));
                en.Field.Error = result.EnglishError?.For(language);
                ar.Field.Error = result.ArabicError?.For(language);
                if (result.Request is not { } request)
                {
                    return false;
                }

                saved = await SaveCategoryAsync(category?.Id, request).ConfigureAwait(true);
                return saved;
            },
        }).ConfigureAwait(true);
        return saved;
    }

    /// <summary>Creates (<paramref name="id"/> null) or updates a category and reloads the list. True when saved.</summary>
    private async Task<bool> SaveCategoryAsync(int? id, SaveExpenseCategoryRequest request)
    {
        try
        {
            _ = id is { } existing
                ? await Context.Api.UpdateExpenseCategoryAsync(existing, request).ConfigureAwait(true)
                : await Context.Api.CreateExpenseCategoryAsync(request).ConfigureAwait(true);
            categories = await Context.Api.GetExpenseCategoriesAsync(includeInactive: true).ConfigureAwait(true);
        }
        catch (GymApiException ex)
        {
            Context.Ui.Toast(FinanceForms.Describe(ex, Context.Language), ToastKind.Error);
            return false;
        }

        Context.Ui.Toast(AdminText.Saved);
        return true;
    }

    private async void OnPresetChecked(object sender, RoutedEventArgs e)
    {
        if (updating)
        {
            return;
        }

        preset = sender switch
        {
            _ when ReferenceEquals(sender, LastMonthButton) => ExpensePreset.LastMonth,
            _ when ReferenceEquals(sender, ThreeMonthsButton) => ExpensePreset.LastThreeMonths,
            _ when ReferenceEquals(sender, CustomButton) => ExpensePreset.Custom,
            _ => ExpensePreset.ThisMonth,
        };
        if (preset != ExpensePreset.Custom)
        {
            SetDates(ExpenseTotals.Period(preset, FinanceUi.Today));
        }

        await ReloadAsync().ConfigureAwait(true);
    }

    private async void OnDateChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (updating)
        {
            return;
        }

        if (preset != ExpensePreset.Custom)
        {
            preset = ExpensePreset.Custom;
            updating = true;
            CustomButton.IsChecked = true;
            updating = false;
        }

        await ReloadAsync().ConfigureAwait(true);
    }

    private async void OnCategoryChanged(object sender, SelectionChangedEventArgs e)
    {
        if (updating || CategoryBox.SelectedItem is not Choice choice)
        {
            return;
        }

        categoryId = choice.Value as int?;
        await ReloadAsync().ConfigureAwait(true);
    }

    private async void OnAddClick(object sender, RoutedEventArgs e) => await EditAsync(null).ConfigureAwait(true);

    private async void OnCategoriesClick(object sender, RoutedEventArgs e) => await CategoriesAsync().ConfigureAwait(true);

    private async void OnEditClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ExpenseRow row } && !row.Expense.IsFromPayroll)
        {
            await EditAsync(row.Expense).ConfigureAwait(true);
        }
    }

    private async void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ExpenseRow row } && !row.Expense.IsFromPayroll)
        {
            await DeleteAsync(row.Expense).ConfigureAwait(true);
        }
    }

    private async void OnGridDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ExpensesGrid.SelectedItem is ExpenseRow row && !row.Expense.IsFromPayroll)
        {
            await EditAsync(row.Expense).ConfigureAwait(true);
        }
    }

    /// <summary>A row of the expenses list.</summary>
    public sealed record ExpenseRow(
        ExpenseDto Expense,
        string Date,
        string Category,
        string Amount,
        string Note,
        string? NoteTip,
        Visibility ButtonsVisibility,
        Visibility PayrollVisibility);

    /// <summary>A category total with its share bar.</summary>
    public sealed record CategoryRow(string Name, string Count, string Amount, GridLength Share, GridLength Rest);
}
