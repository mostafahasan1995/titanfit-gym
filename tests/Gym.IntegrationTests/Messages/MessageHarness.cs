using System.Collections.Concurrent;
using Gym.Client;
using Gym.IntegrationTests.Api;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Gym.IntegrationTests.Messages;

/// <summary>
/// The API on a database of its own with the fake Syriatel set up: messages on, not in test mode, the certificate accepted. The
/// background worker is off; <see cref="RunAsync"/> is one round of it.
/// </summary>
internal sealed class MessageHarness : IAsyncDisposable
{
    private MessageHarness(ApiFactory api, FakeSyriatel syriatel, GymApiClient admin)
    {
        Api = api;
        Syriatel = syriatel;
        Admin = admin;
    }

    public ApiFactory Api { get; }

    public FakeSyriatel Syriatel { get; }

    public GymApiClient Admin { get; }

    public LogLines Log { get; } = new();

    /// <summary>The settings of the tests: no pause between the calls.</summary>
    public SaveSmsSettingsRequest Settings { get; private set; } = null!;

    public static async Task<MessageHarness> CreateAsync(bool ready = true)
    {
        var api = new ApiFactory();
        await api.InitializeAsync();
        var harness = new MessageHarness(api, await FakeSyriatel.StartAsync(), await api.AdminAsync());
        api.Services.GetRequiredService<ILoggerFactory>().AddProvider(harness.Log);
        harness.Settings = new SaveSmsSettingsRequest(
            true, false, FakeSyriatel.UserName, FakeSyriatel.Password, FakeSyriatel.Sender, SmsWay.Template, new TimeOnly(9, 0), new TimeOnly(21, 0), 1000,
            new SmsGateway { BaseAddress = harness.Syriatel.Address, PauseMilliseconds = 0, TimeoutSeconds = 5 });
        if (ready)
        {
            await harness.SaveAsync();
            await harness.Admin.AcceptSmsCertificateAsync(new AcceptSmsCertificateRequest(harness.Syriatel.Fingerprint));
            var template = (await harness.Admin.GetSmsTemplatesAsync()).Single(t => t.Key == "ending-soon");
            await harness.Admin.UpdateSmsTemplateAsync(template.Id, new SaveSmsTemplateRequest(template.Name, "TF-1", template.Text, template.Blanks, SmsTemplateState.Approved));
        }

        return harness;
    }

    public Task<SmsSettingsDto> SaveAsync(Func<SaveSmsSettingsRequest, SaveSmsSettingsRequest>? change = null) =>
        Admin.SaveSmsSettingsAsync(Settings = change is null ? Settings : change(Settings));

    public async Task<int> TemplateAsync(string key = "ending-soon") => (await Admin.GetSmsTemplatesAsync()).Single(t => t.Key == key).Id;

    /// <summary>One round of the worker: the rules, then the queue.</summary>
    public async Task<int> RunAsync(CancellationToken ct = default)
    {
        await using (var rules = Api.Services.CreateAsyncScope())
        {
            await rules.ServiceProvider.GetRequiredService<SmsRuleService>().RunDueAsync(ct);
        }

        await using var scope = Api.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<SmsQueue>().RunAsync(ct);
    }

    /// <summary>New members, each with a number of his own.</summary>
    public async Task<List<MemberDto>> MembersAsync(int count)
    {
        var plan = await Admin.PlanIdAsync(1);
        var members = new List<MemberDto>();
        for (var i = 0; i < count; i++)
        {
            members.Add(await Admin.CreateMemberAsync(new CreateMemberRequest(
                "Member" + i, "Test", NationalNo: TestData.NationalNo(), Phone: $"0900000{Interlocked.Increment(ref lastNumber):000}", PlanId: plan)));
        }

        return members;
    }

    public async Task<SmsBatchDto> SendAsync(IEnumerable<MemberDto> members, DateTime? at = null) =>
        await Admin.SendSmsAsync(new SmsSendRequest(
            SmsAudience.Picked, MemberIds: members.Select(m => m.Id).ToList(), TemplateId: await TemplateAsync(), SendAt: at, RequestId: Guid.NewGuid()));

    public async Task<List<SmsMessage>> RowsAsync()
    {
        await using var db = Api.CreateDbContext();
        return await db.SmsMessages.AsNoTracking().OrderBy(m => m.Id).ToListAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await ((IAsyncLifetime)Api).DisposeAsync();
        await Syriatel.DisposeAsync();
    }

    private int lastNumber;
}

/// <summary>Everything the server logged, with the exceptions.</summary>
internal sealed class LogLines : ILoggerProvider
{
    public ConcurrentQueue<string> Lines { get; } = new();

    public ILogger CreateLogger(string categoryName) => new Writer(Lines);

    public void Dispose()
    {
    }

    private sealed class Writer(ConcurrentQueue<string> lines) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            lines.Enqueue(formatter(state, exception) + " " + exception);
    }
}
