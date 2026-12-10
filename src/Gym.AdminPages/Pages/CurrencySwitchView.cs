using System.Windows;
using System.Windows.Controls;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;

namespace Gym.Admin.Pages;

/// <summary>
/// The content of the "switch the prices to ..." dialog: what happens, the rate field when one is needed (always to US
/// dollars; to Syrian pounds only when no rate exists yet), and the preview of the prices now and after.
/// </summary>
internal sealed class CurrencySwitchView : UserControl
{
    private readonly IReadOnlyList<PlanDto> plans;
    private readonly SettingsDto settings;
    private readonly IReadOnlyList<ProductDto> products;
    private readonly decimal? lastRate;
    private readonly AppLanguage language;
    private readonly FormField? rateField;
    private readonly Grid preview = new();

    public CurrencySwitchView(
        Currency to, IReadOnlyList<PlanDto> plans, SettingsDto settings, IReadOnlyList<ProductDto> products, ExchangeRateStatusDto status, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(status);
        To = to;
        this.plans = plans;
        this.settings = settings;
        this.products = products;
        this.language = language;
        lastRate = status.Rate?.SypPerUsd;

        var intro = to == Currency.Usd
            ? CurrencyText.SwitchToUsdText.For(language)
            : status.Rate is { } rate
                ? CurrencyText.SwitchToSypText.Format(
                    language, Money.FormatSyp(rate.SypPerUsd, language), DateText.ShortDate(rate.Date, language), Money.FormatSyp(settings.SypRoundingStep, language))
                : CurrencyText.SwitchToSypNoRateText.For(language);
        var parts = new List<UIElement> { Forms.Note(BidiText.FixNumbers(intro, language)) };

        if (to == Currency.Usd || lastRate is null)
        {
            var (field, box) = Forms.Text(CurrencyText.SwitchRate, null, leftToRight: true, maxLength: 12);
            box.Width = 200;
            box.HorizontalAlignment = HorizontalAlignment.Left;
            if (lastRate is { } suggestion)
            {
                ThemeAssist.SetPlaceholder(box, Money.FormatSypAmount(suggestion));
            }

            box.TextChanged += (_, _) => ShowPreview();
            rateField = field;
            RateBox = box;
            parts.Add(field);
        }

        var previewCard = new Border { Padding = new Thickness(14, 10, 14, 10), Child = preview };
        previewCard.SetResourceReference(StyleProperty, "Card.Inset");
        parts.Add(previewCard);
        parts.Add(Forms.Note(CurrencySwitch.Summary(plans.Count, products.Count, language)));
        parts.Add(Forms.Note(CurrencyText.SwitchKeepsHistory.For(language)));
        Content = Forms.Stack([.. parts]);
        ShowPreview();
    }

    /// <summary>The currency the prices are switched to.</summary>
    public Currency To { get; }

    /// <summary>The rate field, when the switch needs a typed rate.</summary>
    public TextBox? RateBox { get; }

    /// <summary>The typed rate (null when none is asked); false (and the error under the field) when it is missing or wrong.</summary>
    public bool TryGetRate(out decimal? rate)
    {
        rate = null;
        if (RateBox is null || rateField is null)
        {
            return true;
        }

        var (value, error) = FormChecks.Rate(RateBox.Text);
        rateField.Error = error?.For(language);
        rate = value;
        return value is not null;
    }

    private void ShowPreview()
    {
        var rate = RateBox is null ? lastRate : FormChecks.Rate(RateBox.Text).Value;
        var rows = CurrencySwitch.Preview(plans, settings, products, To, rate, language);
        preview.Children.Clear();
        preview.RowDefinitions.Clear();
        preview.ColumnDefinitions.Clear();
        preview.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) });
        preview.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        preview.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        AddRow(0, CurrencyText.PreviewWhat.For(language), CurrencyText.PreviewBefore.For(language), CurrencyText.PreviewAfter.For(language), header: true);
        for (var i = 0; i < rows.Count; i++)
        {
            AddRow(i + 1, rows[i].What, rows[i].Before, rows[i].After, header: false);
        }
    }

    private void AddRow(int row, string what, string before, string after, bool header)
    {
        preview.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var style = header ? "Text.Overline" : "Text.Body";
        AddCell(row, 0, what, style, null);
        AddCell(row, 1, before, style, header ? null : "Brush.TextSecondary");
        AddCell(row, 2, after, header ? style : "Text.Strong", header ? null : "Brush.Gold");
    }

    private void AddCell(int row, int column, string text, string style, string? brush)
    {
        var block = new TextBlock { Text = text, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 3, 8, 3), FontSize = 14 };
        block.SetResourceReference(StyleProperty, style);
        if (brush is not null)
        {
            block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        }

        Grid.SetRow(block, row);
        Grid.SetColumn(block, column);
        preview.Children.Add(block);
    }
}
