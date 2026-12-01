using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using Gym.Client;
using Gym.Contracts;
using Gym.UI;
using Gym.UI.Station;

namespace Gym.Admin.Reminder;

/// <summary>
/// <c>Gym.Admin.exe --rate-reminder</c>: the daily exchange rate reminder on the server PC. The Server setup starts it at
/// every logon (HKLM Run, value <c>TitanFitRateReminder</c>; the server itself is a Windows service without a screen). No
/// main window: it asks the server (without a login, allowed from this PC only) whether today's rate exists, and at 11:00
/// shows a small window at the bottom right, on top, with a sound (see <see cref="RateReminderSchedule"/>). One per Windows
/// session. Never blocks anything.
/// <para>
/// <c>Gym.Admin.exe --rate-reminder --check</c>: no window; asks the server once, prints the status and what the reminder
/// would do now, exit code 0 (1 when the server does not answer). Used by the install smoke test.
/// </para>
/// </summary>
internal static class RateReminderHost
{
    public const string Flag = "--rate-reminder";
    public const string CheckFlag = "--check";

    /// <summary>The registry value of the logon start (HKLM\Software\Microsoft\Windows\CurrentVersion\Run).</summary>
    public const string RunValueName = "TitanFitRateReminder";

    public static bool IsRequested(IReadOnlyList<string> args) => args.Any(a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));

    public static int Run(Application app, IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(args);
        var store = new StationSettingsStore(StationSettingsStore.DefaultPath);
        if (args.Any(a => string.Equals(a, CheckFlag, StringComparison.OrdinalIgnoreCase)))
        {
            return Check(store);
        }

        using var single = new Mutex(initiallyOwned: true, @"Local\TitanFit.RateReminder", out var first);
        if (!first)
        {
            return 0; // already running in this Windows session
        }

        var reminder = new RateReminder(store);
        UiTheme.Current = store.Load().Theme; // the PC's theme (station.json), like the Admin app
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        app.DispatcherUnhandledException += (_, e) =>
        {
            RateReminder.Log($"Unexpected error: {e.Exception.Message}");
            e.Handled = true; // a reminder must never take anything down
        };
        app.Startup += (_, _) => reminder.Start();
        return app.Run();
    }

    /// <summary>One look at the server, printed: what the reminder would do now.</summary>
    private static int Check(StationSettingsStore store)
    {
        var settings = store.Load();
        Console.WriteLine($"Rate reminder check: server {settings.ServerUri}");
        try
        {
            using var http = new HttpClient { BaseAddress = settings.ServerUri, Timeout = TimeSpan.FromSeconds(20) };
            var api = new GymApiClient(http);
            var status = Task.Run(() => api.GetRateReminderStatusAsync()).GetAwaiter().GetResult();
            var now = DateTime.Now;
            var rate = status.Rate is { } r
                ? string.Create(CultureInfo.InvariantCulture, $"{r.SypPerUsd:0.##} SYP for $1 from {r.Date:yyyy-MM-dd}{(r.Kept ? " (kept)" : "")}")
                : "none";
            var step = RateReminderSchedule.Next(now, status, null);
            Console.WriteLine($"PASS  server status: prices in {status.InputCurrency}, rate {rate}, state {status.State}, server day {status.Today:yyyy-MM-dd}");
            Console.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"PASS  schedule at {now:yyyy-MM-dd HH:mm}: {step.Action} ({step.Reason}); next check {step.NextCheck:yyyy-MM-dd HH:mm}"));
            return 0;
        }
#pragma warning disable CA1031 // Printed; the exit code says it failed.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Console.WriteLine($"FAIL  server status: {ex.GetType().Name}: {ex.Message}");
            return 1;
        }
    }
}

/// <summary>The running reminder: checks every 30 seconds, asks the server every 5 minutes (and before showing).</summary>
internal sealed class RateReminder(StationSettingsStore store)
{
    private static readonly TimeSpan TickEvery = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan RefreshEvery = TimeSpan.FromMinutes(5);

    private readonly DispatcherTimer timer = new() { Interval = TickEvery };
    private GymApiClient? api;
    private Uri? server;
    private ExchangeRateStatusDto? status;
    private DateTime lastFetch = DateTime.MinValue;
    private DateTime? lastShown;
    private RateReminderWindow? window;
    private bool busy;

    public void Start()
    {
        Log("Started.");
        timer.Tick += async (_, _) => await CheckAsync().ConfigureAwait(true);
        timer.Start();
        _ = CheckAsync();
    }

