using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.Extensions.Logging;

namespace Gym.Infrastructure.Services;

/// <summary>Whether a call can have done something at Syriatel's.</summary>
public enum SmsCallEnd
{
    /// <summary>An answer came.</summary>
    Answered,

    /// <summary>Nothing left the PC, or the server refused the page: safe to try again.</summary>
    NotSent,

    /// <summary>The call left and no usable answer came: it may have worked.</summary>
    MaybeSent,
}

/// <summary>How a call ended. <see cref="Answer"/> never has the password in it.</summary>
/// <param name="Body">The answer as it came, only to read it: never stored, shown or logged.</param>
public sealed record SmsCall(
    SmsCallEnd End, SmsError? Error, string? Body, string? Answer, string? Certificate = null, string? CertificateSubject = null);

/// <summary>The account the calls are made with.</summary>
public sealed record SmsAccount(string UserName, string Password, string Sender)
{
    public override string ToString() => nameof(SmsAccount);
}

/// <summary>
/// The only place that talks to Syriatel. Its pages take everything, the password too, in the address, so this class builds the
/// address itself and never gives it to anybody: no HTTP client factory (it logs addresses), no redirect, no proxy, no exception
/// passed on, and the log gets the page's name and the kind of problem only.
/// <para>
/// The connection is a new one for each call. As soon as it is ready the call counts as sent, so what fails before that is
/// certainly not sent, and what fails after it is "maybe sent".
/// </para>
/// </summary>
public sealed class SmsCaller(ILogger<SmsCaller> logger)
{
    private const int MaxAnswerBytes = 256 * 1024;
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(20);

    /// <summary>When the balance was last asked for by itself, worked or not (<see cref="SmsQueue"/>).</summary>
    internal DateTime? BalanceTriedAt { get; set; }

    public Task<SmsCall> CheckAccountAsync(SmsGateway gateway, SmsAccount account, string? pinned, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(gateway);
        ArgumentNullException.ThrowIfNull(account);
        return CallAsync(gateway, gateway.AccountPage, [.. Login(gateway, account), new(gateway.AccountParameter, account.UserName)], "", account, pinned, ct);
    }

    public Task<SmsCall> CheckJobAsync(SmsGateway gateway, SmsAccount account, string jobId, string? pinned, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(gateway);
        ArgumentNullException.ThrowIfNull(account);
        return CallAsync(gateway, gateway.JobPage, [.. Login(gateway, account), new(gateway.JobIdParameter, jobId)], "", account, pinned, ct);
    }

    public Task<SmsCall> SendTemplateAsync(
        SmsGateway gateway, SmsAccount account, string code, IReadOnlyList<string> values, string number, string? pinned, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(gateway);
        ArgumentNullException.ThrowIfNull(account);
        return CallAsync(gateway, gateway.TemplatePage, TemplateParameters(gateway, account, code, values, number), gateway.ExtraParameters, account, pinned, ct);
    }

    public Task<SmsCall> SendTextAsync(
        SmsGateway gateway, SmsAccount account, string text, IReadOnlyList<string> numbers, string jobName, string? pinned, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(gateway);
        ArgumentNullException.ThrowIfNull(account);
        return CallAsync(gateway, gateway.SendPage, TextParameters(gateway, account, text, numbers, jobName), gateway.ExtraParameters, account, pinned, ct);
    }

    /// <summary>How many of the numbers fit in one free text call: the settings' number, and an address the server still takes.</summary>
    internal static int Fitting(SmsGateway gateway, SmsAccount account, string text, IReadOnlyList<string> numbers, string jobName)
    {
        var most = Math.Min(numbers.Count, gateway.NumbersPerCall);
        while (most > 1
            && Query(TextParameters(gateway, account, text, numbers.Take(most).ToList(), jobName), gateway.ExtraParameters).Length > gateway.AddressLength)
        {
            most--;
        }

        return Math.Max(most, 1);
    }

    private static List<KeyValuePair<string, string>> TemplateParameters(
        SmsGateway gateway, SmsAccount account, string code, IReadOnlyList<string> values, string number) =>
    [
        .. Login(gateway, account),
        new(gateway.TemplateCodeParameter, code),
        new(gateway.ValuesParameter, string.Join(gateway.ValueSeparator, values.Select(v => SmsText.CleanValue(v, gateway.ValueSeparator)))),
        new(gateway.SenderParameter, account.Sender),
        new(gateway.ToParameter, SmsNumber.Format(number, gateway.TemplateNumbers)),
    ];

