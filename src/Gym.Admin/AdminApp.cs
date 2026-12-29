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
/// The Admin app for the shared shell: name, default station name, the sidebar pages (in order; since v0.8 part 4 in
/// Gym.AdminPages, <see cref="AdminPages"/>, shared with the Reception app's Management group) and the smoke states.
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

        // v0.8: the ZKTeco reader at the admin desk, opened only to enrol a staff finger (the kiosk window may hold it).
        FingerprintReader = Gym.UI.Hardware.FingerprintReaderUse.OnDemand,
        // v0.8 (owner, 2026-12-09): the sidebar in collapsible groups, in the owner's order (AdminNav). v0.8 part 4: the pages
        // live in Gym.AdminPages, shared with the Reception app's Management group.
        Pages = AdminPages.All,
        TextAssemblies = [typeof(AdminPages).Assembly],

        // H2: the sidebar shows only the pages the login may open (docs/PLAN.md "Dynamic staff, lists and network (H2)").
        CanOpenPage = AdminAccess.CanOpen,

        // The day's first opening: who attends without renewing.
        DailyNotice = UnpaidVisitsNotice.Source,

        // Smoke screenshots only: the dialogs and the warning states, so CI shows them too.
        SmokeStates =
        [
            new("members-edit", "members", view => Open(() => ((MembersPage)view).EditForSmoke())),
            new("cafeteria-items-stock", "cafeteria-items", view => Open(() => ((CafeteriaItemsPage)view).StockForSmoke())),
            new("cafeteria-items-edit", "cafeteria-items", view => Open(() => ((CafeteriaItemsPage)view).EditForSmoke())),
            new("staff-edit", "staff", view => Open(() => ((StaffPage)view).EditSelectedForSmoke())),
            new("staff-rating", "staff", view => Open(() => ((StaffPage)view).RateSelectedForSmoke())),
            new("reports-attendance", "reports", view => ((ReportsPage)view).ShowForSmokeAsync(sales: false)),
            new("reports-sales", "reports", view => ((ReportsPage)view).ShowForSmokeAsync(sales: true)),
            new("dashboard-backup-warning", "dashboard", view => ((DashboardPage)view).ShowBackupFailureForSmokeAsync()),

            // Local-first sync: the alerts from the stations (owner's conflict rules) and a member's change log.
            new("dashboard-alerts", "dashboard", view => ((DashboardPage)view).ShowAlertsForSmokeAsync()),
            new("members-refund", "members", view => Open(() => ((MembersPage)view).RefundForSmoke())),
            new("members-change-log", "members", view => Open(() => ((MembersPage)view).ChangeLogForSmoke())),
            new("unpaid-visits-notice", UnpaidVisitsPage.Id, view => ((UnpaidVisitsPage)view).ShowNoticeForSmokeAsync()),
            new("backups-failed", "backups", _ => Task.CompletedTask),
            new("settings-rules", "settings", view => Open(() => ((SettingsPage)view).ShowSectionForSmoke(SettingsSection.Rules))),
            new("settings-system", "settings", view => Open(() => ((SettingsPage)view).ShowSectionForSmoke(SettingsSection.System))),
            new("settings-updates", "settings", view => ((SettingsPage)view).ShowUpdatesForSmokeAsync()),
            new("settings-updates-no-connection", "settings", view => ((SettingsPage)view).ShowUpdateStateForSmokeAsync(api => api.SimulateUpdate(null, "update_no_connection"))),
            new("settings-updates-not-approved", "settings", view => ((SettingsPage)view).ShowUpdateStateForSmokeAsync(api => api.SimulateUpdate("0.9.0", approved: false))),
            new("settings-updates-downloading", "settings", view => ((SettingsPage)view).ShowUpdateStateForSmokeAsync(api => api.SimulateDownload(196_000_000, 441_000_000))),
            new("settings-updates-unfinished", "settings", view => ((SettingsPage)view).ShowUpdateStateForSmokeAsync(api => api.SimulateUnfinishedDownload())),

            // HR (H1): the HR pages' dialogs and states.
            .. AdminHr.SmokeStates,

            // Finance (H1): the finance pages' dialogs and states.
            .. AdminFinance.SmokeStates,

            // Accounting (A1): cash boxes, vouchers, suppliers, bills, debts, warehouses, section profit, month close, setup.
            .. AdminAccounting.SmokeStates,

            // H2: permissions, lists, custom fields, pay rules, weekly report, deleted staff and members, the sidebar.
            .. AdminH2.SmokeStates,

            // Documents & contracts (H3): the editor, history, print previews, contracts in every state, signing, acceptances.
            .. AdminDocuments.SmokeStates,

            // Messages (v0.9): sending, templates and the letter, automatic messages, the log, the settings, the first state.
            .. AdminMessages.SmokeStates,

            // v0.8: the sidebar with another group opened by a click (Payroll & finance over the dashboard), and Reset data:
            // the confirm dialog, a wrong password, the result (the sample keeps its data).
            new("sidebar-group-open", "dashboard", view => AdminNav.OpenGroupForSmokeAsync(view, AdminNav.Finance.Id)),
            new("reset-data-confirm", ResetDataPage.Id, view => Open(((ResetDataPage)view).ConfirmForSmoke)),
            new("reset-data-wrong-password", ResetDataPage.Id, view => ((ResetDataPage)view).WrongPasswordForSmokeAsync()),
            new("reset-data-done", ResetDataPage.Id, view => ((ResetDataPage)view).DoneForSmokeAsync()),

            // v0.8 part 2: plans in days, the Add plan dialog with a 7-day plan typed in.
            new("plans-add-days", "plans", view => Open(((PlansPage)view).AddForSmoke)),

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
            .. AdminAccounting.SypStates,
            .. AdminH2.SypStates,
            new("settings-switch-usd", "settings", view => ((SettingsPage)view).OpenSwitchForSmokeAsync(Currency.Usd, "11600")),
            new("settings-usd-again", "settings", view => ((SettingsPage)view).SwitchForSmokeAsync(Currency.Usd)),
            .. AdminFinance.LastStates,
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
