using System.Windows;
using System.Windows.Media;
using Gym.Client;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.UI.Station;
using Gym.Domain;

namespace Gym.UI.Shell;

/// <summary>The three TITANFIT apps.</summary>
public enum GymApp
{
    Admin,
    Reception,
    Cafeteria,
}

/// <summary>
/// Who may log in to which app (docs/PLAN.md, "App foundation"; since H2 by the permission <c>app.&lt;app&gt;</c> of the login,
/// see "Dynamic staff, lists and network (H2)"). The roles below are the sample logins of each app.
/// </summary>
public static class AppRoles
{
    /// <summary>Reception: Reception + Admin. Cafeteria: Cashier + Admin. Admin: Admin only (the sample logins: sara, ahmad, admin).</summary>
    public static IReadOnlyList<StaffRole> Allowed(GymApp app) => app switch
    {
        GymApp.Reception => [StaffRole.Reception, StaffRole.Admin],
        GymApp.Cafeteria => [StaffRole.Cashier, StaffRole.Admin],
        GymApp.Admin => [StaffRole.Admin],
        _ => [],
    };

    public static bool CanUse(GymApp app, StaffRole? role) => role is { } r && Allowed(app).Contains(r);

    /// <summary>H2: the login opens the app when it has <c>app.reception</c>, <c>app.cafeteria</c> or <c>app.admin</c>.</summary>
    public static bool CanUse(GymApp app, AccessDto? access) => access is not null && access.CanOpen(app switch
    {
        GymApp.Reception => PermissionApp.Reception,
        GymApp.Cafeteria => PermissionApp.Cafeteria,
        _ => PermissionApp.Admin,
    });

    /// <summary>The message for a login whose role may not use the app.</summary>
    public static LocalText DeniedMessage(GymApp app) => app switch
    {
        GymApp.Reception => CommonText.ReceptionOnly,
        GymApp.Cafeteria => CommonText.CafeteriaOnly,
        _ => CommonText.AdminOnly,
    };

    /// <summary>
    /// The login screen fills in the last username on station PCs. Not in the Admin app: on the server PC the admin
    /// account stays logged out, and nothing about it is remembered.
    /// </summary>
    public static bool RemembersUsername(GymApp app) => app != GymApp.Admin;

    /// <summary>The role name shown under the staff name.</summary>
    public static LocalText RoleName(StaffRole? role) => role switch
    {
        StaffRole.Admin => CommonText.RoleAdmin,
        StaffRole.Reception => CommonText.RoleReception,
        StaffRole.Cashier => CommonText.RoleCashier,
        _ => CommonText.NotSignedIn,
    };
}

/// <summary>
/// What one app registers with the shared shell: its name, default station name and sidebar pages.
/// Each app has exactly one, e.g. <c>Gym.Reception/ReceptionApp.cs</c>.
/// </summary>
public sealed class AppDefinition
{
    public required GymApp App { get; init; }

    public required LocalText AppName { get; init; }

    /// <summary>Accessible name of the sidebar, e.g. "Reception menu".</summary>
    public required LocalText NavLabel { get; init; }

    /// <summary>Used when station.json has no station name, e.g. "Reception 1".</summary>
    public required string DefaultStationName { get; init; }

    /// <summary>The sidebar pages, top to bottom. The first one opens after login.</summary>
    public required IReadOnlyList<ShellPage> Pages { get; init; }

    /// <summary>
    /// Optional: changes or adds sample data for the smoke screenshots (e.g. call <c>CreateSaleAsync</c> on it).
    /// Runs once after the built-in sample data is created and before the first page is shown.
    /// </summary>
    public Func<SampleGymApi, Task>? SampleSetup { get; init; }

    /// <summary>
    /// Optional, smoke screenshots only: more states of a page (a filled-in form, another check-in result). Each is
    /// shown and captured after the pages as <c>&lt;App&gt;-&lt;Id&gt;-&lt;lang&gt;.png</c>.
    /// </summary>
    public IReadOnlyList<SmokeState> SmokeStates { get; init; } = [];

    /// <summary>
    /// The app's own <c>--self-test</c> checks (its native libraries and critical dependencies; no hardware), run after
    /// the shared font and rendering checks. See <see cref="SelfTest"/>.
    /// </summary>
    public IReadOnlyList<SelfTestCheck> SelfTestChecks { get; init; } = [];

    /// <summary>
    /// The window size drawn at 100 %; bigger windows draw the UI larger (see <see cref="UiScale"/>).
    /// <see cref="UiScale.TouchReference"/> makes a touch app (Reception) grow earlier.
    /// </summary>
    public Size ScaleReference { get; init; } = UiScale.DefaultReference;

    /// <summary>
    /// The amber banner under the header when today's exchange rate is missing (prices in US dollars only). Only the
    /// Admin app shows it (owner, 2026-12-01: the station apps keep the rate chip in the header, without the banner).
    /// </summary>
    public bool ShowsRateBanner { get; init; }

