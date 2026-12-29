using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Gym.IntegrationTests.Messages;

/// <summary>
/// A server of this PC that answers like Syriatel's pages (https with a certificate nobody knows). No test ever calls the real
/// one. It writes down every call that reached it.
/// </summary>
internal sealed class FakeSyriatel : IAsyncDisposable
{
    public const string UserName = "gym-test";
    public const string Password = "p&ss w+rd<1>é";
    public const string Sender = "TITANTEST";
    public const string Account =
        "FirstName:Titan,LastName:Fit,Email:,AccessTimeStart:900,AccessTimeEnd:2100,UsingAPI:True,SMSBalance:500,MMSBalance:0,VMSBalance:0,FlashBalance:0,ExpiryDate:31/12/2027,Active:True";

    private readonly WebApplication app;
    private int job = 1000;

    private FakeSyriatel(WebApplication app, string fingerprint)
    {
        this.app = app;
        Fingerprint = fingerprint;
    }

    /// <summary>What a page answers; null = the usual good answer. The task may wait: then the call hangs.</summary>
    public Func<SyriatelCall, Task<string?>> Answer { get; set; } = _ => Task.FromResult<string?>(null);

    /// <summary>The HTTP status of every answer.</summary>
    public int Status { get; set; } = 200;

    /// <summary>What <c>CheckJobStatus</c> says about a job and the numbers that were in it.</summary>
    public Func<string, string> JobStatus { get; set; } = _ => "DELIVERED";

    public ConcurrentQueue<SyriatelCall> Calls { get; } = new();

    public IReadOnlyList<SyriatelCall> Sent => Calls.Where(c => c.Page is "SendTemplateSMS.aspx" or "SendSMS.aspx").ToList();

    public string Fingerprint { get; }

    public string Address => app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single()
        .Replace("127.0.0.1", "localhost", StringComparison.Ordinal) + "/API/";

    public static async Task<FakeSyriatel> StartAsync()
    {
        using var key = RSA.Create(2048);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(names.Build());
        using var made = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var certificate = X509CertificateLoader.LoadPkcs12(made.Export(X509ContentType.Pkcs12), null);

        // Not this folder: it has the API's own appsettings.json.
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = Path.GetTempPath() });
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrelHttpsConfiguration();
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0, listen => listen.UseHttps(certificate)));
        var app = builder.Build();
        var fake = new FakeSyriatel(app, Convert.ToHexString(SHA256.HashData(certificate.RawData)));
        app.Run(fake.HandleAsync);
        await app.StartAsync();
        return fake;
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await app.StopAsync(TimeSpan.FromSeconds(1)); // a call may still hang
        }
        catch (OperationCanceledException)
        {
            // It is gone either way.
        }

        await app.DisposeAsync();
    }

    private async Task HandleAsync(HttpContext context)
    {
        var call = new SyriatelCall(
            context.Request.Path.Value!.Split('/')[^1], context.Request.Query.ToDictionary(q => q.Key, q => q.Value.ToString(), StringComparer.Ordinal));
        Calls.Enqueue(call);
        var answer = await Answer(call) ?? Usual(call);
        context.Response.StatusCode = Status;
        await context.Response.WriteAsync(answer);
    }

    private string Usual(SyriatelCall call)
    {
        if (call.Query.GetValueOrDefault("user_name") != UserName || call.Query.GetValueOrDefault("password") != Password)
        {
            return "Username or password is incorrect";
        }

        return call.Page switch
        {
            "CheckUserStatus.aspx" => Account,
            "SendTemplateSMS.aspx" or "SendSMS.aspx" => Interlocked.Increment(ref job).ToString(CultureInfo.InvariantCulture),
            "CheckJobStatus.aspx" => string.Join("\r\n", Sent.Where((_, i) => (1001 + i).ToString(CultureInfo.InvariantCulture) == call.Query["job_id"])
                .SelectMany(s => s.Query["to"].Split(';')).Select(to => $"To: {to}, Status: {JobStatus(to)}")),
            _ => "Missing required parameter(s)",
        };
    }
}

internal sealed record SyriatelCall(string Page, IReadOnlyDictionary<string, string> Query)
{
    public string To => Query["to"];
}
