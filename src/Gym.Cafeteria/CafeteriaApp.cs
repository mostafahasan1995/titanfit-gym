using Gym.Cafeteria.Pages;
using Gym.Cafeteria.Receipts;
using Gym.Contracts;
using Gym.Domain;
using Gym.Infrastructure.Persistence;
using Gym.Station;
using Gym.UI;
using Gym.UI.Shell;

namespace Gym.Cafeteria;

/// <summary>
/// The Cafeteria app for the shared shell: name, default station name and the sidebar pages (in order).
/// To add a page: a PageView in Pages/, its strings in CafeteriaText, one line below. The smoke screenshots pick it up.
/// Hardware: a USB barcode scanner in keyboard mode (no driver) and any Windows printer for the receipts
/// (<see cref="IReceiptPrinter"/>; ESC/POS can come once the printer model is known).
/// </summary>
internal static class CafeteriaApp
{
    private static readonly PreviewReceiptPrinter SamplePrinter = new();
    private static readonly WindowsReceiptPrinter WindowsPrinter = new();

    public static AppDefinition Definition { get; } = new()
    {
        App = GymApp.Cafeteria,
        AppName = CafeteriaText.AppName,
        NavLabel = CafeteriaText.NavLabel,
        DefaultStationName = "Cafeteria 1",

        // Luxe design: the sale / error sounds and the Sound / Muted button in the header.
        HasSounds = true,
        // H2 stage 2: the sidebar shows the pages the login's permissions allow (and follows a live change).
        Pages =
        [
            new("cashier", UiIcons.Cart, CafeteriaText.Cashier, context => new CashierPage(context))
            {
                Title = CafeteriaText.CashierTitle,
                Permission = PermissionNames.CafeteriaSell,
            },
            new("stock", UiIcons.Box, CafeteriaText.Stock, context => new StockPage(context)) { Permission = PermissionNames.CafeteriaStock },

            // H2: the stock count (needs the server; selling goes on offline).
            new("stock-count", UiIcons.Barcode, CafeteriaStationText.StockCount, context => new StockCountPage(context))
            {
                Permission = PermissionNames.CafeteriaStockCount,
            },
            new("shift-close", UiIcons.Clock, CafeteriaText.ShiftClose, context => new ShiftClosePage(context)) { Permission = PermissionNames.CafeteriaSell },
            new("receipts", UiIcons.Receipt, CafeteriaText.Receipts, context => new ReceiptsPage(context))
            {
                Title = CafeteriaText.ReceiptsTitle,
                Permission = PermissionNames.CafeteriaSell,
            },
        ],

        // H2: the sample cashier may count stock (the manager ticked it for him), so the screenshots show the stock count.
        SampleSetup = api => api.SetStaffPermissionsAsync(
            4, new SetStaffPermissionsRequest([new PermissionOverrideDto(PermissionNames.CafeteriaStockCount, true)])),

        // Extra screenshots (sample data): a sale just paid (in dollars, then in pounds), the stock that cannot go below
        // zero, the shift report, a receipt paid in pounds, and last the exchange rate warnings (they stay on).
        SmokeStates =
        [
            new("cashier-paid", "cashier", view => ((CashierPage)view).ChargeForScreenshotAsync()),
            new("cashier-syp", "cashier", view => ((CashierPage)view).PayInSypForScreenshotAsync()),
            new("cashier-paid-syp", "cashier", view => ((CashierPage)view).ChargeInSypForScreenshotAsync()),
            new("stock-adjust", "stock", view => ((StockPage)view).OpenAdjustForScreenshotAsync()),
            new("shift-report", "shift-close", view => ((ShiftClosePage)view).OpenReportForScreenshot()),
            new("receipts-syp", "receipts", view => ((ReceiptsPage)view).ShowSypSaleForScreenshotAsync()),
            // H2 stage 2: paid by card, the stock count (typing on the keypad, the differences, applying, the past counts, starting
            // one), the shift closed offline and its report.
            new("cashier-card", "cashier", view => ((CashierPage)view).PayByCardForScreenshotAsync()),
            new("stock-count-keypad", "stock-count", view => ((StockCountPage)view).TypeSampleAsync()),
            new("stock-count-differences", "stock-count", view => ((StockCountPage)view).ShowDifferencesSampleAsync()),
            new("stock-count-apply", "stock-count", view => ((StockCountPage)view).ShowApplySampleAsync()),
            new("stock-count-history", "stock-count", view => ((StockCountPage)view).ShowHistorySampleAsync()),
            new("stock-count-start", "stock-count", view => ((StockCountPage)view).ShowStartSampleAsync()),
            new("shift-closed-offline", "shift-close", view => ((ShiftClosePage)view).ShowClosedOfflineSampleAsync(report: false)),
            new("shift-report-offline", "shift-close", view => ((ShiftClosePage)view).ShowClosedOfflineSampleAsync(report: true)),
            new("cashier-rate-stale", "cashier", view => ((CashierPage)view).ShowRateStateForScreenshotAsync(ExchangeRateState.Stale)),
            new("cashier-no-rate", "cashier", view => ((CashierPage)view).ShowRateStateForScreenshotAsync(ExchangeRateState.None)),

            // Last: the admin switched the prices to Syrian pounds. Pounds only; past sales keep their dollars.
            new("cashier-syp-mode", "cashier", view => ((CashierPage)view).ShowSypModeForScreenshotAsync()),
            new("cashier-paid-syp-mode", "cashier", view => ((CashierPage)view).ChargeForScreenshotAsync()),
            new("stock-syp-mode", "stock", _ => Task.CompletedTask),
            new("shift-close-syp-mode", "shift-close", _ => Task.CompletedTask),
            new("receipts-syp-mode", "receipts", _ => Task.CompletedTask),
        ],
        SelfTestChecks = CafeteriaSelfTest.Checks,

        // Local-first (owner, 2026-12-01): this PC works on its own encrypted copy, also when the server cannot be reached.
        OpenLocalFirst = settings => StationApp.Open(settings.ServerUri, ModelScope.Cafeteria),
    };

    /// <summary>The receipt printer: nothing is printed in the smoke screenshots (no hardware in CI).</summary>
    public static IReceiptPrinter PrinterFor(PageContext context) => context.IsSample ? SamplePrinter : WindowsPrinter;
}
