using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Gym.Admin.Logic;
using Gym.Contracts;
using Gym.UI;
using Gym.UI.Shell;
using LiveChartsCore;
using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.WPF;
using SkiaSharp;

namespace Gym.Admin.Pages;

/// <summary>Finance > Profit (H1): revenue − expenses = profit for a period, by month (chart) and by category; CSV and Print.</summary>
public partial class ProfitPage : PageView
{
    private readonly CartesianChart chart;
    private ProfitPreset preset = ProfitPreset.LastSixMonths;
    private ProfitReportDto? report;
    private ReportDocument? document;
    private bool updating;
    private int version;

    public ProfitPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
        chart = new CartesianChart
        {
            AnimationsSpeed = TimeSpan.Zero,
            EasingFunction = null,
            LegendPosition = LegendPosition.Hidden,
            TooltipPosition = TooltipPosition.Hidden,
            FlowDirection = FlowDirection.LeftToRight,
        };
        chart.SetResourceReference(Control.BackgroundProperty, "Brush.Panel");
        ChartHost.Child = chart;
        updating = true;
        SixMonthsButton.IsChecked = true;
        updating = false;
    }

    public override Task OnShownAsync(CancellationToken cancellationToken)
    {
        if (preset != ProfitPreset.Custom)
        {
            SetDates(ProfitTables.Period(preset, FinanceUi.Today));
        }

        return LoadAsync(cancellationToken);
    }

    public override void OnLanguageChanged() => Render();

    public override void OnThemeChanged() => ShowChart();

    /// <summary>Smoke screenshots: this year.</summary>
    internal async Task ShowYearForSmokeAsync()
    {
        updating = true;
        YearButton.IsChecked = true;
        preset = ProfitPreset.ThisYear;
        SetDates(ProfitTables.Period(preset, FinanceUi.Today));
        updating = false;
        await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        await ChartDrawnForSmokeAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// Smoke screenshots: the chart redraws on its own throttled timer after new data, so a screenshot taken at once may
    /// show it empty; wait a moment for it.
    /// </summary>
    internal static Task ChartDrawnForSmokeAsync() => Task.Delay(TimeSpan.FromMilliseconds(600));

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
        var result = await Context.Api.GetProfitReportAsync(from, to, cancellationToken).ConfigureAwait(true);
        if (mine != version)
        {
            return; // a newer request is on its way
        }

        report = result;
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
        if (report is not { } r)
        {
            return;
        }

        var language = Context.Language;
        document = ProfitTables.Build(r, language);
        RangeText.Text = document.Range;
        RevenueText.Text = Money.Format(r.Currency, r.Revenue, language);
        ExpensesValue.Text = Money.Format(r.Currency, r.Expenses, language);
        ProfitValue.Text = Money.Format(r.Currency, r.Profit, language);
        ProfitLabel.Text = ProfitTables.ProfitLabel(r.Profit).For(language);
        var good = r.Profit >= 0m;
        ProfitIcon.Data = good ? FinanceIcons.TrendUp : UiIcons.Alert;
        ProfitIcon.SetResourceReference(Gym.UI.Controls.Icon.ForegroundProperty, good ? "Brush.Good" : "Brush.Bad");
        ProfitValue.SetResourceReference(TextBlock.ForegroundProperty, good ? "Brush.Good" : "Brush.Bad");
        ProfitCard.SetResourceReference(Border.BorderBrushProperty, good ? "Brush.GoodLine" : "Brush.BadLine");

        BreakdownPanel.Children.Clear();
        Line(ProfitText.Subscriptions.For(language), Money.Format(r.Currency, r.Subscriptions, language), LineKind.Item);
        Line(ProfitText.PrivateTraining.For(language), Money.Format(r.Currency, r.PrivateTraining, language), LineKind.Item);
        Line(ProfitText.Cafeteria.For(language), Money.Format(r.Currency, r.Cafeteria, language), LineKind.Item);
        Line(ProfitText.TotalRevenue.For(language), Money.Format(r.Currency, r.Revenue, language), LineKind.Total);
        Divider();
        if (r.ExpensesByCategory.Count == 0)
        {
            Line(ProfitText.NoExpenses.For(language), "", LineKind.Item);
        }

        foreach (var category in r.ExpensesByCategory)
        {
            Line(
                language == AppLanguage.Arabic ? category.NameAr : category.NameEn,
                "− " + Money.Format(r.Currency, category.Total, language),
                LineKind.Item);
        }

        Line(ProfitText.TotalExpenses.For(language), "− " + Money.Format(r.Currency, r.Expenses, language), LineKind.Total);
        Divider();
        Line(ProfitTables.ProfitLabel(r.Profit).For(language), Money.Format(r.Currency, r.Profit, language), good ? LineKind.Profit : LineKind.Loss);
        ShowChart();
    }

    private enum LineKind
    {
        Item,
        Total,
        Profit,
        Loss,
    }

    private void Line(string label, string amount, LineKind kind)
    {
        var name = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        name.SetResourceReference(StyleProperty, kind == LineKind.Item ? "Text.Body" : "Text.Strong");
        name.FontSize = kind is LineKind.Profit or LineKind.Loss ? 16 : 14;
        var value = new TextBlock { Text = amount, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        value.SetResourceReference(StyleProperty, "Text.Strong");
        value.FontSize = kind is LineKind.Profit or LineKind.Loss ? 16 : 14;
        value.SetResourceReference(TextBlock.ForegroundProperty, kind switch
        {
            LineKind.Profit => "Brush.Good",
            LineKind.Loss => "Brush.Bad",
            LineKind.Total => "Brush.Gold",
            _ => "Brush.TextTertiary",
        });
        DockPanel.SetDock(value, Dock.Right);
        var line = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        line.Children.Add(value);
        line.Children.Add(name);
        BreakdownPanel.Children.Add(line);
    }

    private void Divider()
    {
        var divider = new Border();
        divider.SetResourceReference(StyleProperty, "Divider");
        divider.Margin = new Thickness(0, 4, 0, 12);
        BreakdownPanel.Children.Add(divider);
    }

    /// <summary>Revenue, expenses and profit per month as grouped columns (theme colours, taken again after a theme switch).</summary>
    private void ShowChart()
    {
        if (report is not { } r)
        {
            return;
        }

        var months = r.ByMonth;
        ColumnSeries<double> Series(Func<ProfitMonthDto, decimal> value, string colorKey) => new()
        {
            Values = months.Select(m => (double)value(m)).ToArray(),
            Fill = new SolidColorPaint(Sk(colorKey)),
            MaxBarWidth = 22,
            Padding = 3,
            Rx = 3,
            Ry = 3,
        };

        chart.Series =
        [
            Series(m => m.Revenue, "Color.AccentInk"),
            Series(m => m.Expenses, "Color.Bad"),
            Series(m => m.Profit, "Color.Gold"),
        ];
        chart.XAxes =
        [
            new Axis
            {
                Labels = months.Select(m => ProfitTables.ChartLabel(m.Year, m.Month, compact: months.Count > 6)).ToArray(),
                LabelsPaint = new SolidColorPaint(Sk("Color.TextSecondary")),
                TextSize = 12,
                SeparatorsPaint = null,
                MinStep = 1,
                ForceStepToMin = true,
            },
        ];
        chart.YAxes =
        [
            new Axis
            {
                LabelsPaint = new SolidColorPaint(Sk("Color.TextSecondary")),
                TextSize = 12,
                SeparatorsPaint = new SolidColorPaint(Sk("Color.Line"), 1),
                Labeler = value => value.ToString("#,0", CultureInfo.InvariantCulture),
            },
        ];
    }

    private static SKColor Sk(string key) =>
        Application.Current?.TryFindResource(key) is Color c ? new SKColor(c.R, c.G, c.B, c.A) : SKColors.Gray;

    private async void OnPresetChecked(object sender, RoutedEventArgs e)
    {
        if (updating)
        {
            return;
        }

        preset = sender switch
        {
            _ when ReferenceEquals(sender, ThisMonthButton) => ProfitPreset.ThisMonth,
            _ when ReferenceEquals(sender, LastMonthButton) => ProfitPreset.LastMonth,
            _ when ReferenceEquals(sender, YearButton) => ProfitPreset.ThisYear,
            _ when ReferenceEquals(sender, CustomButton) => ProfitPreset.Custom,
            _ => ProfitPreset.LastSixMonths,
        };
        if (preset != ProfitPreset.Custom)
        {
            SetDates(ProfitTables.Period(preset, FinanceUi.Today));
        }

        await ReloadAsync().ConfigureAwait(true);
    }

    private async void OnDateChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (updating)
        {
            return;
        }

        if (preset != ProfitPreset.Custom)
        {
            preset = ProfitPreset.Custom;
            updating = true;
            CustomButton.IsChecked = true;
            updating = false;
        }

        await ReloadAsync().ConfigureAwait(true);
    }

    private async void OnExportClick(object sender, RoutedEventArgs e)
    {
        if (document is { } doc)
        {
            await FinanceOutput.SaveCsvAsync(this, Context, doc).ConfigureAwait(true);
        }
    }

    private void OnPrintClick(object sender, RoutedEventArgs e)
    {
        if (document is { } doc)
        {
            FinanceOutput.PrintReport(this, Context, doc);
        }
    }
}
