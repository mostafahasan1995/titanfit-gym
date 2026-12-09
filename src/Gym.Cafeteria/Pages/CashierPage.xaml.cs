using System.ComponentModel;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Gym.Cafeteria.Hardware;
using Gym.Cafeteria.Receipts;
using Gym.Cafeteria.Sales;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Shell;
using Gym.UI.Station;

namespace Gym.Cafeteria.Pages;

/// <summary>One item on the low-stock banner.</summary>
public sealed record LowStockChip(string Name, string Stock);

/// <summary>One line of the receipt on the "Sale complete" card: "Water 500 ml × 2" and its amount.</summary>
public sealed record SaleLineView(string Text, string Amount);

/// <summary>
/// The cashier (POS) screen. The logic is in <see cref="CashierViewModel"/>; this class wires the controls, the
/// barcode scanner (keyboard wedge on the window), live stock updates and the receipt printer.
/// </summary>
public partial class CashierPage : PageView
{
    public static readonly DependencyProperty TileColumnsProperty = DependencyProperty.Register(
        nameof(TileColumns), typeof(int), typeof(CashierPage), new FrameworkPropertyMetadata(4));

    private const double MinTileWidth = 162;

    // The gold seal's drawing: dash lengths in stroke widths (ring: 80 px circle, 3.5 px stroke; check: about 48 px, 5.5 px stroke).
    private const double RingDash = 70;
    private const double CheckDash = 9.5;
    private const int BannerItems = 3;

    private readonly CashierViewModel model;
    private readonly BarcodeWedge wedge = new();
    private readonly IReceiptPrinter printer;
    private (TextBox Box, string Text, int Caret)? beforeScan;
    private Window? window;
    private bool loaded;
    private ReceiptDto? paid;
    private LocalText? printStatus;
    private string? printError;
    private decimal? shownShiftTotal;