    /// <summary>
    /// The app plays the UI sounds (<see cref="SoundService"/>) and shows the Sound / Muted button in the header:
    /// Reception and Cafeteria (owner, 2026-12-05). The Admin app has no sounds.
    /// </summary>
    public bool HasSounds { get; init; }

    /// <summary>
    /// v0.8: how the app uses the ZKTeco fingerprint reader of the PC (<see cref="Hardware.FingerprintDevice"/>): the Reception
    /// app holds it (check-in, kiosk, member enrolment), the Admin app opens it only to enrol a staff finger (the kiosk
    /// window may hold it on the server PC). Started at the normal start only, never in the smoke screenshots.
    /// </summary>
    public Hardware.FingerprintReaderUse FingerprintReader { get; init; }

    /// <summary>
    /// Optional, smoke screenshots only: small windows of the app that are not pages (the Admin app's rate reminder).
    /// Each is drawn at the bottom right of the screen after the smoke states, as <c>&lt;App&gt;-&lt;Id&gt;-&lt;lang&gt;.png</c>.
    /// </summary>
    public IReadOnlyList<SmokeWindow> SmokeWindows { get; init; } = [];

    /// <summary>
    /// The Reception and Cafeteria apps work on their own encrypted database (docs/PLAN.md, "Local-first storage and
    /// sync"): this opens it for the station settings (the server address) and returns the local-first API. Null for the
    /// Admin app (online only). Called on the UI thread at start (it may block briefly to open the file).
    /// </summary>
    public Func<StationSettings, ILocalFirstApi>? OpenLocalFirst { get; init; }

    /// <summary>
    /// Optional (H2): whether the login may open a sidebar page, from the page id and the login's effective permissions.
    /// The sidebar hides the others and follows <c>PermissionsChanged</c>; null shows every page.
    /// </summary>
    public Func<string, AccessDto, bool>? CanOpenPage { get; init; }

    /// <summary>
    /// v0.8 part 4: more assemblies whose strings the smoke screenshots check (<see cref="LocalTextAudit"/>), besides the app's
    /// own and Gym.UI: the shared Admin pages (Gym.AdminPages) of the Admin app and the Reception app's Management group.
    /// </summary>
    public IReadOnlyList<System.Reflection.Assembly> TextAssemblies { get; init; } = [];

    /// <summary>"Reception": the prefix of the screenshot files.</summary>
    public string Id => App.ToString();
}

/// <summary>
/// A smoke-screenshot-only small window (see <see cref="AppDefinition.SmokeWindows"/>): <paramref name="Create"/> builds
/// its content on the sample data, in the current language.
/// </summary>
public sealed record SmokeWindow(string Id, Func<SampleGymApi, Task<FrameworkElement>> Create);

/// <summary>
/// A sidebar page. <paramref name="Id"/> is short and stable ("check-in"): it names the screenshot file
/// (<c>Reception-check-in-en.png</c>). <paramref name="Create"/> builds the page view once per login.
/// </summary>
public sealed record ShellPage(string Id, Geometry Icon, LocalText Label, Func<PageContext, FrameworkElement> Create)
{
    /// <summary>The header title when it differs from the sidebar label.</summary>
    public LocalText? Title { get; init; }

    /// <summary>
    /// Optional sidebar group (v0.8, owner 2026-12-09: the Admin app's collapsible groups): the sidebar shows the group's
    /// header once above the first page of a run of pages with the same group, and the group's pages only while it is open
    /// (one group at a time, see <see cref="SidebarLayout"/>). Pages without a group are always listed (Reception, Cafeteria).
    /// </summary>
    public NavGroup? Group { get; init; }

    /// <summary>
    /// v0.8 part 4: false leaves the page out of the smoke screenshots' page round (every page at every screen size): the
    /// Reception app's Management pages are the Admin app's own pages, shot there; the Reception app shoots one of them in
    /// its smoke states (<see cref="AppDefinition.SmokeStates"/>), which may still show it.
    /// </summary>
    public bool InPageScreenshots { get; init; } = true;
}

/// <summary>
/// A sidebar group (v0.8, owner 2026-12-09): a header with an icon and a name that opens and closes its pages like an
/// accordion. <paramref name="Id"/> is short and stable ("staff").
/// </summary>
public sealed record NavGroup(string Id, LocalText Label, Geometry Icon);

/// <summary>
/// A smoke-screenshot-only state of a page: the shell shows the page <paramref name="PageId"/> (running its
/// <see cref="IShellPage.OnShownAsync"/>), then <paramref name="Prepare"/> gets its view to put it in the state
/// (e.g. fill in the form). The screenshot is <c>&lt;App&gt;-&lt;Id&gt;-&lt;lang&gt;.png</c>.
/// </summary>
public sealed record SmokeState(string Id, string PageId, Func<FrameworkElement, Task> Prepare);
