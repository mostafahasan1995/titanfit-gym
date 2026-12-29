using Gym.Infrastructure.Storage;
using Microsoft.Extensions.Logging;

namespace Gym.Infrastructure.Services;

/// <summary>
/// Sends what waits in <c>sms_messages</c>, one call after the other. A message is claimed first (its state is
/// <see cref="SmsState.Sending"/> in the database before the call), so neither a second worker nor a restart sends it twice: a
/// claim nobody finished becomes <see cref="SmsState.Unknown"/> and only a person sends it again.
/// </summary>
public sealed class SmsQueue(GymDbContext db, GymClock clock, SmsCaller caller, FingerprintCipher cipher, ILogger<SmsQueue> logger)
{
    /// <summary>How many calls one run makes at most; the worker comes back at once.</summary>
    private const int MaxCallsPerRun = 200;

    private const int MaxJobChecksPerRun = 20;

    /// <summary>So many unclear answers in a row stop the queue for a while.</summary>
    private const int UnclearInARow = 3;

    private static readonly TimeSpan JobLife = TimeSpan.FromHours(24);
    private static readonly TimeSpan BalanceAge = TimeSpan.FromHours(6);
    private static readonly TimeSpan BalanceRetry = TimeSpan.FromHours(1);

    /// <summary>Minutes until the queue tries again: a connection comes back sooner than an account.</summary>
    private static readonly int[] ConnectionPauses = [1, 2, 5, 10, 15, 30];
    private static readonly int[] AccountPauses = [5, 15, 30, 60];

    /// <summary>Minutes after the sending, and between the checks, when a job is asked about.</summary>
    private static readonly int[] JobChecks = [2, 10, 30, 60, 120, 240];

    /// <summary>One run: tidy up, ask about the jobs, send. Returns how many messages were tried.</summary>
    public async Task<int> RunAsync(CancellationToken ct = default)
    {
        await EnsureSameDatabaseAsync(ct);
        await FinishAbandonedAsync(ct);
        if ((await SettingsAsync(ct)).Enabled)
        {
            await CancelOutdatedAsync(ct);
        }

        if (await ReadyAsync(ct) is not { } ready)
        {
            return 0;
        }

        if (ready.Settings.PausedUntil is null || ready.Settings.PausedUntil <= clock.UtcNow)
        {
            await CheckJobsAsync(ready, ct);
        }

        var tried = 0;
        for (var call = 0; call < MaxCallsPerRun; call++)
        {
            ct.ThrowIfCancellationRequested();

            // Read again before each call: "off" and "test mode" work at once.
            ready = await ReadyAsync(ct);
            if (ready is null || ready.Settings.PausedUntil > clock.UtcNow
                || !SmsRuleDates.IsAllowed(TimeOnly.FromDateTime(clock.LocalNow), ready.Settings.AllowedFrom, ready.Settings.AllowedTo))
            {
                break;
            }

            if (call == 0)
            {
                await RefreshBalanceAsync(ready, ct);
            }

            var claimed = await ClaimAsync(ready, ct);
            if (claimed.Count == 0)
            {
                break;
            }

            tried += claimed.Count;
            await SendAsync(ready, claimed, ct);
            if (ready.Gateway.PauseMilliseconds > 0)
            {
                await Task.Delay(ready.Gateway.PauseMilliseconds, ct);
            }
        }

        return tried;
    }

    /// <summary>"Send one test message": a row that is already in <see cref="SmsState.Sending"/>, sent now; no error lets it wait.</summary>
    internal async Task SendNowAsync(SmsMessage message, SmsSettings settings, SmsAccount account, CancellationToken ct)
    {
        var ready = new Ready(settings, settings.Gateway(), account);
        SmsCall call;
        try
        {
            call = await CallAsync(ready, [message], ct);
        }
        catch (OperationCanceledException)
        {
            // Nothing had left.
            call = new SmsCall(SmsCallEnd.NotSent, SmsError.Interrupted, null, null);
        }

        await FinishAsync(ready, [message], call, mayWait: false);
    }

    /// <summary>The account to call with, or null while something is missing.</summary>
    internal static SmsAccount? AccountOf(SmsSettings settings, FingerprintCipher cipher) =>
        !string.IsNullOrWhiteSpace(settings.UserName) && !string.IsNullOrWhiteSpace(settings.Sender) && SmsSecret.Read(cipher, settings) is { Length: > 0 } password
            ? new SmsAccount(settings.UserName, password, settings.Sender)
            : null;

