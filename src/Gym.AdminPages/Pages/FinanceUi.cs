using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

/// <summary>Line icons of the finance pages (24 x 24 grid, 1.8 stroke, like <see cref="UiIcons"/>).</summary>
public static class FinanceIcons
{
    /// <summary>Payroll: a wallet.</summary>
    public static Geometry Wallet { get; } = Make("M4,7.5 H18.5 A1.5,1.5 0 0 1 20,9 V18.5 A1.5,1.5 0 0 1 18.5,20 H5.5 A1.5,1.5 0 0 1 4,18.5 Z M4,7.5 L15,4 V7.5 M15.5,13.75 h4.5");

    /// <summary>Bonuses and deductions: plus and minus.</summary>
    public static Geometry PlusMinus { get; } = Make("M7,4 v6 M4,7 h6 M14,17 h6 M18.5,5.5 L5.5,18.5");

    /// <summary>Profit: a rising line.</summary>
    public static Geometry TrendUp { get; } = Make("M3,17 L9,11 L13,15 L21,7 M15,7 h6 v6");

    private static Geometry Make(string pathData)
    {
        var geometry = Geometry.Parse(pathData);
        geometry.Freeze();
        return geometry;
    }
}

/// <summary>
/// Opens another sidebar page from a page (e.g. a payroll notice opens the HR page that fixes it). The shell has no
/// navigation call for pages, so this checks the page's sidebar entry, exactly like a click on it.
/// </summary>
internal static class ShellNavigation
{
    /// <summary>The first of <paramref name="ids"/> the app has as a sidebar page, or null.</summary>
    public static ShellPage? Find(PageContext context, IEnumerable<string> ids) =>
        ids.Select(id => context.App.Pages.FirstOrDefault(p => p.Id == id)).FirstOrDefault(p => p is not null);

    /// <summary>Shows <paramref name="page"/>, closing any dialog first. False when the sidebar entry was not found.</summary>
    public static bool Go(FrameworkElement from, PageContext context, ShellPage page)
    {
        var shell = Ancestor<AppShell>(from);
        var index = -1;
        for (var i = 0; i < context.App.Pages.Count; i++)
        {
            if (ReferenceEquals(context.App.Pages[i], page))
            {
                index = i;
            }
        }

        if (shell is null || index < 0 || shell.FindName("NavList") is not ItemsControl nav
            || nav.ItemContainerGenerator.ContainerFromIndex(index) is not DependencyObject container
            || Descendant<ToggleButton>(container) is not { } entry)
        {
            return false;
        }

        (context.Ui as OverlayHost)?.CloseAll();
        entry.IsChecked = true;
        return true;
    }

    private static T? Ancestor<T>(DependencyObject? element)
        where T : DependencyObject
    {
        while (element is not null)
        {
            if (element is T found)
            {
                return found;
            }

            element = element is Visual ? VisualTreeHelper.GetParent(element) ?? LogicalTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
        }

        return null;
    }

    private static T? Descendant<T>(DependencyObject element)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
        {
            var child = VisualTreeHelper.GetChild(element, i);
            if (child is T found)
            {
                return found;
            }

            if (Descendant<T>(child) is { } deeper)
            {
                return deeper;
            }
        }

        return null;
    }
}

/// <summary>
/// An amount in the input currency for the finance dialogs: dollars with the pounds at the day's rate under the field
/// while typing (the input-currency pattern of the other pages), or whole pounds only.
/// </summary>
internal sealed class AmountInput
{
    private AmountInput(FormField field, TextBox box, Currency currency)
    {
        Field = field;
        Box = box;
        Currency = currency;
    }

    public FormField Field { get; }

    public TextBox Box { get; }

    public Currency Currency { get; }

    public static AmountInput Create(LocalText? label = null, decimal? value = null)
    {
        var currency = ExchangeRates.Current.InputCurrency;
        var (field, box) = Forms.Text(
            label ?? FinanceText.AmountLabel(currency), value is { } v ? Money.FormatAmount(currency, v).Replace(",", "", StringComparison.Ordinal) : null,
            leftToRight: true, maxLength: 18);
        var input = new AmountInput(field, box, currency);
        box.TextChanged += (_, _) => input.ShowEquivalent();
        input.ShowEquivalent();
        return input;
    }

    /// <summary>The amount (above 0), or null with the error shown under the field.</summary>
    public decimal? Read(AppLanguage language)
    {
        var (value, error) = FinanceForms.PositiveAmount(Box.Text, Currency);
        Field.Error = error?.For(language);
        return value;
    }

    private void ShowEquivalent()
    {
        var language = UiLanguage.Current;
        Field.Hint = Currency == Currency.Usd && Money.Parse(Box.Text) is { } usd && usd > 0m && ExchangeRates.Current.ToSyp(usd) is { } syp
            ? FinanceText.SypEquivalent.Format(language, Money.FormatSyp(syp, language))
            : null;
    }
}

/// <summary>Small pieces the finance pages share.</summary>
internal static class FinanceUi
{
    /// <summary>The staff to pick in a form: the active ones by name (and the current one even when inactive).</summary>
    public static IReadOnlyList<Choice> StaffChoices(IEnumerable<Gym.Contracts.EmployeeDto> employees, int? current = null) =>
        employees
            .Where(e => e.Staff.IsActive || e.Staff.Id == current)
            .OrderBy(e => e.Staff.FullName, StringComparer.CurrentCulture)
            .Select(e => new Choice(e.Staff.Id, e.Staff.FullName))
            .ToList();

    /// <summary>A short caption text block (wrapping).</summary>
    public static TextBlock Caption(string text, string? brushKey = null)
    {
        var block = Forms.Note(text);
        if (brushKey is not null)
        {
            block.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        }

        return block;
    }

    /// <summary>A two-button segmented toggle like the EN / عربي switch; returns the panel and the two buttons.</summary>
    public static (Border Segment, RadioButton First, RadioButton Second) Segment(string group, LocalText first, LocalText second, bool firstChecked)
    {
        RadioButton Make(LocalText text, bool on)
        {
            var button = new RadioButton { GroupName = group, Content = text.Current, IsChecked = on, MinWidth = 110 };
            button.SetResourceReference(FrameworkElement.StyleProperty, "Lang.Toggle");
            return button;
        }

        var a = Make(first, firstChecked);
        var b = Make(second, !firstChecked);
        b.Margin = new Thickness(4, 0, 0, 0);
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(a);
        panel.Children.Add(b);
        var border = new Border
        {
            Child = panel,
            Padding = new Thickness(4),
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        border.SetResourceReference(Border.BackgroundProperty, "Brush.Panel");
        border.SetResourceReference(Border.BorderBrushProperty, "Brush.Line");
        return (border, a, b);
    }

    /// <summary>A labelled block (label above the content), like a form field without an input.</summary>
    public static FormField Labelled(LocalText label, UIElement content) => Forms.Field(label, content, null);

    /// <summary>A text made in both languages (a dialog title or message with values in it).</summary>
    public static LocalText Both(Func<AppLanguage, string> make) => new(make(AppLanguage.English), make(AppLanguage.Arabic));

    /// <summary>The id of the selected <see cref="Choice"/>, or null.</summary>
    public static int? SelectedId(ComboBox box) => box.SelectedItem is Choice { Value: int id } ? id : null;

    /// <summary>The picked day of a date picker, or null.</summary>
    public static DateOnly? SelectedDay(DatePicker picker) => picker.SelectedDate is { } date ? DateOnly.FromDateTime(date) : null;

    /// <summary>The local day (the server's days are local days too).</summary>
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);
}
