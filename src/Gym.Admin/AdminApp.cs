using System.Windows;
using Gym.Admin.Kiosk;
using Gym.Admin.Pages;
using Gym.Admin.Reminder;
using Gym.Client.Sample;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Shell;

namespace Gym.Admin;

/// <summary>
/// The Admin app for the shared shell: name, default station name and the sidebar pages (in order).
/// To add a page: a PageView in Pages/, its strings in AdminText, one line below. The smoke screenshots pick it up.
/// </summary>
internal static class AdminApp
{
    public static AppDefinition Definition { get; } = new()
    {
        App = GymApp.Admin,
        AppName = AdminText.AppName,
        NavLabel = AdminText.NavLabel,
        DefaultStationName = "Admin PC",

        // The amber "today's rate is missing" banner (prices in dollars) stays in the Admin app only; it points to Settings.
        ShowsRateBanner = true,
        Pages =
        [
            new("dashboard", UiIcons.Dashboard, AdminText.Dashboard, context => new DashboardPage(context)),
            new("members", UiIcons.Users, AdminText.Members, context => new MembersPage(context)),
            new("plans", UiIcons.Tag, AdminText.Plans, context => new PlansPage(context)),
            new("cafeteria-items", UiIcons.Box, AdminText.CafeteriaItems, context => new CafeteriaItemsPage(context)),
            new("settings", UiIcons.Settings, AdminText.Settings, context => new SettingsPage(context)),
            new("reports", UiIcons.Reports, AdminText.Reports, context => new ReportsPage(context)),
            new("backups", UiIcons.Database, AdminText.Backups, context => new BackupsPage(context)),

            // HR (H1): staff, positions and shifts, schedule, attendance, overtime, leave (the "HR" group of the sidebar).
            .. AdminHr.Pages,

            // Finance (H1): penalties, bonuses and deductions, payroll, expenses, profit (the "Finance" group); H2: pay rules, weekly report.
            .. AdminFinance.Pages,
            .. AdminH2.FinancePages,

            // H2 Setup: permissions, lists, custom fields (the "Setup" group).
            .. AdminH2.SetupPages,

            // Documents & contracts (H3): templates, staff contracts, acceptances (the "Documents & contracts" group).
            .. AdminDocuments.Pages,
        ],

        // H2: the sidebar shows only the pages the login may open (docs/PLAN.md "Dynamic staff, lists and network (H2)").
        CanOpenPage = AdminAccess.CanOpen,

        // Smoke screenshots only: the dialogs and the warning states, so CI shows them too.
        SmokeStates =
        [
            new("members-edit", "members", view => Open(() => ((MembersPage)view).EditForSmoke())),
            new("cafeteria-items-stock", "cafeteria-items", view => Open(() => ((CafeteriaItemsPage)view).StockForSmoke())),
            new("staff-edit", "staff", view => Open(() => ((StaffPage)view).EditSelectedForSmoke())),
            new("staff-rating", "staff", view => Open(() => ((StaffPage)view).RateSelectedForSmoke())),
            new("reports-attendance", "reports", view => ((ReportsPage)view).ShowForSmokeAsync(sales: false)),
            new("reports-sales", "reports", view => ((ReportsPage)view).ShowForSmokeAsync(sales: true)),
            new("dashboard-backup-warning", "dashboard", view => ((DashboardPage)view).ShowBackupFailureForSmokeAsync()),

            // Local-first sync: the alerts from the stations (owner's conflict rules) and a member's change log.
            new("dashboard-alerts", "dashboard", view => ((DashboardPage)view).ShowAlertsForSmokeAsync()),
            new("members-change-log", "members", view => Open(() => ((MembersPage)view).ChangeLogForSmoke())),
            new("backups-failed", "backups", _ => Task.CompletedTask),
            new("settings-rules", "settings", view => Open(() => ((SettingsPage)view).ShowSectionForSmoke(SettingsSection.Rules))),
            new("settings-system", "settings", view => Open(() => ((SettingsPage)view).ShowSectionForSmoke(SettingsSection.System))),

            // HR (H1): the HR pages' dialogs and states.
            .. AdminHr.SmokeStates,

            // Finance (H1): the finance pages' dialogs and states.
            .. AdminFinance.SmokeStates,

            // H2: permissions, lists, custom fields, pay rules, weekly report, deleted staff and members, the sidebar.
            .. AdminH2.SmokeStates,

            // Documents & contracts (H3): the editor, history, print previews, contracts in every state, signing, acceptances.
            .. AdminDocuments.SmokeStates,

            // From here on the sample's exchange rate changes (the banner stays for the shots after them).
            new("settings-rate-none", "settings", view => ((SettingsPage)view).ShowRateStateForSmokeAsync(ExchangeRateState.None)),
            new("settings-rate-stale", "settings", view => ((SettingsPage)view).ShowRateStateForSmokeAsync(ExchangeRateState.Stale)),
            new("settings-rate-kept", "settings", view => ((SettingsPage)view).KeepForSmokeAsync()),

            // Last: the prices switch to Syrian pounds (conversion preview, then every page in pounds), and the way back.
            new("settings-switch-syp", "settings", view => ((SettingsPage)view).OpenSwitchForSmokeAsync(Currency.Syp)),
            new("settings-syp", "settings", view => ((SettingsPage)view).SwitchForSmokeAsync(Currency.Syp)),
            new("settings-rules-syp", "settings", view => Open(() => ((SettingsPage)view).ShowSectionForSmoke(SettingsSection.Rules))),
            new("dashboard-syp", "dashboard", _ => Task.CompletedTask),
            new("plans-syp", "plans", _ => Task.CompletedTask),
            new("cafeteria-items-syp", "cafeteria-items", _ => Task.CompletedTask),
            new("members-syp", "members", _ => Task.CompletedTask),
            new("reports-sales-syp", "reports", view => ((ReportsPage)view).ShowForSmokeAsync(sales: true)),
            .. AdminHr.SypStates,
            .. AdminFinance.SypStates,
            .. AdminH2.SypStates,
            new("settings-switch-usd", "settings", view => ((SettingsPage)view).OpenSwitchForSmokeAsync(Currency.Usd, "11600")),
            new("settings-usd-again", "settings", view => ((SettingsPage)view).SwitchForSmokeAsync(Currency.Usd)),
        ],

        // The daily 11:00 exchange rate reminder (Gym.Admin.exe --rate-reminder), at the bottom right of the screen.
        SmokeWindows =
        [
            new("rate-reminder", sample => ReminderForSmokeAsync(sample, update: false)),
            new("rate-reminder-update", sample => ReminderForSmokeAsync(sample, update: true)),

            // H1: the staff attendance kiosk on the server PC (Gym.Admin.exe --attendance-kiosk), filling the screen.
            .. AttendanceKioskSmoke.Windows,
        ],
        SelfTestChecks = AdminSelfTest.Checks,
    };

    private static Task Open(Action open)
    {
        open();
        return Task.CompletedTask;
    }

    /// <summary>The reminder on its own sample (prices in dollars, yesterday's rate), as the admin PC shows it after 11:00.</summary>
    private static async Task<FrameworkElement> ReminderForSmokeAsync(SampleGymApi sample, bool update)
    {
        var own = new SampleGymApi(sample.Today);
        own.SimulateExchangeRate(ExchangeRateState.Stale);
        var view = new RateReminderView(own, await own.GetRateReminderStatusAsync().ConfigureAwait(true), UiLanguage.Current);
        if (update)
        {
            view.FillUpdateForSmoke(SampleGymApi.UsernameFor(StaffRole.Admin), "11600");
        }

        return view;
    }
}
