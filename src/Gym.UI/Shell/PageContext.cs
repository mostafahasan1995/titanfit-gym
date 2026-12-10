using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI.Station;

namespace Gym.UI.Shell;

/// <summary>The logged-in staff member. Created at login, gone at logout. The token never leaves memory.</summary>
public sealed class UserSession(LoginResponse login)
{
    public StaffDto Staff { get; } = login.Staff;

    public string Token { get; } = login.Token;

    public DateTime ExpiresAt { get; } = login.ExpiresAt;

    public StaffRole? Role => Staff.Role;

    /// <summary>A full administrator (role Admin, every login of the Administrator position; H2).</summary>
    public bool IsAdmin => Staff.Role == StaffRole.Admin;

    private AccessDto access = login.Access ?? (login.Staff.Role == StaffRole.Admin ? AccessDto.Administrator : AccessDto.None);

    /// <summary>
    /// The login's effective permissions (H2: the position's set ± his overrides). From the login; a page reloads them with
    /// <c>Context.Api.GetMyAccessAsync</c> after the live event <c>PermissionsChanged</c> and sets them here. Setting them
    /// raises <see cref="AccessChanged"/> (the sidebar hides the pages the login may not open).
    /// </summary>
    public AccessDto Access
    {
        get => access;
        set
        {
            access = value ?? AccessDto.None;
            AccessChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>The effective permissions were set again (after a change on the server).</summary>
    public event EventHandler? AccessChanged;
}

/// <summary>Everything a page needs. Passed to <see cref="ShellPage.Create"/>; one per login.</summary>
public sealed class PageContext
{
    private readonly PageContext? origin;
    private StationSettings station;

    public PageContext(AppDefinition app, IGymApi api, ILiveConnection live, UserSession session, StationSettings station, IShellUi ui, bool isSample)
    {
        App = app;
        Api = api;
        Live = live;
        Session = session;
        this.station = station;
        Ui = ui;
        IsSample = isSample;
    }

    /// <summary>The same login, window and PC with another API (<see cref="ForServer"/>); the station settings stay the window's.</summary>
    private PageContext(PageContext origin, IGymApi api)
        : this(origin.App, api, origin.Live, origin.Session, origin.Station, origin.Ui, origin.IsSample)
    {
        this.origin = origin;
        Sync = origin.Sync;
    }

    /// <summary>
    /// v0.8 part 4: the context for a page that works on the server's data on a station PC (the Reception app's Management
    /// group: the Admin pages): the same login, window, live events and sync state, with <see cref="Api"/> going straight to
    /// the server (<see cref="ILocalFirstApi.Server"/>) instead of this PC's copy. In the Admin app and the smoke screenshots
    /// (no station copy) it is this context.
    /// </summary>
    public PageContext ForServer() => Api is ILocalFirstApi local ? new PageContext(this, local.Server) : this;

    public AppDefinition App { get; }

    /// <summary>The server (or the in-memory sample API in the smoke screenshots).</summary>
    public IGymApi Api { get; }

    /// <summary>Live updates. Events come on a background thread: use <c>Dispatcher.InvokeAsync</c>.</summary>
    public ILiveConnection Live { get; }

    public UserSession Session { get; }

    /// <summary>This PC's settings (station name, camera, printer). Updated when the server settings are saved.</summary>
    public StationSettings Station
    {
        get => origin?.Station ?? station;
        internal set
        {
            if (origin is not null)
            {
                origin.Station = value;
            }
            else
            {
                station = value;
            }
        }
    }

    /// <summary>
    /// Changes this PC's settings and saves station.json, e.g. <c>Context.SaveStation(s =&gt; s with { PrinterName = name })</c>
    /// for the printer or camera picker. <see cref="Station"/> has the new values at once. False when the file could not
    /// be written. Nothing is written in the smoke screenshots.
    /// </summary>
    public bool SaveStation(Func<StationSettings, StationSettings> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (origin is not null)
        {
            return origin.SaveStation(change);
        }

        if (StationSaver is { } save)
        {
            return save(change);
        }

        Station = change(Station);
        return true;
    }

    /// <summary>Set by the window: applies a change to its settings and writes the file.</summary>
    internal Func<Func<StationSettings, StationSettings>, bool>? StationSaver { get; set; }

    /// <summary>The station name to send with check-ins, sales and shifts (at most <see cref="StationSettings.StationNameMaxLength"/> characters).</summary>
    public string StationName
    {
        get
        {
            var name = Station.StationName?.Trim();
            if (string.IsNullOrEmpty(name))
            {
                return App.DefaultStationName;
            }

            return name.Length > StationSettings.StationNameMaxLength ? name[..StationSettings.StationNameMaxLength].TrimEnd() : name;
        }
    }

    /// <summary>Toasts, dialogs, busy overlay, error messages.</summary>
    public IShellUi Ui { get; }

    /// <summary>
    /// True in the smoke screenshots (sample data, no server, no hardware): do not open the camera, scanner or printer.
    /// </summary>
    public bool IsSample { get; }

    public AppLanguage Language => UiLanguage.Current;

    /// <summary>
    /// A local-first station (Reception, Cafeteria): online / offline, the changes waiting on this PC, the refused ones.
    /// Null in the Admin app (online only). The Cafeteria's shift close uses <see cref="ISyncStatus.CanCloseShift"/>.
    /// </summary>
    public ISyncStatus? Sync { get; internal set; }
}

/// <summary>Optional for a page view: the shell calls these.</summary>
public interface IShellPage
{
    /// <summary>
    /// Each time the page is shown (also the first time): load or refresh its data here, not in <c>Loaded</c>.
    /// The smoke screenshot waits for it, so sample data is on screen. Exceptions show an error toast.
    /// </summary>
    Task OnShownAsync(CancellationToken cancellationToken);

    /// <summary>After the EN / عربي switch: update text set from code (XAML bound with <c>{ui:Loc}</c> updates by itself).</summary>
    void OnLanguageChanged();

    /// <summary>
    /// After the theme switch: redraw what took a colour out of the theme in code (a chart paint, a brush kept in a row).
    /// Everything bound with <c>DynamicResource</c> or <c>SetResourceReference</c> updates by itself.
    /// </summary>
    void OnThemeChanged()
    {
    }
}
