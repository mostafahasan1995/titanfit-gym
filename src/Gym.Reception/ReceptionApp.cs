using System.Windows;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;
using Gym.Reception.Logic;
using Gym.Reception.Pages;
using Gym.Reception.Views;
using Gym.Infrastructure.Persistence;
using Gym.Station;
using Gym.UI;
using Gym.UI.Attendance;
using Gym.UI.Shell;

namespace Gym.Reception;

/// <summary>
/// The Reception app for the shared shell: name, default station name and the sidebar pages (in order).
/// To add a page: a PageView in Pages/, its strings in ReceptionText, one line below. The smoke screenshots pick it up,
/// and <see cref="AppDefinition.SmokeStates"/> adds screenshots of more states (other check-in results, a filled form, dialogs).
/// </summary>
internal static class ReceptionApp
{
    public static AppDefinition Definition { get; } = new()
    {
        App = GymApp.Reception,
        AppName = ReceptionText.AppName,
        NavLabel = ReceptionText.NavLabel,
        DefaultStationName = "Reception 1",

        // Luxe design: the granted / denied sounds and the Sound / Muted button in the header.
        HasSounds = true,

        // v0.8: the ZKTeco reader at reception (check-in, the staff kiosk, member enrolment), held while plugged in.
        FingerprintReader = Gym.UI.Hardware.FingerprintReaderUse.KeepOpen,

        // Touch screen, check-in read from a distance: drawn larger on big screens than the other apps.
        ScaleReference = UiScale.TouchReference,
        Pages =
        [
            new("check-in", UiIcons.Scan, ReceptionText.CheckIn, context => new CheckInPage(context)),
            new("new-member", UiIcons.UserPlus, ReceptionText.NewMember, context => new NewMemberPage(context)),
            new("members", UiIcons.Users, ReceptionText.Members, context => new MembersPage(context)) { Title = ReceptionText.MembersTitle },
            new("private-trainers", UiIcons.Dumbbell, ReceptionText.PrivateTrainers, context => new PrivateTrainersPage(context)),

            // H1: the staff attendance kiosk (every employee clocks in and out here, the receptionist too).
            new("staff-attendance", KioskIcons.Fingerprint, KioskText.Title, context => new StaffAttendancePage(context)),

            // v0.8 part 4 (owner, 2026-12-09): the Admin pages the manager gave this login, in the group إدارة / Management
            // (the Admin app's own pages, order and names; on the server's data; hidden when none is allowed).
            .. Gym.Admin.StationManagement.Pages,
        ],
        TextAssemblies = [typeof(Gym.Admin.StationManagement).Assembly],

        // H2 stage 2: the sidebar shows the pages the login's permissions allow (and follows a live change); a page that is
        // not allowed any more also says so in its place. v0.8 part 4: the Management pages by their Admin app permission.
        CanOpenPage = ReceptionPermissions.CanOpenPage,

        // H2: the sample receptionist may delete and restore members (the manager ticked it for her), so the screenshots
        // show Delete and Restore.
        SampleSetup = api => api.SetStaffPermissionsAsync(
            2, new SetStaffPermissionsRequest([new PermissionOverrideDto(PermissionNames.MembersDelete, true)])),
        SmokeStates =
        [
            new("check-in-expiring", "check-in", view => ((CheckInPage)view).ShowSampleAsync(SubscriptionStatus.ExpiringSoon)),
            new("check-in-expired", "check-in", view => ((CheckInPage)view).ShowSampleAsync(SubscriptionStatus.Expired)),

            // A member let in earlier today comes back: the orange repeat card, the Repeat mark in the recent check-ins.
            new("check-in-repeat", "check-in", view => ((CheckInPage)view).ShowRepeatSampleAsync()),
            new("new-member-filled-syp", "new-member", view => ((NewMemberPage)view).FillSampleSypAsync()),
            new("new-member-filled", "new-member", view => ((NewMemberPage)view).FillSampleAsync()),
            new("new-member-saved", "new-member", view => ((NewMemberPage)view).SaveSampleAsync()),
            new("members-renew", "members", view => ((MembersPage)view).ShowRenewSampleAsync()),
            new("members-renew-syp", "members", view => ((MembersPage)view).ShowRenewSampleAsync(Currency.Syp)),
            new("members-paid-syp", "members", view => ((MembersPage)view).ShowSypPaymentSampleAsync()),
            new("members-qr", "members", view => ((MembersPage)view).ShowQrSampleAsync()),

            // v0.8: plans in days; the payment receipt as it prints (Syrian pounds only).
            new("members-receipt", "members", view => ((MembersPage)view).ShowReceiptSampleAsync()),
            new("private-trainers-pay", "private-trainers", view => ((PrivateTrainersPage)view).ShowPaySampleAsync()),
            new("private-trainers-pay-syp", "private-trainers", view => ((PrivateTrainersPage)view).ShowPaySampleAsync(Currency.Syp)),

            // H1: the staff attendance kiosk's results (punches at fixed times on the sample data) and a member's fingerprint.
            new("staff-attendance-in", "staff-attendance", view => ((StaffAttendancePage)view).ShowSampleAsync(KioskSampleState.In)),
            new("staff-attendance-late", "staff-attendance", view => ((StaffAttendancePage)view).ShowSampleAsync(KioskSampleState.Late)),
            new("staff-attendance-out", "staff-attendance", view => ((StaffAttendancePage)view).ShowSampleAsync(KioskSampleState.Out)),
            new("staff-attendance-same", "staff-attendance", view => ((StaffAttendancePage)view).ShowSampleAsync(KioskSampleState.SamePunch)),
            new("staff-attendance-unknown", "staff-attendance", view => ((StaffAttendancePage)view).ShowSampleAsync(KioskSampleState.UnknownCard)),
            new("staff-attendance-inactive", "staff-attendance", view => ((StaffAttendancePage)view).ShowSampleAsync(KioskSampleState.Inactive)),
            new("members-fingerprint", "members", view => ((MembersPage)view).ShowFingerprintSampleAsync()),

            // H2 / H3 stage 2: a deleted member at the door (red card, Restore), the Deleted filter and the delete dialog,
            // the manager's own fields, the payment method, the membership terms step (ticked, signed) at registration and
            // at a renewal.
            new("check-in-deleted", "check-in", view => ((CheckInPage)view).ShowDeletedSampleAsync()),
            new("members-deleted", "members", view => ((MembersPage)view).ShowDeletedSampleAsync()),
            new("members-delete", "members", view => ((MembersPage)view).ShowDeleteSampleAsync()),
            new("members-fields", "members", view => ((MembersPage)view).ShowFieldsSampleAsync()),
            new("members-renew-terms", "members", view => ((MembersPage)view).ShowRenewTermsSampleAsync()),
            new("new-member-terms", "new-member", view => ((NewMemberPage)view).ShowTermsSampleAsync()),

            // v0.8 part 4: the Management group. The manager gives the sample receptionist the plans, the reports, the weekly
            // report, the expenses and today's exchange rate (her own overrides); the group opened over the check-in; the
            // Plans page and the Reports inside the Reception app; the Plans page while the server cannot be reached; then
            // the grants taken away again: the group goes at once (the live PermissionsChanged).
            new("management-group", "check-in", view => ManagementForSmokeAsync(view, ManagementSampleGrants)),
            new("management-plans", "plans", _ => Task.CompletedTask),
            new("management-reports", "reports", _ => Task.CompletedTask),
            new("management-offline", "plans", ServerOfflineForSmokeAsync),
            new("management-removed", "check-in", view => ManagementForSmokeAsync(view, [])),

            // The exchange rate states: the chip in the header turns amber (an older rate) or goes away (no rate). The
            // station apps show no warning banner (owner, 2026-12-01); the Admin app and the 11:00 reminder do.
            new("rate-stale", "check-in", view => SimulateRateAsync(view, ExchangeRateState.Stale)),
            new("rate-missing", "members", view => SimulateRateAsync(view, ExchangeRateState.None)),

            // Last: the prices switch to Syrian pounds (Admin > Settings); every price and payment is in pounds only.
            new("new-member-syp-mode", "new-member", view => InSypModeAsync(view, () => ((NewMemberPage)view).NewSampleSypAsync())),
            new("members-renew-syp-mode", "members", view => ((MembersPage)view).ShowRenewSampleAsync()),
            new("private-trainers-pay-syp-mode", "private-trainers", view => ((PrivateTrainersPage)view).ShowPaySampleAsync()),
            new("check-in-syp-mode", "check-in", _ => Task.CompletedTask),

            // H1, last (they stay for the shots after them): the manager switched some reception permissions off.
            new("members-permissions-limited", "members", view => DenyAsync(
                view, PermissionNames.MembersRenew, PermissionNames.MembersEdit, PermissionNames.MembersQr)),
            new("private-trainers-not-allowed", "private-trainers", view => DenyAsync(view, PermissionNames.PrivateTrainers)),
        ],
        SelfTestChecks = ReceptionSelfTest.Checks,

        // Local-first (owner, 2026-12-01): this PC works on its own encrypted copy, also when the server cannot be reached.
        OpenLocalFirst = settings => StationApp.Open(settings.ServerUri, ModelScope.Reception),
    };

