using System.Net;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using Gym.Client;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;
using Gym.Tests.Cafeteria;
using Gym.UI;
using Gym.UI.Shell;
using Gym.UI.Station;

namespace Gym.Tests.Foundation;

/// <summary>
/// v0.8 part 4: an Admin page inside a station app (<see cref="ServerPage"/>): it works on the server's API with the same
/// login, shows "Needs a connection to the server" while the server cannot be reached (instead of an error) and comes back
/// when the station is online again; refusals and errors stay the page's own.
/// </summary>
public sealed class ServerPageTests
{
    [Fact]
    public void Online_the_page_is_shown_and_loaded()
    {
        Sta.Run(() =>
        {
            var (context, sync) = NewContext();
            FakePage? inner = null;
            var host = new ServerPage(context, c => inner = new FakePage(c));

            host.OnShownAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.False(host.IsOffline);
            Assert.Equal(1, inner!.Loads);
            Assert.Equal(Visibility.Visible, inner.Visibility);
            Assert.Same(context, inner.Context); // no station copy here (sample): the same context
            Assert.True(sync.IsOnline);
            Assert.Equal((inner.MinWidth, inner.MinHeight), (host.MinWidth, host.MinHeight));
        });
    }

    [Fact]
    public void While_the_station_is_offline_it_says_it_needs_the_server_and_does_not_call_it()
    {
        Sta.Run(() =>
        {
            var (context, sync) = NewContext();
            sync.SimulateOffline(2);
            var host = new ServerPage(context, c => new FakePage(c));

            host.OnShownAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.True(host.IsOffline);
            Assert.Equal(0, ((FakePage)host.Page).Loads);
            Assert.Equal(Visibility.Collapsed, host.Page.Visibility);
            var notice = Find<Gym.UI.Controls.EmptyState>(host);
            Assert.Equal(NetworkText.NeedsServerTitle.For(UiLanguage.Current), notice.Title);
            Assert.Equal(NetworkText.TryAgain.For(UiLanguage.Current), ((Button)notice.Content).Content);
        });
    }

    [Theory]
    [InlineData("http")]
    [InlineData("timeout")]
    [InlineData("offline")]
    [InlineData("gateway")]
    public void A_server_that_does_not_answer_while_loading_shows_the_offline_state(string failure)
    {
        Exception error = failure switch
        {
            "http" => new HttpRequestException("No connection could be made."),
            "timeout" => new TaskCanceledException("The request timed out."),
            "offline" => new GymApiException(HttpStatusCode.ServiceUnavailable, "offline", "The server cannot be reached."),
            _ => new GymApiException(HttpStatusCode.BadGateway, null, "Bad gateway."),
        };
        Sta.Run(() =>
        {
            var (context, _) = NewContext();
            var host = new ServerPage(context, c => new FakePage(c) { Load = () => Task.FromException(error) });

            host.OnShownAsync(CancellationToken.None).GetAwaiter().GetResult();

            Assert.True(host.IsOffline);
        });
    }

    [Fact]
    public void A_refusal_or_an_error_of_the_page_stays_the_pages_own()
    {
        Sta.Run(() =>
        {
            var (context, _) = NewContext();
            var refused = new GymApiException(HttpStatusCode.Forbidden, "not_allowed", "Not allowed.");
            var host = new ServerPage(context, c => new FakePage(c) { Load = () => Task.FromException(refused) });

            var error = Assert.Throws<GymApiException>(() => host.OnShownAsync(CancellationToken.None).GetAwaiter().GetResult());

            Assert.Same(refused, error);
            Assert.False(host.IsOffline);
        });
    }

    [Theory]
    [InlineData(false, false, true, false, ServerPageChange.ShowOffline)]
    [InlineData(true, true, true, false, ServerPageChange.Reload)]
    [InlineData(true, false, true, false, ServerPageChange.None)]
    [InlineData(false, true, true, false, ServerPageChange.None)]
    [InlineData(false, false, false, false, ServerPageChange.None)]
    [InlineData(true, true, false, false, ServerPageChange.None)]
    [InlineData(true, true, true, true, ServerPageChange.None)]
    public void A_change_of_the_connection_shows_the_offline_state_or_brings_the_page_back(
        bool online, bool showingOffline, bool onScreen, bool loading, ServerPageChange expected) =>
        Assert.Equal(expected, ServerPage.OnConnection(online, showingOffline, onScreen, loading));