    private async Task<SmsSettings> SettingsAsync(CancellationToken ct) =>
        await db.SmsSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == SmsSettings.SingletonId, ct) ?? new SmsSettings();

    /// <summary>The settings, when messages may leave the PC now; null when off, in test mode or not filled in.</summary>
    private async Task<Ready?> ReadyAsync(CancellationToken ct)
    {
        var settings = await SettingsAsync(ct);
        return settings.Enabled && !settings.TestMode && AccountOf(settings, cipher) is { } account
            ? new Ready(settings, settings.Gateway(), account)
            : null;
    }

    /// <summary>After a restore the backup's waiting messages are cancelled: they may have been sent after that backup.</summary>
    private async Task EnsureSameDatabaseAsync(CancellationToken ct)
    {
        var epoch = await db.SyncMeta.AsNoTracking().Select(m => (Guid?)m.Epoch).FirstOrDefaultAsync(ct);
        var known = (await SettingsAsync(ct)).Epoch;
        if (epoch is null || epoch == known)
        {
            return;
        }

        var now = clock.UtcNow;
        if (known is not null)
        {
            var cancelled = await db.SmsMessages.Where(m => m.State == SmsState.Waiting)
                .ExecuteUpdateAsync(
                    s => s.SetProperty(m => m.State, SmsState.Cancelled).SetProperty(m => m.Error, SmsError.Restored).SetProperty(m => m.StateAt, now), ct);
            if (cancelled > 0)
            {
                logger.LogWarning("The database was restored: {Count} waiting messages were cancelled, they may have been sent already.", cancelled);
            }
        }

        await db.SmsSettings.Where(s => s.Id == SmsSettings.SingletonId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Epoch, epoch), ct);
    }

    /// <summary>Claims of a server that stopped in the middle of a call.</summary>
    private async Task FinishAbandonedAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var before = now.AddSeconds(-((await SettingsAsync(ct)).Gateway().TimeoutSeconds + 60));
        await db.SmsMessages.Where(m => m.State == SmsState.Sending && (m.ClaimedAt == null || m.ClaimedAt < before))
            .ExecuteUpdateAsync(
                s => s.SetProperty(m => m.State, SmsState.Unknown).SetProperty(m => m.Error, SmsError.Interrupted).SetProperty(m => m.StateAt, now), ct);
    }

    /// <summary>A reminder that could not leave on its day.</summary>
    private async Task CancelOutdatedAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var today = clock.Today;
        await db.SmsMessages.Where(m => m.State == SmsState.Waiting && m.ExpiresOn != null && m.ExpiresOn < today)
            .ExecuteUpdateAsync(
                s => s.SetProperty(m => m.State, SmsState.Cancelled).SetProperty(m => m.Error, SmsError.TooLate).SetProperty(m => m.StateAt, now), ct);
    }

    /// <summary>
    /// The next message, or for free texts the next ones of the same sending with the same text that fit in one call. One that was
    /// tried before goes alone, so one bad number does not hold up the others.
    /// </summary>
    private async Task<List<SmsMessage>> ClaimAsync(Ready ready, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        var now = clock.UtcNow;
        var today = clock.Today;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var claimed = await db.SmsMessages.FromSql(
            $"""
            SELECT * FROM sms_messages
            WHERE state = 'Waiting' AND NOT is_test AND not_before <= {now} AND (expires_on IS NULL OR expires_on >= {today})
            ORDER BY attempts, id LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct);
        if (claimed is [{ BatchId: { } batchId, Attempts: 0 } first] && ready.Settings.Way == SmsWay.FreeText && ready.Gateway.NumbersPerCall > 1)
        {
            var more = await db.SmsMessages.FromSql(
                $"""
                SELECT * FROM sms_messages
                WHERE state = 'Waiting' AND NOT is_test AND not_before <= {now} AND (expires_on IS NULL OR expires_on >= {today})
                  AND batch_id = {batchId} AND id <> {first.Id} AND text = {first.Text} AND attempts = 0
                ORDER BY id LIMIT {ready.Gateway.NumbersPerCall - 1} FOR UPDATE SKIP LOCKED
                """).ToListAsync(ct);
            List<SmsMessage> all = [first, .. more.DistinctBy(m => m.Number).Where(m => m.Number != first.Number)];
            claimed = all.Take(SmsCaller.Fitting(ready.Gateway, ready.Account, first.Text, all.Select(m => m.Number).ToList(), JobName(first))).ToList();
        }

        foreach (var message in claimed)
        {
            message.State = SmsState.Sending;
            message.ClaimedAt = now;
            message.StateAt = now;
            message.Attempts++;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return claimed;
    }

    private async Task SendAsync(Ready ready, IReadOnlyList<SmsMessage> claimed, CancellationToken ct)
    {
        SmsCall call;
        try
        {
            call = await CallAsync(ready, claimed, ct);
        }
        catch (OperationCanceledException)
        {
            // The server stops and nothing had left: the message waits again.
            await ReleaseAsync(claimed);
            throw;
        }

        await FinishAsync(ready, claimed, call, mayWait: true);
    }

    private Task<SmsCall> CallAsync(Ready ready, IReadOnlyList<SmsMessage> messages, CancellationToken ct)
    {
        var first = messages[0];
        var pinned = ready.Settings.CertificateFingerprint;
        if (ready.Settings.Way == SmsWay.FreeText)
        {
            return caller.SendTextAsync(ready.Gateway, ready.Account, first.Text, messages.Select(m => m.Number).ToList(), JobName(first), pinned, ct);
        }

        return string.IsNullOrWhiteSpace(first.TemplateCode)
            ? Task.FromResult(new SmsCall(SmsCallEnd.NotSent, SmsError.NoTemplateCode, null, null))
            : caller.SendTemplateAsync(ready.Gateway, ready.Account, first.TemplateCode, first.Values, first.Number, pinned, ct);
    }

    /// <summary>Writes how the call ended. Not cancelled by a stopping server: what happened must be known.</summary>
    private async Task FinishAsync(Ready ready, IReadOnlyList<SmsMessage> messages, SmsCall call, bool mayWait)
    {
        var now = clock.UtcNow;
        var (error, jobId) = (call.Error, (string?)null);
        if (call.End == SmsCallEnd.Answered)
        {
            var answer = SmsAnswers.Send(call.Body, ready.Gateway.GoodAnswer);
            (error, jobId) = (answer.Error, answer.JobId);
        }

        var state = StateAfter(call.End, error);
        var waits = mayWait && (state == SmsState.Waiting || (error == SmsError.BadNumber && messages.Count > 1));
        if (state == SmsState.Waiting && !waits)
        {
            state = SmsState.Failed;
        }

        foreach (var message in messages)
        {
            message.StateAt = now;
            message.Answer = call.Answer;
            if (waits)
            {
                message.State = SmsState.Waiting;
                message.ClaimedAt = null;
                message.Error = null;

                // Together with others: the next time alone. A problem of the account or the connection is not its fault.
                message.Attempts = state == SmsState.Waiting ? message.Attempts - 1 : message.Attempts;
                continue;
            }

            message.State = state;
            message.Error = error;
            message.JobId = jobId;
            message.SentAt = state is SmsState.Sent or SmsState.Unknown ? now : null;
            message.NextCheckAt = state == SmsState.Sent && jobId is not null ? now.AddMinutes(JobChecks[0]) : null;
        }

        await db.SaveChangesAsync(CancellationToken.None);
        await PauseAfterAsync(ready.Settings, state == SmsState.Sent ? null : error, state == SmsState.Waiting || IsAccountProblem(error), call.Answer);
        if (state != SmsState.Sent)
        {
            logger.LogWarning("{Count} messages: {Error}.", messages.Count, error);
        }
    }

    private static SmsState StateAfter(SmsCallEnd end, SmsError? error) => end switch
    {
        SmsCallEnd.Answered when error is null => SmsState.Sent,
        SmsCallEnd.Answered when error == SmsError.Unreadable => SmsState.Unknown,
        SmsCallEnd.MaybeSent => SmsState.Unknown,
        _ => IsAccountProblem(error) ? SmsState.Waiting : SmsState.Failed,
    };

    /// <summary>Every other message would get the same answer, so they wait until it is put right.</summary>
    private static bool IsAccountProblem(SmsError? error) => error is SmsError.WrongLogin or SmsError.NotActive or SmsError.NoApiRight or SmsError.WrongSender
        or SmsError.OutsideHours or SmsError.NoBalance or SmsError.NoConnection or SmsError.Blocked or SmsError.WrongAddress or SmsError.Certificate;

    /// <summary>
    /// A good answer ends a pause; a problem of the account or the connection begins one that grows; unclear answers begin one
    /// after a few in a row. A bad number or a message without a template code says nothing about the others.
    /// </summary>
    private async Task PauseAfterAsync(SmsSettings settings, SmsError? error, bool atOnce, string? answer)
    {
        var row = db.SmsSettings.Where(s => s.Id == SmsSettings.SingletonId);
        if (error is null)
        {
            if (settings.PauseCount > 0 || settings.PausedUntil is not null)
            {
                await row.ExecuteUpdateAsync(
                    s => s.SetProperty(x => x.PausedUntil, (DateTime?)null).SetProperty(x => x.PauseError, (SmsError?)null)
                        .SetProperty(x => x.PauseAnswer, (string?)null).SetProperty(x => x.PauseCount, 0),
                    CancellationToken.None);
            }

            return;
        }

        if (error is SmsError.BadNumber or SmsError.NoTemplateCode or SmsError.Interrupted)
        {
            return;
        }

        var count = settings.PauseCount + 1;
        DateTime? until = null;
        if (atOnce || count >= UnclearInARow)
        {
            var steps = error is SmsError.NoConnection or SmsError.NoAnswer or SmsError.ServerError ? ConnectionPauses : AccountPauses;
            var step = atOnce ? count - 1 : count - UnclearInARow;
            until = clock.UtcNow.AddMinutes(steps[Math.Min(step, steps.Length - 1)]);
        }

        var shownError = until is null ? null : error;
        var shownAnswer = until is null ? null : answer;
        await row.ExecuteUpdateAsync(
            s => s.SetProperty(x => x.PausedUntil, until).SetProperty(x => x.PauseError, shownError)
                .SetProperty(x => x.PauseAnswer, shownAnswer).SetProperty(x => x.PauseCount, count),
            CancellationToken.None);
    }

    private async Task ReleaseAsync(IReadOnlyList<SmsMessage> claimed)
    {
        foreach (var message in claimed)
        {
            message.State = SmsState.Waiting;
            message.ClaimedAt = null;
            message.Attempts--;
        }

        await db.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>The balance by itself, now and then while messages go out. What goes wrong here shows at the sending.</summary>
    private async Task RefreshBalanceAsync(Ready ready, CancellationToken ct)
    {
        var now = clock.UtcNow;
        if ((ready.Settings.AccountCheckedAt is { } at && now - at < BalanceAge) || (caller.BalanceTriedAt is { } tried && now - tried < BalanceRetry)
            || !await db.SmsMessages.AnyAsync(m => m.State == SmsState.Waiting && !m.IsTest && m.NotBefore <= now, ct))
        {
            return;
        }

        caller.BalanceTriedAt = now;
        var call = await caller.CheckAccountAsync(ready.Gateway, ready.Account, ready.Settings.CertificateFingerprint, ct);
        if (call.End == SmsCallEnd.Answered && SmsAnswers.Account(call.Body) is { } account)
        {
            await SaveAccountAsync(db, account, clock.UtcNow, ct);
        }
    }

    internal static Task SaveAccountAsync(GymDbContext db, SmsAccountStatus account, DateTime now, CancellationToken ct)
    {
        var json = SmsJson.Write(account);
        return db.SmsSettings.Where(s => s.Id == SmsSettings.SingletonId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Account, json).SetProperty(x => x.AccountCheckedAt, now), ct);
    }

    /// <summary>Asks what became of the jobs, more and more seldom, until each is final or 24 hours are over.</summary>
    private async Task CheckJobsAsync(Ready ready, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var jobs = await db.SmsMessages.AsNoTracking()
            .Where(m => m.State == SmsState.Sent && m.JobId != null && m.NextCheckAt != null && m.NextCheckAt <= now)
            .GroupBy(m => m.JobId!)
            .Select(g => new { JobId = g.Key, Next = g.Min(m => m.NextCheckAt) })
            .OrderBy(g => g.Next)
            .Take(MaxJobChecksPerRun)
            .ToListAsync(ct);
        foreach (var job in jobs)
        {
            var call = await caller.CheckJobAsync(ready.Gateway, ready.Account, job.JobId, ready.Settings.CertificateFingerprint, ct);
            var status = call.End == SmsCallEnd.Answered ? SmsAnswers.Job(call.Body) : null;
            db.ChangeTracker.Clear();
            now = clock.UtcNow;
            foreach (var message in await db.SmsMessages.Where(m => m.JobId == job.JobId && m.State == SmsState.Sent && m.NextCheckAt != null).ToListAsync(ct))
            {
                message.Checks++;
                if (status?.StateOf(message.Number) is { } final)
                {
                    message.State = final;
                    message.StateAt = now;
                    message.NextCheckAt = null;
                    continue;
                }

                var next = now.AddMinutes(JobChecks[Math.Min(message.Checks, JobChecks.Length - 1)]);
                message.NextCheckAt = next - (message.SentAt ?? now) <= JobLife ? next : null;
            }

            await db.SaveChangesAsync(ct);
            if (call.End == SmsCallEnd.NotSent)
            {
                break; // No connection: the others would end the same.
            }

            if (ready.Gateway.PauseMilliseconds > 0)
            {
                await Task.Delay(ready.Gateway.PauseMilliseconds, ct);
            }
        }
    }

    private static string JobName(SmsMessage message) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"TitanFit-{message.BatchId ?? 0}");

    private sealed record Ready(SmsSettings Settings, SmsGateway Gateway, SmsAccount Account);
}