    public CashierPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
        printer = CafeteriaApp.PrinterFor(context);
        model = new CashierViewModel(context.Api, () => Context.StationName, context.Language);
        TileList.ItemsSource = model.Tiles;
        CategoryList.ItemsSource = model.Categories;
        LineList.ItemsSource = model.Cart.Lines;
        model.Cart.PropertyChanged += (_, _) => UpdateOrder();
        model.Tiles.CollectionChanged += (_, _) => NoTiles.Visibility = loaded && model.Tiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CashierViewModel.Shift))
            {
                UpdateShift();
            }
            else if (e.PropertyName == nameof(CashierViewModel.LowStock))
            {
                UpdateLowStock();
            }
        };

        Context.Live.StockChanged += change => _ = Dispatcher.InvokeAsync(() =>
        {
            if (loaded)
            {
                model.ApplyStock(change.Products);
            }
        });
        Context.Live.ProductChanged += change => _ = Dispatcher.InvokeAsync(() => ReloadProductAsync(change.ProductId));
        Context.Live.SaleCompleted += sale => _ = Dispatcher.InvokeAsync(() => RefreshShiftQuietlyAsync());

        // A new rate (or none any more) changes the amount in pounds and the quick amounts.
        PropertyChangedEventManager.AddHandler(model.Rates, (_, _) => UpdateOrder(), string.Empty);

        // The sale card says whether the sale reached the server, live.
        if (Context.Sync is { } sync)
        {
            PropertyChangedEventManager.AddHandler(sync, (_, _) => _ = Dispatcher.InvokeAsync(UpdateSaleSyncNote), string.Empty);
        }

        SealRing.StrokeDashArray = new DoubleCollection([RingDash, RingDash]);
        SealCheck.StrokeDashArray = new DoubleCollection([CheckDash, CheckDash]);
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        UpdateOrder();
        UpdateShift();
    }

    /// <summary>Tile columns for the width of the grid.</summary>
    public int TileColumns
    {
        get => (int)GetValue(TileColumnsProperty);
        set => SetValue(TileColumnsProperty, value);
    }

    /// <summary>For the tests and the smoke screenshots.</summary>
    public CashierViewModel Model => model;

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        var first = !loaded;
        await model.LoadAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            // H2: the payment methods (this PC's copy, also offline).
            await MethodPicker.LoadAsync(Context.Api, cancellationToken).ConfigureAwait(true);
            UpdateMethod();
        }
        catch (Exception ex) when (ex is GymApiException or HttpRequestException)
        {
            // Cash only until the next visit.
        }

        loaded = true;
        NoTiles.Visibility = model.Tiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (first && Context.IsSample)
        {
            FillSampleCart();
        }

        UpdateAll();
        if (!Context.IsSample)
        {
            SearchInput.Focus();
        }
    }

    public override void OnLanguageChanged()
    {
        model.Language = Context.Language;
        MethodPicker.ApplyLanguage();
        UpdateMethod();
        UpdateAll();
    }

    /// <summary>Smoke screenshots (H2): the sample cart paid by card (no cash to count).</summary>
    internal Task PayByCardForScreenshotAsync()
    {
        StartNewOrder();
        if (model.Cart.IsEmpty)
        {
            FillSampleCart();
        }

        MethodPicker.Choose(1);
        UpdateOrder();
        return Task.CompletedTask;
    }

    private void OnMethodChanged(object? sender, EventArgs e) => UpdateMethod();

    /// <summary>Cash: the cash received and the change; another method: no cash (the line says how it is paid).</summary>
    private void UpdateMethod()
    {
        model.PaymentMethodId = MethodPicker.MethodId;
        var cash = MethodPicker.IsCash;
        CashPanel.Visibility = cash ? Visibility.Visible : Visibility.Collapsed;
        PaidByText.Visibility = cash ? Visibility.Collapsed : Visibility.Visible;

        // With methods to choose, the method row carries the "Cash received" label (the old label row is not needed).
        var methods = MethodPicker.Visibility == Visibility.Visible;
        MethodCashLabel.Visibility = cash ? Visibility.Visible : Visibility.Hidden;
        CashLabelRow.Visibility = methods || Responsive.GetIsShort(CashLabelRow) ? Visibility.Collapsed : Visibility.Visible;
        if (!cash && MethodPicker.Selected is { } method)
        {
            var name = PaymentMethods.Name(method, Context.Language);
            PaidByText.Text = CafeteriaStationText.PaidBy.Format(Context.Language, name);
            TotalLabel.Text = CafeteriaStationText.TotalBy.Format(Context.Language, name);
            CashInput.Text = "";
        }
        else
        {
            TotalLabel.Text = CafeteriaText.TotalCash.For(Context.Language);
        }
    }

    /// <summary>The name of a receipt's payment method (null for cash).</summary>
    private string? MethodName(ReceiptDto receipt) =>
        receipt.PaymentMethodId is { } id && MethodPicker.Methods.FirstOrDefault(m => m.Id == id) is { } method ? PaymentMethods.Name(method, Context.Language) : null;

    /// <summary>Smoke screenshot "cashier-paid": sells the sample cart, so the paid panel shows.</summary>
    internal Task ChargeForScreenshotAsync() => ChargeAsync();

    /// <summary>Smoke screenshot "cashier-syp": the sample cart paid in Syrian pounds, the pounds typed in, the change shown.</summary>
    internal Task PayInSypForScreenshotAsync()
    {
        if (paid is not null)
        {
            StartNewOrder();
        }

        if (model.Cart.IsEmpty)
        {
            FillSampleCart();
        }

        CurrencyInput.Currency = Currency.Syp;
        var due = model.AmountDue.Amount;
        CashInput.Text = Money.FormatSypAmount(CashMath.RoundUp(due, 50_000));
        UpdateOrder();
        return Task.CompletedTask;
    }

    /// <summary>
    /// Smoke screenshots of the exchange rate warning: the sample's rate becomes yesterday's (stale) or none at all,
    /// then the cart is filled again in dollars. The shell shows the banner from the live update.
    /// </summary>
    internal async Task ShowRateStateForScreenshotAsync(ExchangeRateState state)
    {
        MethodPicker.Reset();
        if (Context.Api is Gym.Client.Sample.SampleGymApi sample)
        {
            sample.SimulateExchangeRate(state);
        }

        await Dispatcher.Yield(DispatcherPriority.Background);
        if (paid is not null)
        {
            StartNewOrder();
        }

        CurrencyInput.Currency = Currency.Usd;
        if (model.Cart.IsEmpty)
        {
            FillSampleCart();
        }

        UpdateOrder();
    }

    /// <summary>Smoke screenshot "cashier-paid-syp": sells the sample cart in Syrian pounds (paid panel with the change in pounds).</summary>
    internal async Task ChargeInSypForScreenshotAsync()
    {
        await PayInSypForScreenshotAsync().ConfigureAwait(true);
        await ChargeAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// Smoke screenshot "cashier-syp-mode": the admin switched the prices to Syrian pounds; the tiles, the cart, the cash
    /// and the change are in pounds only (no currency choice, no dollars).
    /// </summary>
    internal async Task ShowSypModeForScreenshotAsync()
    {
        MethodPicker.Reset();
        if (Context.Api is Gym.Client.Sample.SampleGymApi sample)
        {
            await sample.SimulateInputCurrencyAsync(Currency.Syp).ConfigureAwait(true);

            // The live events of the switch reach the window first (queued), so they do not clear the cash typed below.
            await Dispatcher.Yield(DispatcherPriority.Background);
            ExchangeRates.Current.Set(await sample.GetExchangeRateAsync().ConfigureAwait(true));
        }

        if (paid is not null)
        {
            StartNewOrder();
        }

        model.Cart.Clear();
        await OnShownAsync(CancellationToken.None).ConfigureAwait(true);
        if (model.Cart.IsEmpty)
        {
            FillSampleCart();
        }

        UpdateOrder();
    }

    /// <summary>The smoke screenshots show a filled cart with the cash typed in (sample data only).</summary>
    private void FillSampleCart()
    {
        foreach (var id in new[] { 6, 1, 1, 9 })
        {
            if (model.Products.FirstOrDefault(p => p.Id == id) is { } product)
            {
                model.Add(product);
            }
        }

        if (!model.Cart.IsEmpty)
        {
            var due = model.AmountDue;
            CashInput.Text = Money.FormatAmount(due.Currency, CashMath.RoundUp(due.Amount, due.Currency == Currency.Syp ? 50_000 : 10));
        }
    }

    private void UpdateAll()
    {
        UpdateOrder();
        UpdateShift();
        UpdateLowStock();
        if (paid is not null)
        {
            ShowPaid(paid);
        }
    }

    private void UpdateOrder()
    {
        var language = Context.Language;
        var cart = model.Cart;
        ItemCountText.Text = cart.ItemCount == 1
            ? CafeteriaText.OneItem.For(language)
            : BidiText.FixNumbers(CafeteriaText.ItemCount.Format(language, NumberText.Format(cart.ItemCount)), language);
        var due = model.AmountDue;
        TotalText.Amount = cart.Total;
        TotalSypText.Amount = cart.Total;
        DueSypText.Text = BidiText.FixNumbers(CafeteriaText.DueInSyp.Format(language, Money.FormatSyp(due.Amount, language)), language);
        DueSypText.Visibility = due.Currency == Currency.Syp && due.PriceCurrency == Currency.Usd && !cart.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        ChargeButton.Content = BidiText.FixNumbers(CafeteriaText.ChargeAmount.Format(language, Money.Format(due.Currency, due.Amount, language)), language);
        ThemeAssist.SetPlaceholder(CashInput, (due.Currency == Currency.Syp ? CafeteriaText.CashPlaceholderSyp : CafeteriaText.CashPlaceholder).For(language));
        ChargeButton.IsEnabled = !cart.IsEmpty;
        ClearButton.IsEnabled = !cart.IsEmpty;
        var showPaid = paid is not null && cart.IsEmpty;
        PaidPanel.Visibility = showPaid ? Visibility.Visible : Visibility.Collapsed;
        OrderContent.Visibility = showPaid ? Visibility.Collapsed : Visibility.Visible;
        EmptyCart.Visibility = !showPaid && cart.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        quickCashKey = null;
        UpdateChange();
    }

    private string? quickCashKey;

    /// <summary>The quick amounts for the amount due; the one typed in is aqua-tinted (rebuilt only when that changes).</summary>
    private void UpdateQuickCash(Currency currency, decimal due, decimal? cash)
    {
        var amounts = CashMath.QuickAmounts(due, currency);
        var key = string.Join("|", amounts) + "/" + currency + "/" + cash;
        if (key == quickCashKey)
        {
            return;
        }

        quickCashKey = key;
        QuickCashList.ItemsSource = amounts.Select(a => new QuickCash(a, currency) { IsSelected = cash == a }).ToList();
    }

    private void UpdateChange()
    {
        var due = model.AmountDue;
        var cash = Money.Parse(due.Currency, CashInput.Text);
        var typed = CashInput.Text.Trim().Length > 0;
        var tooLow = typed && (cash is null || cash < due.Amount) && due.Amount > 0;
        var change = CashMath.ChangeDue(due.Amount, cash);
        ThemeAssist.SetHasError(CashInput, tooLow);
        CashErrorText.Text = (cash is null
            ? due.Currency == Currency.Syp ? CafeteriaText.InvalidSypAmount : CafeteriaText.InvalidAmount
            : CafeteriaText.CashTooLow).For(Context.Language);
        CashErrorText.Visibility = tooLow ? Visibility.Visible : Visibility.Collapsed;
        ChangeText.Visibility = !tooLow && change is not null && due.Amount > 0 ? Visibility.Visible : Visibility.Collapsed;
        ChangeText.Currency = due.Currency;
        ChangeText.Amount = change ?? 0;
        ChangeLabel.Opacity = change is not null || tooLow ? 1 : 0.5;
        UpdateQuickCash(due.Currency, due.Amount, cash);
    }

    private void UpdateShift()
    {
        var language = Context.Language;
        if (model.Shift is { } summary)
        {
            ShiftTitleText.Text = BidiText.FixNumbers(CafeteriaText.ShiftOpenSince.Format(language, DateText.Time(summary.Shift.OpenedAt)), language);
            ShiftDetailText.Text = summary.SaleCount == 1
                ? CafeteriaText.OneSale.For(language)
                : BidiText.FixNumbers(CafeteriaText.SaleCount.Format(language, NumberText.Format(summary.SaleCount)), language);
            ShiftTotalText.Currency = summary.Shift.CashCurrency;
            ShiftTotalText.Amount = summary.SalesTotal;
            ShiftTotalText.Visibility = Visibility.Visible;

            // After a sale the shift total nods (luxe motion).
            if (shownShiftTotal is { } before && summary.SalesTotal > before)
            {
                Motion.Bump(ShiftTotalText, 1.12, 120, 600);
            }

            shownShiftTotal = summary.SalesTotal;
        }
        else
        {
            ShiftTitleText.Text = CafeteriaText.NoOpenShift.For(language);
            ShiftDetailText.Text = CafeteriaText.FirstSaleOpensShift.For(language);
            ShiftTotalText.Visibility = Visibility.Collapsed;
        }
    }

    private void UpdateLowStock()
    {
        var language = Context.Language;
        var low = model.LowStock;
        LowStockBanner.Visibility = low.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        LowStockTitle.Text = low.Count == 1
            ? CafeteriaText.OneItemLow.For(language)
            : BidiText.FixNumbers(CafeteriaText.ItemsLow.Format(language, NumberText.Format(low.Count)), language);
        LowStockList.ItemsSource = low.Take(BannerItems)
            .Select(p => new LowStockChip(ReceiptLayout.ProductName(p.NameEn, p.NameAr, language), NumberText.Format(p.Stock)))
            .ToList();
        LowStockMore.Text = low.Count > BannerItems
            ? BidiText.FixNumbers(CafeteriaText.MoreItems.Format(language, NumberText.Format(low.Count - BannerItems)), language)
            : "";
    }

    /// <summary>
    /// The "Sale complete" card (still 06): receipt number and time, the lines, the gold total, the cash received and the
    /// change (counting up), printing and whether the sale reached the server. <paramref name="animate"/>: the entrance
    /// (fade, drop, the gold seal drawing itself, the sparks) right after the sale.
    /// </summary>
    private void ShowPaid(ReceiptDto receipt, bool animate = false)
    {
        var language = Context.Language;
        var number = SyncText.ReceiptNumber(receipt.Number, receipt.LocalNumber, language);
        PaidDetailText.Text = BidiText.FixNumbers(
            MethodName(receipt) is { } method
                ? CafeteriaStationText.SaleDetailMethod.Format(language, number, method, DateText.Time(receipt.At))
                : CafeteriaText.SaleDetail.Format(language, number, DateText.Time(receipt.At)),
            language);
        SaleLines.ItemsSource = receipt.Lines.Select(line => new SaleLineView(
            LineText(ReceiptLayout.ProductName(line.NameEn, line.NameAr, language), line.Quantity, language),
            Money.Format(receipt.PriceCurrency, line.LineTotal, language))).ToList();
        SaleTotalText.Currency = receipt.PriceCurrency;
        SaleTotalText.Amount = receipt.Total;
        var inPounds = receipt.Currency == Currency.Syp && receipt.PriceCurrency == Currency.Usd;
        SaleSypRow.Visibility = inPounds ? Visibility.Visible : Visibility.Collapsed;
        SaleSypText.Text = Money.FormatSyp(ReceiptLayout.AmountDue(receipt), language);
        SaleReceivedRow.Visibility = receipt.CashReceived is not null ? Visibility.Visible : Visibility.Collapsed;
        SaleReceivedText.Currency = receipt.Currency;
        SaleReceivedText.Amount = receipt.CashReceived ?? 0;
        PaidChangePanel.Visibility = receipt.Change is > 0 ? Visibility.Visible : Visibility.Collapsed;
        PaidChangeText.Currency = receipt.Currency;
        PaidChangeText.Amount = receipt.Change ?? 0;
        PrintStatusText.Text = printError is { } error
            ? CafeteriaText.PrintFailedDetail.Format(language, error)
            : (printStatus ?? CafeteriaText.Printing).For(language);
        var printBrush = printError is null ? "Brush.TextSecondary" : "Brush.Bad";
        PrintStatusText.SetResourceReference(TextBlock.ForegroundProperty, printBrush);
        PrintIcon.SetResourceReference(Gym.UI.Controls.Icon.ForegroundProperty, printBrush);
        ReprintButton.IsEnabled = !Context.IsSample;
        UpdateSaleSyncNote();
        if (animate)
        {
            AnimateSaleCard();
        }
    }

    /// <summary>"Water 500 ml × 2": the name keeps its own direction, the count stays in reading order.</summary>
    private static string LineText(string name, int quantity, AppLanguage language)
    {
        var text = name + " × " + NumberText.Format(quantity);
        return language == AppLanguage.Arabic && !BidiText.HasRtl(name) ? BidiText.Ltr(text) : BidiText.FixNumbers(text, language);
    }

    /// <summary>The sale card's second note: synced, still sending, or saved on this PC until the server is back.</summary>
    private void UpdateSaleSyncNote()
    {
        if (paid is not { } receipt)
        {
            return;
        }

        var sync = Context.Sync;
        var offline = receipt.IsProvisional && (sync is null || !sync.IsOnline);
        var (text, brush, icon) = offline || (sync is not null && !sync.IsOnline)
            ? (CafeteriaText.SaleSavedOffline, "Brush.Warning", UiIcons.WifiOff)
            : sync is { PendingCount: > 0 } || receipt.IsProvisional
                ? (CafeteriaText.SaleSending, "Brush.Accent", UiIcons.Sync)
                : (CafeteriaText.SaleSynced, "Brush.Good", UiIcons.Check);
        SaleSyncText.Text = text.For(Context.Language);
        SaleSyncText.SetResourceReference(TextBlock.ForegroundProperty, brush);
        SaleSyncIcon.Data = icon;
        SaleSyncIcon.SetResourceReference(Gym.UI.Controls.Icon.ForegroundProperty, brush);
    }

    /// <summary>
    /// The card falls into place (fade, 24 px, 97 %), the gold seal grows with a small overshoot while its ring draws
    /// itself and then the check, six gold sparks fly out, then the receipt, the buttons and the notes fade in.
    /// Opacity and transforms only; nothing with reduced motion.
    /// </summary>
    private void AnimateSaleCard()
    {
        Sparks.Children.Clear();
        PaidChangeText.Replay();
        SealRing.StrokeDashOffset = 0;
        SealCheck.StrokeDashOffset = 0;
        if (Motion.IsReduced)
        {
            SealRing.BeginAnimation(Shape.StrokeDashOffsetProperty, null);
            SealCheck.BeginAnimation(Shape.StrokeDashOffsetProperty, null);
            return;
        }

        Motion.Pop(PaidPanel, 0, 0.97, -24, 340);
        var seal = Motion.Parts(Seal).Scale;
        var grow = Motion.Tween(0.6, 1, 80, 420, Motion.Back);
        seal.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        seal.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        SealRing.BeginAnimation(Shape.StrokeDashOffsetProperty, Motion.Tween(RingDash, 0, 120, 520, Motion.InOut));
        SealCheck.BeginAnimation(Shape.StrokeDashOffsetProperty, Motion.Tween(CheckDash, 0, 420, 300));
        Motion.FadeIn(SalePaper, 300, 360);
        Motion.FadeIn(SaleButtons, 500, 360);
        Motion.FadeIn(SalePrintNote, 650, 360);
        Motion.FadeIn(SaleSyncNote, 750, 360);

        var scale = Seal.ActualWidth > 0 ? Seal.ActualWidth / 88 : 1;
        for (var i = 0; i < 6; i++)
        {
            var spark = new Grid { Width = 16, Height = 16, Margin = new Thickness(-8, -8, 0, 0), Opacity = 0, IsHitTestVisible = false };
            var glow = new Ellipse();
            glow.SetResourceReference(Shape.FillProperty, "Brush.GoldGlow");
            var core = new Ellipse { Width = 6, Height = 6 };
            core.SetResourceReference(Shape.FillProperty, "Brush.GoldLight");
            spark.Children.Add(glow);
            spark.Children.Add(core);
            Sparks.Children.Add(spark);
            var angle = (-Math.PI / 2) + ((i - 2.5) * 0.5);
            var move = Motion.Parts(spark).Move;
            var delay = 520 + (i * 50);
            move.BeginAnimation(TranslateTransform.XProperty, Motion.Tween(Math.Cos(angle) * 32 * scale, Math.Cos(angle) * 68 * scale, delay, 1000));
            move.BeginAnimation(TranslateTransform.YProperty, Motion.Tween(Math.Sin(angle) * 32 * scale, (Math.Sin(angle) * 68 * scale) - (8 * scale), delay, 1000));
            Motion.Flash(spark, 1, 320, 680, delay);
        }
    }

    private void StartNewOrder()
    {
        MethodPicker.Reset();
        paid = null;
        printError = null;
        printStatus = null;
        CashInput.Text = "";
        UpdateOrder();
    }

    private AddResult AddProduct(ProductDto product)
    {
        if (paid is not null)
        {
            StartNewOrder();
        }

        var language = Context.Language;
        var name = ReceiptLayout.ProductName(product.NameEn, product.NameAr, language);
        var wasInCart = model.Cart.QuantityOf(product.Id);
        var result = model.Add(product);
        switch (result)
        {
            case AddResult.Added:
                AnimateAdded(product.Id, wasInCart == 0);
                break;
            case AddResult.OutOfStock:
                Warn(CafeteriaText.ItemOutOfStock.Format(language, name));
                break;
            case AddResult.NoMoreStock:
                Warn(CafeteriaText.NoMoreInStock.Format(language, name, NumberText.Format(product.Stock)));
                break;
            case AddResult.Inactive:
                Warn(CafeteriaText.ItemNotForSale.Format(language, name));
                break;
        }

        return result;
    }

    /// <summary>
    /// Luxe motion after an item went into the cart: a new line slides in from the items with an aqua light that fades
    /// (and scrolls into view), or the line's quantity nods; the tile's ×N badge pops in or bumps.
    /// </summary>
    private void AnimateAdded(int productId, bool newLine)
    {
        if (Motion.IsReduced)
        {
            return;
        }

        _ = Dispatcher.InvokeAsync(
            () =>
            {
                if (model.Cart.Find(productId) is { } line && LineList.ItemContainerGenerator.ContainerFromItem(line) is ContentPresenter row)
                {
                    if (newLine)
                    {
                        Motion.SlideIn(row, -46, 40, 360);
                        if (TemplatePart<UIElement>(row, "Highlight") is { } light)
                        {
                            Motion.Flash(light, 1, 80, 1200, 60);
                        }

                        row.BringIntoView();
                    }
                    else if (TemplatePart<UIElement>(row, "QuantityText") is { } quantity)
                    {
                        Motion.Bump(quantity, 1.35, 100, 300);
                    }
                }

                if (model.Tiles.FirstOrDefault(t => t.Id == productId) is { } tile
                    && TileList.ItemContainerGenerator.ContainerFromItem(tile) is ContentPresenter cell
                    && TemplatePart<UIElement>(cell, "Badge") is { } badge)
                {
                    if (newLine)
                    {
                        Motion.Enter(badge, 40, 0.3, 320);
                    }
                    else
                    {
                        Motion.Bump(badge, 1.25, 90, 300);
                    }
                }
            },
            DispatcherPriority.Loaded);
    }

    /// <summary>A named element of an item's data template.</summary>
    private static T? TemplatePart<T>(ContentPresenter presenter, string name)
        where T : class =>
        presenter.ContentTemplate?.FindName(name, presenter) as T;

    private void Warn(string message)
    {
        // Luxe sounds: two low clicks (never in the smoke screenshots; muted with the Sound button).
        SoundService.Play(UiSound.Error);
        Context.Ui.Toast(message, ToastKind.Warning);
    }

    private async Task HandleScanAsync(string code)
    {
        try
        {
            var outcome = await model.ScanAsync(code).ConfigureAwait(true);
            if (outcome.Product is null)
            {
                Warn(CafeteriaText.UnknownBarcode.Format(Context.Language, code));
                return;
            }

            if (paid is not null)
            {
                // The scan was counted on the old order's view model state; show the new order.
                paid = null;
                printError = null;
                printStatus = null;
                CashInput.Text = "";
            }

            var name = ReceiptLayout.ProductName(outcome.Product.NameEn, outcome.Product.NameAr, Context.Language);
            switch (outcome.Result)
            {
                case AddResult.Added:
                    AnimateAdded(outcome.Product.Id, model.Cart.QuantityOf(outcome.Product.Id) == 1);
                    break;
                case AddResult.OutOfStock:
                    Warn(CafeteriaText.ItemOutOfStock.Format(Context.Language, name));
                    break;
                case AddResult.NoMoreStock:
                    Warn(CafeteriaText.NoMoreInStock.Format(Context.Language, name, NumberText.Format(outcome.Product.Stock)));
                    break;
                case AddResult.Inactive:
                    Warn(CafeteriaText.ItemNotForSale.Format(Context.Language, name));
                    break;
            }

            UpdateOrder();
        }
#pragma warning disable CA1031 // A failed lookup must not stop the till: show it and go on.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }
    }

    private async Task ChargeAsync()
    {
        var due = model.AmountDue;
        decimal? cash = null;
        model.PaymentMethodId = MethodPicker.MethodId;
        if (MethodPicker.IsCash && CashInput.Text.Trim().Length > 0)
        {
            cash = Money.Parse(due.Currency, CashInput.Text);
            if (cash is null || cash < due.Amount)
            {
                UpdateChange();
                CashInput.Focus();
                return;
            }
        }

        var outcome = await Context.Ui.RunBusyAsync(() => model.ChargeAsync(cash), CafeteriaText.Charging).ConfigureAwait(true);
        if (outcome.Receipt is { } receipt)
        {
            paid = receipt;
            printError = null;
            printStatus = Context.IsSample ? CafeteriaText.SampleNotPrinted : CafeteriaText.Printing;
            CashInput.Text = "";
            UpdateOrder();
            SoundService.Play(UiSound.Sale);
            ShowPaid(receipt, animate: true);
            await Dispatcher.Yield(DispatcherPriority.Background);
            Print(receipt);
            return;
        }

        if (outcome.Shortages.Count > 0)
        {
            SoundService.Play(UiSound.Error);
            await ShowShortagesAsync(outcome.Shortages).ConfigureAwait(true);
        }
        else if (outcome.Error is TaskCanceledException)
        {
            await Context.Ui.ShowMessageAsync(CafeteriaText.ChargeTimeoutTitle, CafeteriaText.ChargeTimeoutText).ConfigureAwait(true);
        }
        else if (outcome.Error is { } error)
        {
            Context.Ui.ShowError(error);
        }
    }

    private void Print(ReceiptDto receipt)
    {
        if (Context.IsSample)
        {
            return;
        }

        try
        {
            printer.Print(ReceiptLayout.ForSale(receipt, Context.Language, MethodName(receipt), ExchangeRates.Current.RoundingStep), Context.Station.PrinterName);
            printStatus = CafeteriaText.ReceiptPrinted;
            printError = null;
        }
        catch (ReceiptPrintException ex)
        {
            printError = ex.Text.For(Context.Language) + (ex.Detail is { Length: > 0 } detail ? " " + detail : "");
            Context.Ui.Toast(CafeteriaText.PrintFailedDetail.Format(Context.Language, printError), ToastKind.Error);
        }

        if (paid is not null)
        {
            ShowPaid(paid);
        }
    }

    private async Task ShowShortagesAsync(IReadOnlyList<Shortage> shortages)
    {
        var language = Context.Language;
        var list = new StackPanel();
        foreach (var shortage in shortages)
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var detail = new TextBlock
            {
                Text = BidiText.FixNumbers(CafeteriaText.ShortageDetail.Format(language, NumberText.Format(shortage.InCart), NumberText.Format(shortage.Available)), language),
                FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0),
            };
            detail.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Bad");
            DockPanel.SetDock(detail, Dock.Right);
            var name = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Left, TextTrimming = TextTrimming.CharacterEllipsis };
            name.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text");
            BidiText.SetText(name, ReceiptLayout.ProductName(shortage.NameEn, shortage.NameAr, language));
            row.Children.Add(detail);
            row.Children.Add(name);
            list.Children.Add(row);
        }

        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = CafeteriaText.NotEnoughStockTitle,
            Message = CafeteriaText.NotEnoughStockText,
            Content = list,
            PrimaryText = CommonText.Ok,
            SecondaryText = null,
        }).ConfigureAwait(true);
    }

    private async Task ReloadProductAsync(int productId)
    {
        if (!loaded)
        {
            return;
        }

        try
        {
            model.ApplyProduct(await Context.Api.GetProductAsync(productId).ConfigureAwait(true));
        }
#pragma warning disable CA1031 // A live refresh that fails is caught up by the next one or the next page visit.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }

    private async Task RefreshShiftQuietlyAsync()
    {
        if (!loaded)
        {
            return;
        }

        try
        {
            await model.RefreshShiftAsync().ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Same as above.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }

    // Barcode scanner: a keyboard wedge on the whole window, active while this screen is visible.

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (Context.IsSample || window is not null)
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

    /// <summary>The scanner counts while this screen shows and the typing is not going into a dialog's field.</summary>
    private bool ScannerActive()
    {
        if (!IsVisible || !loaded)
        {
            return false;
        }

        return Keyboard.FocusedElement is not (TextBoxBase or PasswordBox) || IsAncestorOf((DependencyObject)Keyboard.FocusedElement);
    }

    private void OnWindowTextInput(object sender, TextCompositionEventArgs e)
    {
        if (!ScannerActive())
        {
            return;
        }

        if (wedge.Feed(e.Text, e.Timestamp))
        {
            beforeScan = Keyboard.FocusedElement is TextBox box ? (box, box.Text, box.CaretIndex) : null;
        }
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || !ScannerActive())
        {
            return;
        }

        var code = wedge.Complete(e.Timestamp);
        if (code is null)
        {
            return;
        }

        // A scan: take back what the scanner typed into a text box, then add the item.
        e.Handled = true;
        if (beforeScan is { } before)
        {
            before.Box.Text = before.Text;
            before.Box.CaretIndex = Math.Min(before.Caret, before.Text.Length);
        }

        beforeScan = null;
        _ = HandleScanAsync(code);
    }

    // Controls

    private void OnTilesSizeChanged(object sender, SizeChangedEventArgs e) =>
        TileColumns = Math.Clamp((int)(e.NewSize.Width / MinTileWidth), 2, 8);

    private void OnTileClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: ProductTile tile } button && AddProduct(tile.Product) != AddResult.Added)
        {
            // Cannot be sold now (out of stock, no more in stock, not for sale): the tile shakes and its red ring flashes.
            Motion.Shake(button, 0, 8, 600, 3);
            if (button.Template?.FindName("PART_BadRing", button) is UIElement ring)
            {
                Motion.Flash(ring, 1, 80, 900);
            }
        }
    }

    /// <summary>A soft aqua ripple spreads from the finger (or the mouse) over the tile, 520 ms.</summary>
    private void OnTilePointerDown(object sender, MouseButtonEventArgs e)
    {
        if (Motion.IsReduced || sender is not Button button
            || button.Template?.FindName("PART_Ripple", button) is not Ellipse ripple || ripple.Parent is not Canvas canvas)
        {
            return;
        }

        var at = e.GetPosition(canvas);
        Canvas.SetLeft(ripple, at.X - (ripple.Width / 2));
        Canvas.SetTop(ripple, at.Y - (ripple.Height / 2));
        var scale = Motion.Parts(ripple).Scale;
        var grow = Motion.Tween(1, 14, 0, 520);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        ripple.BeginAnimation(OpacityProperty, Motion.Tween(0.9, 0, 0, 520));
    }

    private void OnCategoryChecked(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: CategoryTab tab })
        {
            model.CategoryId = tab.Id;
        }
    }

    private void OnSearchChanged(object? sender, EventArgs e) => model.Search = SearchInput.Text;

    /// <summary>Enter in the search box with a whole barcode (typed by hand) adds the item.</summary>
    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        var text = SearchInput.Text.Trim();
        if (e.Key != Key.Enter || text.Length == 0)
        {
            return;
        }

        if (model.Products.FirstOrDefault(p => string.Equals(p.Barcode, text, StringComparison.Ordinal)) is { } product)
        {
            e.Handled = true;
            SearchInput.Text = "";
            model.Search = "";
            _ = AddProduct(product);
        }
    }

    private void OnDecreaseClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: CartLine line })
        {
            model.Cart.Decrease(line);
        }
    }

    private void OnIncreaseClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: CartLine line })
        {
            if (model.Cart.Increase(line))
            {
                AnimateAdded(line.ProductId, newLine: false);
            }
            else
            {
                Warn(CafeteriaText.NoMoreInStock.Format(Context.Language, line.Name, NumberText.Format(line.Product.Stock)));
            }
        }
    }

    private async void OnClearClick(object sender, RoutedEventArgs e)
    {
        if (model.Cart.IsEmpty)
        {
            return;
        }

        if (await Context.Ui.ConfirmAsync(CafeteriaText.ClearOrderTitle, CafeteriaText.ClearOrderText, CommonText.Clear, danger: true).ConfigureAwait(true))
        {
            model.Cart.Clear();
            CashInput.Text = "";
        }
    }

    private void OnQuickCashClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: QuickCash quick })
        {
            CashInput.Text = quick.Text;
            CashInput.CaretIndex = CashInput.Text.Length;
        }
    }

    /// <summary>Dollars or pounds: the cash typed so far was in the other currency, so it is cleared.</summary>
    private void OnCurrencyChanged(object? sender, EventArgs e)
    {
        if (model.PayCurrency == CurrencyInput.Currency)
        {
            return;
        }

        model.PayCurrency = CurrencyInput.Currency;
        CashInput.Text = "";
        UpdateOrder();
    }

    private void OnCashChanged(object sender, TextChangedEventArgs e) => UpdateChange();

    private async void OnChargeClick(object sender, RoutedEventArgs e)
    {
        try
        {
            await ChargeAsync().ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Show any failure; the cart stays as it was.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }
    }

    private void OnReprintClick(object sender, RoutedEventArgs e)
    {
        if (model.LastReceipt is { } receipt)
        {
            printStatus = CafeteriaText.Printing;
            printError = null;
            Print(receipt);
        }
    }

    private void OnNewOrderClick(object sender, RoutedEventArgs e)
    {
        StartNewOrder();
        if (!Context.IsSample)
        {
            SearchInput.Focus();
        }
    }
}