    /// <summary>The Admin pages the sample receptionist is given for the Management smoke states (v0.8 part 4).</summary>
    internal static IReadOnlyList<string> ManagementSampleGrants { get; } =
    [
        PermissionNames.Plans, PermissionNames.Reports, PermissionNames.ReportsWeekly, PermissionNames.FinanceExpenses,
        PermissionNames.ExchangeRate,
    ];

    /// <summary>
    /// Smoke screenshots (v0.8 part 4): the manager gives the signed-in receptionist <paramref name="grants"/> as her own
    /// overrides (Admin > Permissions; she keeps Delete members, the sample setup's), the sidebar follows at once, and the
    /// Management group is opened when it has pages.
    /// </summary>
    private static async Task ManagementForSmokeAsync(FrameworkElement view, IReadOnlyList<string> grants)
    {
        if (view is not PageView page)
        {
            return;
        }

        if (page.Context.Sync is SampleSyncStatus { IsOnline: false } sync)
        {
            sync.SimulateOnline();
        }

        var overrides = grants.Prepend(PermissionNames.MembersDelete).Select(name => new PermissionOverrideDto(name, true)).ToList();
        await page.Context.Api.SetStaffPermissionsAsync(page.Context.Session.Staff.Id, new SetStaffPermissionsRequest(overrides)).ConfigureAwait(true);
        await ReceptionAccess.For(page.Context).RefreshAsync(CancellationToken.None).ConfigureAwait(true);
        if (grants.Count > 0)
        {
            await Gym.Admin.AdminNav.OpenGroupForSmokeAsync(view, Gym.Admin.StationManagement.GroupId).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Smoke screenshots (v0.8 part 4): the server cannot be reached (the station works offline, one change waiting) and the
    /// Management page is opened: "Needs a connection to the server" in its place. The next state is online again.
    /// </summary>
    private static async Task ServerOfflineForSmokeAsync(FrameworkElement view)
    {
        if (view is ServerPage page && page.ServerContext.Sync is SampleSyncStatus sync)
        {
            sync.SimulateOffline(1);
            await page.OnShownAsync(CancellationToken.None).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Smoke screenshots: the manager unticks these permissions of the Reception role (Admin > Permissions); the pages
    /// read them again at once (like after the live change).
    /// </summary>
    private static async Task DenyAsync(FrameworkElement view, params string[] names)
    {
        if (view is PageView page)
        {
            await page.Context.Api.SetPermissionsAsync(
                new SetPermissionsRequest(StaffRole.Reception, names.Select(name => new PermissionSetting(name, false)).ToList())).ConfigureAwait(true);
            await ReceptionAccess.For(page.Context).RefreshAsync(CancellationToken.None).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Smoke screenshots: the sample's exchange rate becomes an older day's (the warning banner, the last rate still
    /// used) or none at all (pounds hidden, dollars only). The shared rate is reloaded at once.
    /// </summary>
    private static async Task SimulateRateAsync(FrameworkElement view, ExchangeRateState state)
    {
        if (view is PageView { Context.Api: SampleGymApi sample })
        {
            sample.SimulateExchangeRate(state);
            ExchangeRates.Current.Set(await sample.GetExchangeRateAsync().ConfigureAwait(true));
        }
    }

    /// <summary>
    /// Smoke screenshots: the admin switched the prices to Syrian pounds. The shared money state follows, the page loads
    /// its prices again, then <paramref name="fill"/> puts it in the state to show.
    /// </summary>
    internal static async Task InSypModeAsync(FrameworkElement view, Func<Task> fill)
    {
        ArgumentNullException.ThrowIfNull(fill);
        if (view is PageView { Context.Api: SampleGymApi sample } page)
        {
            await sample.SimulateInputCurrencyAsync(Currency.Syp).ConfigureAwait(true);

            // The live events of the switch reach the window first (queued), then the page loads its prices again.
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            ExchangeRates.Current.Set(await sample.GetExchangeRateAsync().ConfigureAwait(true));
            await page.OnShownAsync(CancellationToken.None).ConfigureAwait(true);
        }

        await fill().ConfigureAwait(true);
    }
}
