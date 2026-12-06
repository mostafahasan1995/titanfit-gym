using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Gym.Cafeteria.Hardware;
using Gym.Cafeteria.Inventory;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;

namespace Gym.Cafeteria.Pages;

/// <summary>
/// The stock count page (H2, permission <c>cafeteria.stock-count</c>). The count, its lines and the apply are server rows
/// (docs/PLAN.md: "Stock counts need the server"); offline the page says so and selling goes on. Logic in
/// <see cref="StockCountSheet"/> and <see cref="KeypadEntry"/>.
/// </summary>
public partial class StockCountPage : PageView
{
    private const int HistoryDays = 90;

    private readonly KeypadEntry entry = new();
    private readonly BarcodeWedge wedge = new();
    private IReadOnlyList<StockCountSummaryDto> history = [];
    private IReadOnlyList<CategoryDto> categories = [];
    private StockCountDto? count;
    private StockCountLineDto? selected;
    private CountFilter filter = CountFilter.All;
    private string entryBeforeBurst = "";
    private bool offline;
    private bool loaded;
    private bool syncing;
    private Window? window;

    public StockCountPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        StationAccess.For(context).Changed += (_, _) => ApplyPermissions();
    }

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken).ConfigureAwait(true);
    }

    public override void OnLanguageChanged()
    {
        FillCategories();
        Render();
    }

    /// <summary>Smoke screenshots: an item chosen and "12" typed on the keypad (the difference shows live).</summary>
    internal Task TypeSampleAsync()
    {
        if (count?.Lines.FirstOrDefault(l => !l.IsCounted && l.SystemQuantity > 3) is { } line)
        {
            Select(line);
            entry.Clear();
            entry.Digit(1);
            entry.Digit(2);
            ShowEntry();
        }

        return Task.CompletedTask;
    }

    /// <summary>Smoke screenshots: only the lines with a difference.</summary>
    internal Task ShowDifferencesSampleAsync()
    {
        FilterDifferences.IsChecked = true;
        return Task.CompletedTask;
    }

    /// <summary>Smoke screenshots: the apply dialog with a note (the screenshot closes it; nothing is applied).</summary>
    internal Task ShowApplySampleAsync()
    {
        _ = ApplyAsync("الجرد الأسبوعي");
        return Task.CompletedTask;
    }

    /// <summary>Smoke screenshots: the past counts.</summary>
    internal Task ShowHistorySampleAsync()
    {
        HistoryTab.IsChecked = true;
        return Task.CompletedTask;
    }

    /// <summary>Smoke screenshots: no count open (the sample's open count is cancelled): the start panel.</summary>
    internal async Task ShowStartSampleAsync()
    {
        if (count is { Status: StockCountStatus.Open } open)
        {
            await Context.Api.CancelStockCountAsync(open.Id).ConfigureAwait(true);
        }

        CurrentTab.IsChecked = true;
        await LoadAsync(CancellationToken.None).ConfigureAwait(true);
    }

    private async Task LoadAsync(CancellationToken ct)
    {
        try
        {
            categories = await Context.Api.GetCategoriesAsync(ct: ct).ConfigureAwait(true);
            var today = DateOnly.FromDateTime(DateTime.Today);
            history = await Context.Api.GetStockCountsAsync(today.AddDays(-HistoryDays), today, ct).ConfigureAwait(true);
            var open = history.FirstOrDefault(c => c.Status == StockCountStatus.Open);
            count = open is null ? null : await Context.Api.GetStockCountAsync(open.Id, ct).ConfigureAwait(true);
            offline = false;
        }
        catch (GymApiException ex) when (ex.Code == "offline")
        {
            offline = true;
        }

        if (count is null || selected is null || count.Lines.All(l => l.ProductId != selected.ProductId))
        {
            selected = count is null ? null : StockCountSheet.NextToCount(count.Lines, null) ?? count.Lines.FirstOrDefault();
            entry.Set(selected?.CountedQuantity);
        }
        else
        {
            selected = count.Lines.First(l => l.ProductId == selected.ProductId);
        }

        loaded = true;
        FillCategories();
        Render();
    }

    private void FillCategories()
    {
        var language = Context.Language;
        var keep = (StartCategory.SelectedItem as ComboBoxItem)?.Tag as int?;
        StartCategory.Items.Clear();
        StartCategory.Items.Add(new ComboBoxItem { Content = CafeteriaText.AllCategories.For(language), Tag = null });
        foreach (var category in categories.Where(c => c.IsActive))
        {
            StartCategory.Items.Add(new ComboBoxItem { Content = Receipts.ReceiptLayout.ProductName(category.NameEn, category.NameAr, language), Tag = category.Id });
        }

        StartCategory.SelectedItem = StartCategory.Items.OfType<ComboBoxItem>().FirstOrDefault(i => i.Tag as int? == keep) ?? StartCategory.Items[0];
    }

    /// <summary>Shows the open count (with the keypad), the start panel, the past counts or the offline message.</summary>
    private void Render()
    {
        var language = Context.Language;
        var showHistory = HistoryTab.IsChecked == true;
        var open = count is { Status: StockCountStatus.Open };
        CountPanel.Visibility = !offline && !showHistory && open ? Visibility.Visible : Visibility.Collapsed;
        StartPanel.Visibility = !offline && !showHistory && !open && loaded ? Visibility.Visible : Visibility.Collapsed;
        HistoryPanel.Visibility = !offline && showHistory ? Visibility.Visible : Visibility.Collapsed;
        OfflineState.Visibility = offline ? Visibility.Visible : Visibility.Collapsed;
        var keypad = CountPanel.Visibility == Visibility.Visible;
        KeypadCard.Visibility = keypad ? Visibility.Visible : Visibility.Collapsed;
        KeypadColumn.MinWidth = keypad ? 260 : 0;
        KeypadColumn.Width = keypad ? new GridLength(0.55, GridUnitType.Star) : new GridLength(0);
        StartOffline.Visibility = Context.Sync is { IsOnline: false } ? Visibility.Visible : Visibility.Collapsed;

        RenderHistory(language);
        if (count is { } current && open)
        {
            ProgressText.Text = BidiText.FixNumbers(
                CafeteriaStationText.CountedOf.Format(language, NumberText.Format(current.CountedLines), NumberText.Format(current.Lines.Count)), language);
            StartedText.Text = BidiText.FixNumbers(
                CafeteriaStationText.StartedBy.Format(language, DateText.DateAndTime(current.StartedAt, language), current.StartedBy), language);
            TotalQuantityText.Text = StockCountSheet.DifferenceText(current.DifferenceQuantity);
            TotalQuantityText.SetResourceReference(TextBlock.ForegroundProperty, current.DifferenceQuantity < 0 ? "Brush.Bad" : current.DifferenceQuantity > 0 ? "Brush.Good" : "Brush.Text");
            TotalValueText.Currency = current.Currency;
            TotalValueText.Amount = current.DifferenceValue;
            RenderLines(current, language);
        }

        ShowItem();
        ApplyPermissions();
    }

    private void RenderLines(StockCountDto current, AppLanguage language)
    {
        var rows = StockCountSheet.Filter(current.Lines, filter, Search.Text)
            .Select(l => new CountRow(l, current.Currency, language))
            .ToList();
        syncing = true;
        LinesGrid.ItemsSource = rows;
        LinesGrid.SelectedItem = rows.FirstOrDefault(r => r.Line.ProductId == selected?.ProductId);
        if (LinesGrid.SelectedItem is { } item)
        {
            LinesGrid.ScrollIntoView(item);
        }

        syncing = false;
        NoLines.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (rows.Count == 0 && filter == CountFilter.NotCounted && string.IsNullOrWhiteSpace(Search.Text))
        {
            NoLines.Title = CafeteriaStationText.AllCounted.For(language);
            NoLines.Text = "";
        }
        else
        {
            NoLines.Title = CommonText.NoResults.For(language);
            NoLines.Text = CommonText.NoResultsText.For(language);
        }
    }

    private void RenderHistory(AppLanguage language)
    {
        var rows = history
            .Where(c => c.Status != StockCountStatus.Open)
            .OrderByDescending(c => c.StartedAt)
            .Select(c => new HistoryRow(c, language))
            .ToList();
        HistoryGrid.ItemsSource = rows;
        NoHistory.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>The chosen item on the keypad card: name, category and barcode, the system quantity, the entry and the live difference.</summary>
    private void ShowItem()
    {
        var language = Context.Language;
        var line = selected;
        Keypad.IsEnabled = line is not null;
        if (line is null)
        {
            ItemName.Text = CafeteriaStationText.PickLine.For(language);
            ItemDetail.Text = "";
            ItemSystem.Text = "";
        }
        else
        {
            BidiText.SetText(ItemName, StockCountSheet.Name(line, language));
            var category = Receipts.ReceiptLayout.ProductName(line.CategoryNameEn, line.CategoryNameAr, language);
            ItemDetail.Text = line.Barcode is { Length: > 0 } barcode ? category + " · " + BidiText.Ltr(barcode) : category;
            ItemSystem.Text = BidiText.FixNumbers(CafeteriaStationText.InSystem.Format(language, NumberText.Format(line.SystemQuantity)), language);
        }

        ShowEntry();
    }

    private void ShowEntry()
    {
        EntryText.Text = entry.IsEmpty ? "—" : entry.Text;
        if (selected is { } line && entry.Value is { } typed)
        {
            var (difference, value) = StockCountSheet.Preview(line, typed);
            LiveDifference.Text = StockCountSheet.DifferenceText(difference);
            LiveDifference.SetResourceReference(TextBlock.ForegroundProperty, difference < 0 ? "Brush.Bad" : difference > 0 ? "Brush.Good" : "Brush.TextTertiary");
            LiveValue.Currency = count?.Currency ?? Currency.Usd;
            LiveValue.Amount = value;
            LiveValue.Visibility = Visibility.Visible;
        }
        else
        {
            LiveDifference.Text = "";
            LiveValue.Visibility = Visibility.Collapsed;
        }
    }

    /// <summary>The manager's permissions: counting needs <c>cafeteria.stock-count</c> (the sidebar hides the page without it).</summary>
    private void ApplyPermissions()
    {
        var allowed = StationAccess.For(Context).Allows(PermissionNames.CafeteriaStockCount);
        var open = count is { Status: StockCountStatus.Open };
        foreach (var button in new Control[] { ApplyButton, CancelCountButton, StartButton, SaveNextButton, NotCountedButton })
        {
            button.IsEnabled = allowed;
            ToolTipService.SetShowOnDisabled(button, true);
            button.ToolTip = allowed ? null : CafeteriaStationText.ActionNotAllowed.For(Context.Language);
        }

        // The icon-only Cancel says what it does.
        CancelCountButton.ToolTip ??= CafeteriaStationText.CancelCount.For(Context.Language);
        System.Windows.Automation.AutomationProperties.SetName(CancelCountButton, CafeteriaStationText.CancelCount.For(Context.Language));

        StartButton.IsEnabled = allowed && Context.Sync?.IsOnline != false;
        ApplyButton.Visibility = open && HistoryTab.IsChecked != true && !offline ? Visibility.Visible : Visibility.Collapsed;
        CancelCountButton.Visibility = ApplyButton.Visibility;
        NotCountedButton.Visibility = selected?.IsCounted == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Select(StockCountLineDto line)
    {
        selected = line;
        entry.Set(line.CountedQuantity);
        Render();
    }

    // Lists

    private void OnTabChecked(object sender, RoutedEventArgs e)
    {
        if (IsInitialized && loaded)
        {
            Render();
        }
    }

    private void OnFilterChecked(object sender, RoutedEventArgs e)
    {
        filter = sender switch
        {
            _ when ReferenceEquals(sender, FilterNotCounted) => CountFilter.NotCounted,
            _ when ReferenceEquals(sender, FilterDifferences) => CountFilter.Differences,
            _ => CountFilter.All,
        };
        if (IsInitialized && loaded)
        {
            Render();
        }
    }

    private void OnSearchChanged(object? sender, EventArgs e)
    {
        if (loaded)
        {
            Render();
        }
    }

    /// <summary>A scanner types the barcode into the search box and presses Enter: that item is chosen.</summary>
    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || count is null)
        {
            return;
        }

        e.Handled = true;
        if (StockCountSheet.FindByBarcode(count.Lines, Search.Text) is { } line)
        {
            Search.Text = "";
            Select(line);
        }
        else if (StockCountSheet.Filter(count.Lines, filter, Search.Text) is [var only])
        {
            Select(only);
        }
        else
        {
            Context.Ui.Toast(CafeteriaStationText.ScanNotInCount, ToastKind.Warning);
        }
    }

    private void OnLineSelected(object sender, SelectionChangedEventArgs e)
    {
        if (!syncing && LinesGrid.SelectedItem is CountRow row && row.Line.ProductId != selected?.ProductId)
        {
            Select(row.Line);
        }
    }

    // Keypad (on the screen, or the keyboard while no text box has the focus)

    private void OnKeyClick(object sender, RoutedEventArgs e)
    {
        switch ((sender as FrameworkElement)?.Tag as string)
        {
            case "back":
                entry.Back();
                break;
            case "clear":
                entry.Clear();
                break;
            case { Length: 1 } digit when char.IsAsciiDigit(digit[0]):
                entry.Digit(digit[0] - '0');
                break;
        }

        ShowEntry();
    }

    private async void OnSaveNextClick(object sender, RoutedEventArgs e) => await SaveNextAsync().ConfigureAwait(true);

    /// <summary>Saves the quantity typed for the chosen item and moves to the next one not counted (nothing typed: just next).</summary>
    private async Task SaveNextAsync()
    {
        if (count is not { Status: StockCountStatus.Open } open || selected is not { } line)
        {
            return;
        }

        if (entry.Value is { } counted)
        {
            try
            {
                count = await Context.Api.SetCountedQuantityAsync(open.Id, line.ProductId, new SetCountedQuantityRequest(counted)).ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
            {
                Context.Ui.ShowError(ex);
                return;
            }
        }

        var next = StockCountSheet.NextToCount(count.Lines, line.ProductId) ?? count.Lines.FirstOrDefault(l => l.ProductId == line.ProductId);
        if (next is not null)
        {
            Select(next);
        }
    }

    private async void OnNotCountedClick(object sender, RoutedEventArgs e)
    {
        if (count is not { Status: StockCountStatus.Open } open || selected is not { } line)
        {
            return;
        }

        try
        {
            count = await Context.Api.SetCountedQuantityAsync(open.Id, line.ProductId, new SetCountedQuantityRequest(null)).ConfigureAwait(true);
            Select(count.Lines.First(l => l.ProductId == line.ProductId));
        }
        catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            Context.Ui.ShowError(ex);
        }
    }

    // Start, apply, cancel

    private async void OnStartClick(object sender, RoutedEventArgs e)
    {
        var categoryId = (StartCategory.SelectedItem as ComboBoxItem)?.Tag as int?;
        var note = StartNote.Text.Trim();
        try
        {
            count = await Context.Ui.RunBusyAsync(() => Context.Api.StartStockCountAsync(new StartStockCountRequest(categoryId, note.Length == 0 ? null : note)))
                .ConfigureAwait(true);
            StartNote.Text = "";
            selected = null;
            await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            Context.Ui.ShowError(ex);
        }
    }

    private async void OnApplyClick(object sender, RoutedEventArgs e) => await ApplyAsync(null).ConfigureAwait(true);

    private async Task ApplyAsync(string? sampleNote)
    {
        if (count is not { Status: StockCountStatus.Open } open)
        {
            return;
        }

        var language = Context.Language;
        var note = new TextBox { Text = sampleNote ?? "", MaxLength = 200 };
        System.Windows.Automation.AutomationProperties.SetName(note, CafeteriaStationText.NoteOptional.For(language));
        var content = new StackPanel();
        var summary = new TextBlock
        {
            Text = BidiText.FixNumbers(
                CafeteriaStationText.ApplySummary.Format(language, NumberText.Format(open.CountedLines), NumberText.Format(open.DifferentLines)), language),
            TextWrapping = TextWrapping.Wrap,
        };
        summary.SetResourceReference(StyleProperty, "Text.Strong");
        content.Children.Add(summary);
        var totals = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        var quantity = new TextBlock { Text = StockCountSheet.DifferenceText(open.DifferenceQuantity), FontSize = 22, FontWeight = FontWeights.Bold, FlowDirection = FlowDirection.LeftToRight };
        quantity.SetResourceReference(TextBlock.ForegroundProperty, open.DifferenceQuantity < 0 ? "Brush.Bad" : "Brush.Text");
        totals.Children.Add(quantity);
        totals.Children.Add(new MoneyText { Currency = open.Currency, Amount = open.DifferenceValue, FontSize = 22, FontWeight = FontWeights.Bold, Margin = new Thickness(14, 0, 0, 0) });
        content.Children.Add(totals);
        content.Children.Add(new FormField
        {
            Label = CafeteriaStationText.NoteOptional.For(language),
            Hint = CafeteriaStationText.ApplyNoteHint.For(language),
            Content = note,
            Margin = new Thickness(0, 16, 0, 0),
        });
        var applied = false;
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = CafeteriaStationText.ApplyTitle,
            Message = CafeteriaStationText.ApplyText,
            Content = content,
            PrimaryText = CafeteriaStationText.ApplyCount,
            Tone = DialogTone.Gold,
            Width = 560,
            OnPrimary = async () =>
            {
                try
                {
                    await Context.Api.ApplyStockCountAsync(open.Id, new ApplyStockCountRequest(note.Text.Trim().Length == 0 ? null : note.Text.Trim())).ConfigureAwait(true);
                    applied = true;
                    return true;
                }
                catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
                {
                    Context.Ui.ShowError(ex);
                    return false;
                }
            },
        }).ConfigureAwait(true);

        if (applied)
        {
            Context.Ui.Toast(CafeteriaStationText.Applied);
            selected = null;
            await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        }
    }

    private async void OnCancelCountClick(object sender, RoutedEventArgs e)
    {
        if (count is not { Status: StockCountStatus.Open } open
            || !await Context.Ui.ConfirmAsync(CafeteriaStationText.CancelTitle, CafeteriaStationText.CancelText, CafeteriaStationText.CancelCount, danger: true).ConfigureAwait(true))
        {
            return;
        }

        try
        {
            await Context.Api.CancelStockCountAsync(open.Id).ConfigureAwait(true);
            Context.Ui.Toast(CafeteriaStationText.Cancelled);
            selected = null;
            await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            Context.Ui.ShowError(ex);
        }
    }

    // The keyboard: digits go to the keypad, Enter saves and goes to the next item, a scanner burst picks the item.

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (Context.IsSample)
        {
            return;
        }

        window = Window.GetWindow(this);
        if (window is not null)
        {
            window.PreviewTextInput += OnWindowTextInput;
            window.PreviewKeyDown += OnWindowKeyDown;
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (window is not null)
        {
            window.PreviewTextInput -= OnWindowTextInput;
            window.PreviewKeyDown -= OnWindowKeyDown;
            window = null;
        }

        wedge.Reset();
    }

    private bool TakesKeys => IsVisible && KeypadCard.Visibility == Visibility.Visible && selected is not null
                              && Keyboard.FocusedElement is not TextBoxBase && !IsDialogOpen;

    private bool IsDialogOpen => Context.Ui is OverlayHost { HasDialog: true };

    private void OnWindowTextInput(object sender, TextCompositionEventArgs e)
    {
        if (!TakesKeys || string.IsNullOrEmpty(e.Text))
        {
            return;
        }

        if (wedge.Feed(e.Text, e.Timestamp))
        {
            entryBeforeBurst = entry.Text;
        }

        foreach (var c in e.Text.Where(char.IsAsciiDigit))
        {
            entry.Digit(c - '0');
        }

        e.Handled = true;
        ShowEntry();
    }

    private async void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (!TakesKeys || e.IsRepeat)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            if (wedge.Complete(e.Timestamp) is { } code && count is not null)
            {
                // A scanner, not a person: take its digits back off the keypad and pick the scanned item.
                entry.Set(int.TryParse(entryBeforeBurst, NumberStyles.None, CultureInfo.InvariantCulture, out var before) ? before : null);
                if (StockCountSheet.FindByBarcode(count.Lines, code) is { } line)
                {
                    Select(line);
                }
                else
                {
                    ShowEntry();
                    Context.Ui.Toast(CafeteriaStationText.ScanNotInCount, ToastKind.Warning);
                }

                return;
            }

            await SaveNextAsync().ConfigureAwait(true);
        }
        else if (e.Key == Key.Back)
        {
            e.Handled = true;
            entry.Back();
            ShowEntry();
        }
    }

    /// <summary>A line of the count in the list.</summary>
    public sealed class CountRow(StockCountLineDto line, Currency currency, AppLanguage language)
    {
        public StockCountLineDto Line { get; } = line;

        public string Name { get; } = StockCountSheet.Name(line, language);

        public FlowDirection NameDirection => BidiText.HasRtl(Name) ? UiLanguage.Instance.FlowDirection : FlowDirection.LeftToRight;

        public string Category { get; } = Receipts.ReceiptLayout.ProductName(line.CategoryNameEn, line.CategoryNameAr, language);

        public string SystemText { get; } = NumberText.Format(line.SystemQuantity);

        public string CountedText { get; } = line.CountedQuantity is { } counted ? NumberText.Format(counted) : "—";

        public string DifferenceText { get; } = BidiText.Ltr(StockCountSheet.DifferenceText(line.Difference));

        public PillTone DifferenceTone { get; } = StockCountSheet.DifferenceTone(line.Difference);

        public decimal Value { get; } = line.DifferenceValue;

        public Currency Currency { get; } = currency;

        public Visibility DifferenceVisibility => Line.IsCounted ? Visibility.Visible : Visibility.Collapsed;

        public Visibility NotCountedVisibility => Line.IsCounted ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>A past count in the history.</summary>
    public sealed class HistoryRow(StockCountSummaryDto count, AppLanguage language)
    {
        public string When { get; } = BidiText.FixNumbers(DateText.DateAndTime(count.ClosedAt ?? count.StartedAt, language), language);

        public string By { get; } = count.ClosedBy ?? count.StartedBy;

        public string StatusText { get; } = StockCountSheet.StatusText(count.Status).For(language);

        public PillTone StatusTone { get; } = StockCountSheet.StatusTone(count.Status);

        public string Lines { get; } = BidiText.FixNumbers(
            CafeteriaStationText.HistoryLine.Format(language, NumberText.Format(count.CountedLines), NumberText.Format(count.DifferentLines)), language);

        public string Note { get; } = count.Note ?? "";

        public decimal Value { get; } = count.Status == StockCountStatus.Applied ? count.DifferenceValue : 0;

        public Currency Currency { get; } = count.Currency;
    }
}