    private static List<KeyValuePair<string, string>> TextParameters(
        SmsGateway gateway, SmsAccount account, string text, IReadOnlyList<string> numbers, string jobName)
    {
        var parameters = new List<KeyValuePair<string, string>>();
        if (!string.IsNullOrWhiteSpace(gateway.JobNameParameter))
        {
            parameters.Add(new(gateway.JobNameParameter, jobName));
        }

        parameters.AddRange(Login(gateway, account));
        parameters.Add(new(gateway.TextParameter, text));
        parameters.Add(new(gateway.SenderParameter, account.Sender));
        parameters.Add(new(gateway.ToParameter, string.Join(gateway.NumberSeparator, numbers.Select(n => SmsNumber.Format(n, gateway.TextNumbers)))));
        return parameters;
    }

    private static KeyValuePair<string, string>[] Login(SmsGateway gateway, SmsAccount account) =>
        [new(gateway.UserParameter, account.UserName), new(gateway.PasswordParameter, account.Password)];

    private static string Query(IEnumerable<KeyValuePair<string, string>> parameters, string extra)
    {
        var query = string.Join('&', parameters.Select(p => Uri.EscapeDataString(p.Key) + "=" + Uri.EscapeDataString(p.Value)));
        var more = extra.Trim().TrimStart('?', '&');
        return more.Length == 0 ? query : query + "&" + more;
    }

    private async Task<SmsCall> CallAsync(
        SmsGateway gateway, string page, IReadOnlyList<KeyValuePair<string, string>> parameters, string extra, SmsAccount account, string? pinned, CancellationToken ct)
    {
        var sent = false;
        string? refused = null;
        string? subject = null;
        using var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            UseCookies = false,
            ConnectTimeout = ConnectTimeout,
            ActivityHeadersPropagator = null,
            PlaintextStreamFilter = (context, _) =>
            {
                sent = true;
                return ValueTask.FromResult(context.PlaintextStream);
            },
            SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, certificate, _, errors) =>
                {
                    if (errors == SslPolicyErrors.None)
                    {
                        return true;
                    }

                    if (certificate is null)
                    {
                        return false;
                    }

                    var fingerprint = FingerprintOf(certificate);
                    if (pinned is not null && string.Equals(fingerprint, pinned, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }

                    refused = fingerprint;
                    subject = certificate.Subject;
                    return false;
                },
            },
        };
        using var client = new HttpClient(handler, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan, MaxResponseContentBufferSize = MaxAnswerBytes };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(gateway.TimeoutSeconds));
        try
        {
            var address = new Uri(new Uri(gateway.BaseAddress.TrimEnd('/') + "/"), page.TrimStart('/') + "?" + Query(parameters, extra));
            using var request = new HttpRequestMessage(HttpMethod.Get, address);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, timeout.Token);
            var body = Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync(timeout.Token));
            return Ended(page, response.StatusCode, body, account.Password);
        }
#pragma warning disable CA1031 // Whatever went wrong may carry the address with the password: only its kind goes on.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            if (refused is not null)
            {
                logger.LogWarning("{Page}: the certificate of the server is not a known one.", page);
                return new SmsCall(SmsCallEnd.NotSent, SmsError.Certificate, null, null, refused, subject);
            }

            if (!sent)
            {
                ct.ThrowIfCancellationRequested();
                logger.LogWarning("{Page}: no connection ({Kind}).", page, exception.GetType().Name);
                return new SmsCall(SmsCallEnd.NotSent, SmsError.NoConnection, null, null);
            }

            logger.LogWarning("{Page}: no answer after the call left ({Kind}).", page, exception.GetType().Name);
            return new SmsCall(SmsCallEnd.MaybeSent, SmsError.NoAnswer, null, null);
        }
    }

    private SmsCall Ended(string page, HttpStatusCode status, string body, string password)
    {
        var code = (int)status;
        var text = SmsAnswers.TextOf(body);
        var answer = SmsRedaction.Clean(text.Length > 0 ? text : body.Trim(), password);
        answer = code == 200 ? answer : $"HTTP {code} {answer}".TrimEnd();
        answer = answer.Length <= SmsAnswers.MaxLength ? answer : answer[..SmsAnswers.MaxLength];
        if (code is >= 200 and < 300)
        {
            return new SmsCall(SmsCallEnd.Answered, null, body, answer);
        }

        logger.LogWarning("{Page}: HTTP {Status}.", page, code);
        return code switch
        {
            401 or 403 or 451 => new SmsCall(SmsCallEnd.NotSent, SmsError.Blocked, null, answer),
            >= 300 and < 500 => new SmsCall(SmsCallEnd.NotSent, SmsError.WrongAddress, null, answer),

            // The page may have done its work before it broke.
            _ => new SmsCall(SmsCallEnd.MaybeSent, SmsError.ServerError, null, answer),
        };
    }

    private static string FingerprintOf(X509Certificate certificate) => Convert.ToHexString(SHA256.HashData(certificate.GetRawCertData()));
}