    [Fact]
    public void The_server_context_keeps_the_login_window_and_station_and_uses_the_servers_api()
    {
        Sta.Run(() =>
        {
            var server = new SampleGymApi(new DateOnly(2026, 12, 10));
            var station = FakeStation.Create(server);
            var (context, sync) = NewContext(station);

            var forServer = context.ForServer();

            Assert.Same(server, forServer.Api);
            Assert.Same(context.Session, forServer.Session);
            Assert.Same(context.Live, forServer.Live);
            Assert.Same(sync, forServer.Sync);
            Assert.Equal(context.StationName, forServer.StationName);

            // The station settings stay the window's: a change made by the page is the window's too.
            forServer.SaveStation(s => s with { CameraName = "USB camera" });
            Assert.Equal("USB camera", context.Station.CameraName);
            Assert.Equal("USB camera", forServer.Station.CameraName);
        });
    }

    [Fact]
    public void Connection_failures_are_told_apart_from_refusals()
    {
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        Assert.True(ErrorText.IsConnectionFailure(new HttpRequestException()));
        Assert.True(ErrorText.IsConnectionFailure(new TimeoutException()));
        Assert.True(ErrorText.IsConnectionFailure(new TaskCanceledException()));
        Assert.False(ErrorText.IsConnectionFailure(new TaskCanceledException(), cancelled.Token)); // the caller's own
        Assert.True(ErrorText.IsConnectionFailure(new GymApiException(HttpStatusCode.ServiceUnavailable, "offline", "x")));
        Assert.True(ErrorText.IsConnectionFailure(new GymApiException(HttpStatusCode.ServiceUnavailable, null, "x")));
        Assert.True(ErrorText.IsConnectionFailure(new GymApiException(HttpStatusCode.GatewayTimeout, null, "x")));
        Assert.False(ErrorText.IsConnectionFailure(new GymApiException(HttpStatusCode.Forbidden, "not_allowed", "x")));
        Assert.False(ErrorText.IsConnectionFailure(new GymApiException(HttpStatusCode.ServiceUnavailable, "backup_running", "x")));
        Assert.False(ErrorText.IsConnectionFailure(new GymApiException(HttpStatusCode.NotFound, null, "x")));
        Assert.False(ErrorText.IsConnectionFailure(new InvalidOperationException()));
    }

    [Fact]
    public void The_offline_texts_are_in_both_languages()
    {
        Assert.Equal(("Needs a connection to the server", "يحتاج اتصالًا بالخادم"), (NetworkText.NeedsServerTitle.En, NetworkText.NeedsServerTitle.Ar));
        Assert.Equal(("Management", "إدارة"), (NetworkText.Management.En, NetworkText.Management.Ar));
        Assert.Empty(LocalTextAudit.FindProblems(typeof(NetworkText).Assembly).Where(p => p.StartsWith("NetworkText.", StringComparison.Ordinal)));
    }

    private static (PageContext Context, SampleSyncStatus Sync) NewContext(IGymApi? api = null)
    {
        var sample = api as SampleGymApi ?? new SampleGymApi(new DateOnly(2026, 12, 10));
        var app = new AppDefinition
        {
            App = GymApp.Reception,
            AppName = new LocalText("Reception", "الاستقبال"),
            NavLabel = new LocalText("Menu", "القائمة"),
            DefaultStationName = "Reception 1",
            Pages = [],
        };
        var staff = new StaffDto(2, "Sara", null, StaffType.Reception, true, "sara", StaffRole.Reception, true, DateTime.UtcNow, null);
        var sync = new SampleSyncStatus();
        var context = new PageContext(app, api ?? sample, sample.Live, new UserSession(new LoginResponse("token", DateTime.UtcNow.AddHours(1), staff)), new StationSettings(), null!, isSample: true)
        {
            Sync = sync,
        };
        return (context, sync);
    }

    private static T Find<T>(DependencyObject root)
        where T : DependencyObject
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is T found)
            {
                return found;
            }

            if (TryFind<T>(child) is { } deeper)
            {
                return deeper;
            }
        }

        throw new InvalidOperationException(typeof(T).Name + " not found.");
    }

    private static T? TryFind<T>(DependencyObject root)
        where T : DependencyObject
    {
        try
        {
            return Find<T>(root);
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>An Admin page stand-in: counts its loads, or fails them as told.</summary>
    private sealed class FakePage(PageContext context) : Border, IShellPage
    {
        public PageContext Context { get; } = context;

        public Func<Task> Load { get; init; } = () => Task.CompletedTask;

        public int Loads { get; private set; }

        public Task OnShownAsync(CancellationToken cancellationToken)
        {
            Loads++;
            return Load();
        }

        public void OnLanguageChanged()
        {
        }
    }

    /// <summary>A station API whose <see cref="ILocalFirstApi.Server"/> is the given server (nothing else is used here).</summary>
    public class FakeStation : DispatchProxy
    {
        private IGymApi? server;

        public static ILocalFirstApi Create(IGymApi server)
        {
            var proxy = Create<ILocalFirstApi, FakeStation>();
            ((FakeStation)(object)proxy).server = server;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.Name == "get_Server" ? server : throw new NotSupportedException(targetMethod?.Name);
    }
}
