using System.Windows;
using System.Windows.Media;
using Gym.Admin.Pages;
using Gym.UI;
using Gym.UI.Shell;

namespace Gym.Admin;

/// <summary>The names of the Admin sidebar groups and the clearer page names (v0.8, owner 2026-12-09).</summary>
public static class NavText
{
    public static LocalText Home { get; } = new("Home", "الرئيسية");

    public static LocalText Members { get; } = new("Members & subscriptions", "الأعضاء والاشتراكات");

    public static LocalText Staff { get; } = new("Staff", "الموظفون");

    public static LocalText Finance { get; } = new("Payroll & finance", "الرواتب والمالية");

    public static LocalText Accounting { get; } = new("Accounting", "المحاسبة");

    public static LocalText Cafeteria { get; } = new("Cafeteria & stock", "الكافتيريا والمخزون");

    public static LocalText Reports { get; } = new("Reports", "التقارير");

    public static LocalText Settings { get; } = new("Settings", "الإعدادات");

    // Clearer page names in the sidebar.

    /// <summary>The Settings page (currency and exchange rate, gym rules, server): its sidebar name.</summary>
    public static LocalText CurrencyRate { get; } = new("Currency & exchange rate", "العملة وسعر الصرف");

    /// <summary>The Settings page's title in the header (it also has the gym rules and the server part).</summary>
    public static LocalText CurrencyRateTitle { get; } = new("Currency, rate and gym rules", "العملة وسعر الصرف وقواعد النادي");

    public static LocalText BonusesDeductions { get; } = new("Bonuses & deductions", "المكافآت والخصومات");

    public static LocalText ItemsStock { get; } = new("Items & stock", "الأصناف والمخزون");

    public static LocalText DocumentTemplates { get; } = new("Document templates", "نماذج الوثائق");

    public static LocalText DocumentAcceptances { get; } = new("Document acceptances", "موافقات الوثائق");
}

/// <summary>A sidebar group and its pages (ids) in order.</summary>
internal sealed record NavSection(NavGroup Group, IReadOnlyList<string> Pages);

/// <summary>
/// The Admin sidebar in collapsible groups (v0.8, owner 2026-12-09; docs/PLAN.md "v0.8 (owner, 2026-12-09)"), in the
/// owner's order. Every Admin page is in one group; the pages the owner did not name sit where they fit (overtime with the
/// staff, the pay rules with payroll, custom fields and document acceptances with the settings). The shell shows one
/// group open at a time (<see cref="SidebarLayout"/>); <see cref="AdminAccess"/> hides the pages a login may not open.
/// </summary>
internal static class AdminNav
{
    /// <summary>A house (the Home group).</summary>
    public static Geometry HomeIcon { get; } = Make("M3.5,11 L12,4 L20.5,11 M6,9.2 V19.5 H18 V9.2 M10,19.5 V14 H14 V19.5");

    public static NavGroup Home { get; } = new("home", NavText.Home, HomeIcon);

    public static NavGroup Members { get; } = new("members", NavText.Members, UiIcons.Users);

    public static NavGroup Staff { get; } = new("staff", NavText.Staff, UiIcons.Staff);

    public static NavGroup Finance { get; } = new("finance", NavText.Finance, FinanceIcons.Wallet);

    /// <summary>A1: cash boxes, vouchers, suppliers, bills, debts, warehouses, section profit, month close, setup.</summary>
    public static NavGroup Accounting { get; } = new("accounting", NavText.Accounting, AccountingIcons.Calculator);

    public static NavGroup Cafeteria { get; } = new("cafeteria", NavText.Cafeteria, UiIcons.Cart);

    public static NavGroup Reports { get; } = new("reports", NavText.Reports, UiIcons.Reports);

    /// <summary>v0.9: messages to the members' phones.</summary>
    public static NavGroup Messages { get; } = new("messages", MessagesText.Group, MessageIcons.Bubble);

    public static NavGroup Settings { get; } = new("settings", NavText.Settings, UiIcons.Settings);

    /// <summary>The groups top to bottom with their pages in order (page ids).</summary>
    public static IReadOnlyList<NavSection> Layout { get; } =
    [
        new(Home, ["dashboard"]),
        new(Members, ["members", UnpaidVisitsPage.Id, "plans"]),
        new(Staff, ["staff", "positions", "schedule", "attendance", "overtime", "leave", AdminDocuments.ContractsId]),
        new(Finance, ["payroll", "pay-adjustments", "pay-rules", "penalties", "expenses", "profit"]),
        new(Accounting, AdminAccounting.Order),
        new(Cafeteria, ["cafeteria-items"]),
        new(Reports, ["reports", "weekly-report"]),
        new(Messages, AdminMessages.Order),
        new(Settings, ["settings", "permissions", "lists", "custom-fields", AdminDocuments.TemplatesId, AdminDocuments.AcceptancesId, "backups", ResetDataPage.Id]),
    ];

    /// <summary>
    /// The pages in the sidebar order, each with its group and, where the owner asked for clearer names, its new name.
    /// Throws when a page is in no group or a group names a page that does not exist (the unit tests run it).
    /// </summary>
    public static IReadOnlyList<ShellPage> Arrange(IReadOnlyList<ShellPage> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);
        var byId = pages.ToDictionary(p => p.Id, StringComparer.Ordinal);
        var placed = Layout.SelectMany(g => g.Pages).ToList();
        var missing = pages.Select(p => p.Id).Except(placed, StringComparer.Ordinal).ToList();
        if (missing.Count > 0)
        {
            throw new InvalidOperationException("Admin pages without a sidebar group: " + string.Join(", ", missing));
        }

        var unknown = placed.Where(id => !byId.ContainsKey(id)).ToList();
        if (unknown.Count > 0 || placed.Count != placed.Distinct(StringComparer.Ordinal).Count())
        {
            throw new InvalidOperationException("The sidebar groups name unknown or repeated pages: " + string.Join(", ", unknown));
        }

        return Layout
            .SelectMany(g => g.Pages.Select(id => Rename(byId[id]) with { Group = g.Group }))
            .ToList();
    }

    /// <summary>The group a page is in (null for an unknown page).</summary>
    public static NavGroup? GroupOf(string pageId) => Layout.FirstOrDefault(g => g.Pages.Contains(pageId, StringComparer.Ordinal))?.Group;

    /// <summary>Smoke screenshots: opens a group as a click on its header does (the page on screen stays).</summary>
    public static Task OpenGroupForSmokeAsync(FrameworkElement view, string groupId)
    {
        ArgumentNullException.ThrowIfNull(view);
        DependencyObject? node = view;
        while (node is not null and not AppShell)
        {
            node = VisualTreeHelper.GetParent(node) ?? LogicalTreeHelper.GetParent(node);
        }

        if (node is AppShell shell && shell.OpenGroup != groupId)
        {
            shell.ToggleGroup(groupId);
        }

        return Task.CompletedTask;
    }

    private static ShellPage Rename(ShellPage page) => page.Id switch
    {
        "settings" => page with { Label = NavText.CurrencyRate, Title = NavText.CurrencyRateTitle },
        "pay-adjustments" => page with { Label = NavText.BonusesDeductions },
        "cafeteria-items" => page with { Label = NavText.ItemsStock },
        AdminDocuments.TemplatesId => page with { Label = NavText.DocumentTemplates, Title = null },
        AdminDocuments.AcceptancesId => page with { Label = NavText.DocumentAcceptances },
        _ => page,
    };

    private static Geometry Make(string pathData)
    {
        var geometry = Geometry.Parse(pathData);
        geometry.Freeze();
        return geometry;
    }
}