    /// <summary>A line in %ProgramData%\TitanFit\logs\rate-reminder-&lt;user&gt;.log (best effort, never fails).</summary>
    public static void Log(string message)
    {
        try
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "TitanFit", "logs");
            Directory.CreateDirectory(folder);
            var file = Path.Combine(folder, $"rate-reminder-{Environment.UserName}.log");
            if (File.Exists(file) && new FileInfo(file).Length > 512 * 1024)
            {
                File.Delete(file);
            }

            File.AppendAllText(file, string.Create(CultureInfo.InvariantCulture, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}"));
        }
#pragma warning disable CA1031 // Logging must never stop the reminder.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }

    private async Task CheckAsync()
    {
        if (busy)
        {
            return;
        }

        busy = true;
        try
        {
            var now = DateTime.Now;
            var step = RateReminderSchedule.Next(now, status, lastShown);
            if (status is null || now - lastFetch >= RefreshEvery || step.Action == ReminderAction.Show)
            {
                await RefreshAsync().ConfigureAwait(true);
                step = RateReminderSchedule.Next(DateTime.Now, status, lastShown);
            }

            switch (step.Action)
            {
                case ReminderAction.Show:
                    Show();
                    break;
                case ReminderAction.None when window is { IsDone: false }:
                    // Entered or kept on another PC (or the prices are in pounds now): nothing left to remind.
                    window?.Close();
                    break;
            }
        }
        finally
        {
            busy = false;
        }
    }

    private async Task RefreshAsync()
    {
        var settings = store.Load();
        if (api is null || server != settings.ServerUri)
        {
            server = settings.ServerUri;
            api = new GymApiClient(new HttpClient { BaseAddress = server, Timeout = TimeSpan.FromSeconds(20) });
        }

        try
        {
            status = await api.GetRateReminderStatusAsync().ConfigureAwait(true);
            lastFetch = DateTime.Now;
            window?.ShowStatus(status);
        }
        catch (Exception ex) when (ex is GymApiException or HttpRequestException or TaskCanceledException)
        {
            status = null;
            Log($"The server at {server} does not answer: {ex.Message}");
        }
    }

    private void Show()
    {
        if (api is null || status is null)
        {
            return;
        }

        lastShown = DateTime.Now;
        if (window is { IsVisible: true })
        {
            window.Remind();
            Log("Reminded again (the window was still open).");
            return;
        }

        var station = store.Load();
        var language = station.Language;
        UiTheme.Current = station.Theme; // follows a theme switched in the Admin app since
        var view = new RateReminderView(api, status, language);
        window = new RateReminderWindow(view, language);
        view.Completed += (_, _) =>
        {
            Log("Today's rate was updated or kept.");
            status = null; // asks the server again at the next tick
            lastFetch = DateTime.MinValue;
        };
        window.Closed += (_, _) =>
        {
            view.SignOut();
            window = null;
        };
        window.Show();
        window.Remind();
        Log("Shown.");
    }
}

/// <summary>The small reminder window: bottom right of the work area, on top, no taskbar button, does not take the focus.</summary>
internal sealed class RateReminderWindow : Window
{
    private readonly RateReminderView view;
    private readonly DispatcherTimer closeLater = new() { Interval = TimeSpan.FromSeconds(6) };

    public RateReminderWindow(RateReminderView view, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(view);
        this.view = view;
        Title = "TITANFIT · " + RateReminderText.Title.For(language);
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = System.Windows.Media.Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        SizeToContent = SizeToContent.WidthAndHeight;
        SetResourceReference(IconProperty, "Image.Logo");
        view.Margin = new Thickness(12);
        Content = view;
        view.CloseRequested += (_, _) => Close();
        view.Completed += (_, _) =>
        {
            IsDone = true;
            closeLater.Start();
        };
        closeLater.Tick += (_, _) =>
        {
            closeLater.Stop();
            Close();
        };
        SizeChanged += (_, _) => PlaceBottomRight();
        Loaded += (_, _) => PlaceBottomRight();
    }

    /// <summary>The rate was updated or kept (the window closes by itself a few seconds later).</summary>
    public bool IsDone { get; private set; }

    public void ShowStatus(ExchangeRateStatusDto status)
    {
        if (!IsDone)
        {
            view.ShowStatus(status);
        }
    }

    /// <summary>To the front again, with the Windows notification sound.</summary>
    public void Remind()
    {
        Topmost = false;
        Topmost = true;
        PlaceBottomRight();
        _ = MessageBeep(MbIconAsterisk);
    }

    private void PlaceBottomRight()
    {
        var work = SystemParameters.WorkArea;
        Left = work.Right - ActualWidth;
        Top = work.Bottom - ActualHeight;
    }

    private const uint MbIconAsterisk = 0x40;

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool MessageBeep(uint type);
}
