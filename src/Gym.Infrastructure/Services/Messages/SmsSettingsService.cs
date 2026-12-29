using Gym.Infrastructure.Storage;

namespace Gym.Infrastructure.Services;

/// <summary>The settings of the messages, the state line of the pages, and the calls the manager makes himself: check, certificate, test message.</summary>
public sealed class SmsSettingsService(
    GymDbContext db, GymClock clock, SmsCaller caller, FingerprintCipher cipher, SmsQueue queue, SettingsService gym)
{
    /// <summary>For reading; the defaults (off, test mode) when the row is missing.</summary>
    internal static async Task<SmsSettings> ReadAsync(GymDbContext db, CancellationToken ct) =>
        await db.SmsSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == SmsSettings.SingletonId, ct) ?? new SmsSettings();

    public async Task<SmsStatusDto> StatusAsync(CancellationToken ct = default)
    {
        var s = await ReadAsync(db, ct);
        var balance = await BalanceAsync(s, ct);
        var paused = s.PausedUntil > clock.UtcNow ? s.PausedUntil : null;
        return new SmsStatusDto(
            s.Enabled,
            s.TestMode,
            s.Way,
            SmsQueue.AccountOf(s, cipher) is not null,
            balance,
            s.AccountCheckedAt,
            s.BalanceWarning,
            s.BalanceWarning > 0 && balance < s.BalanceWarning,
            paused,
            paused is null ? null : s.PauseError,
            paused is null ? null : s.PauseAnswer,
            await db.SmsMessages.CountAsync(m => m.State == SmsState.Waiting, ct),
            s.AllowedFrom,
            s.AllowedTo);
    }

    public async Task<SmsSettingsDto> GetAsync(CancellationToken ct = default)
    {
        var s = await ReadAsync(db, ct);
        var password = SmsSecret.Read(cipher, s);
        return new SmsSettingsDto(
            s.Enabled,
            s.TestMode,
            s.UserName,
            password is not null,
            s.Password is not null && password is null,
            s.Sender,
            s.Way,
            s.AllowedFrom,
            s.AllowedTo,
            s.BalanceWarning,
            s.Gateway(),
            s.CertificateFingerprint,
            s.CertificateAcceptedAt,
            SmsJson.Read<SmsAccountStatus?>(s.Account, null),
            s.AccountCheckedAt);
    }

    public async Task<SmsSettingsDto> SaveAsync(SaveSmsSettingsRequest request, int staffId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var s = await RowAsync(ct);
        var now = clock.UtcNow;
        var before = s.Gateway();
        var gateway = request.Gateway ?? before;
        if (gateway.Problem() is { } problem)
        {
            throw new DomainException(problem, "The advanced settings are not valid.");
        }

        var changes = new List<string>();
        Set("enabled", s.Enabled, request.Enabled, v => s.Enabled = v);
        if (s.TestMode && !request.TestMode)
        {
            // What ran in test mode today may run for real today.
            await db.SmsRules.ExecuteUpdateAsync(r => r.SetProperty(x => x.LastRunOn, (DateOnly?)null), ct);
        }

        Set("test", s.TestMode, request.TestMode, v => s.TestMode = v);
        Set("user", s.UserName, Guard.Optional(request.UserName, "User name", SmsSettings.UserNameMaxLength), v => s.UserName = v);
        Set("sender", s.Sender, Guard.Optional(request.Sender, "Sender name", SmsSettings.SenderMaxLength), v => s.Sender = v);
        Set("way", s.Way, Guard.Defined(request.Way, "Way"), v => s.Way = v);
        Set("from", s.AllowedFrom, request.AllowedFrom, v => s.AllowedFrom = v);
        Set("to", s.AllowedTo, request.AllowedTo, v => s.AllowedTo = v);
        Set("warning", s.BalanceWarning, Guard.Range(request.BalanceWarning, "Balance warning", 0, 100_000_000), v => s.BalanceWarning = v);
        if (gateway != before)
        {
            changes.Add("advanced");
            s.Gateway = gateway == new SmsGateway() ? null : SmsJson.Write(gateway);
        }

        // Another server never gets the password that was typed for the first one, nor the trust in its certificate.
        if (!SameServer(before.BaseAddress, gateway.BaseAddress))
        {
            changes.Add("address");
            s.Password = null;
            s.CertificateFingerprint = null;
            s.CertificateAcceptedAt = null;
            s.CertificateAcceptedById = null;
        }

        if (request.Password is { } password)
        {
            if (password.Length > SmsSettings.PasswordMaxLength)
            {
                throw new DomainException("validation", $"Password can be at most {SmsSettings.PasswordMaxLength} characters.");
            }

            changes.Add("password");
            s.Password = password.Length == 0 ? null : SmsSecret.Protect(cipher, password);
        }

        ClearPause(s);
        s.UpdatedAt = now;
        s.UpdatedById = staffId;
        if (changes.Count > 0)
        {
            Audit(now, staffId, AuditActions.MessageSettings, string.Join(", ", changes));
        }

        await db.SaveChangesOrConflictAsync(ct);
        return await GetAsync(ct);

        void Set<T>(string name, T old, T value, Action<T> set)
        {
            if (!EqualityComparer<T>.Default.Equals(old, value))
            {
                changes.Add($"{name}={value}");
                set(value);
            }
        }
    }

    /// <summary>"Check the account": works also when the messages are off or in test mode (the manager asked for it; no message goes out).</summary>
    public async Task<SmsCheckDto> CheckAsync(CancellationToken ct = default)
    {
        var s = await RowAsync(ct);
        if (string.IsNullOrWhiteSpace(s.UserName) || s.Password is null)
        {
            return new SmsCheckDto(SmsError.NotSetUp, null, null);
        }

        if (SmsSecret.Read(cipher, s) is not { Length: > 0 } password)
        {
            return new SmsCheckDto(SmsError.PasswordLost, null, null);
        }

        // The sender name is not asked for here.
        var call = await caller.CheckAccountAsync(s.Gateway(), new SmsAccount(s.UserName, password, s.Sender ?? ""), s.CertificateFingerprint, ct);
        if (call.End != SmsCallEnd.Answered)
        {
            return new SmsCheckDto(
                call.Error, null, call.Answer, call.Certificate, call.CertificateSubject, call.Certificate is not null && s.CertificateFingerprint is not null);
        }

        if (SmsAnswers.Account(call.Body) is not { } account)
        {
            return new SmsCheckDto(SmsAnswers.ErrorOf(SmsAnswers.TextOf(call.Body)) ?? SmsError.Unreadable, null, call.Answer);
        }

        s.Account = SmsJson.Write(account);
        s.AccountCheckedAt = clock.UtcNow;
        ClearPause(s);
        await db.SaveChangesAsync(ct);
        return new SmsCheckDto(null, account, call.Answer);
    }

    /// <summary>The manager compared the fingerprint and accepts this one certificate, instead of an earlier one.</summary>
    public async Task<SmsSettingsDto> AcceptCertificateAsync(AcceptSmsCertificateRequest request, int staffId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var fingerprint = (request.Fingerprint ?? "").Replace(":", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal).ToUpperInvariant();
        if (fingerprint.Length != 64 || !fingerprint.All(char.IsAsciiHexDigit))
        {
            throw new DomainException("validation", "The fingerprint must be 64 hexadecimal characters (SHA-256).");
        }

        var s = await RowAsync(ct);
        var now = clock.UtcNow;
        s.CertificateFingerprint = fingerprint;
        s.CertificateAcceptedAt = now;
        s.CertificateAcceptedById = staffId;
        ClearPause(s);
        Audit(now, staffId, AuditActions.MessageCertificate, fingerprint);
        await db.SaveChangesAsync(ct);
        return await GetAsync(ct);
    }

    /// <summary>One message to one number, now and also outside the allowed hours. In test mode it is only written down.</summary>
    public async Task<SmsTrialDto> TrialAsync(SmsTrialRequest request, int staffId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var s = await ReadAsync(db, ct);
        if (!s.Enabled)
        {
            throw new DomainException("sms_off", "Messages are switched off.");
        }

        var number = SmsNumber.Normalize(request.Number) ?? throw new DomainException("sms_bad_mobile", "This is not a Syrian mobile number.");
        var draft = await SmsSendService.DraftAsync(db, request.TemplateId, request.Text, ct);
        if (draft.ProblemFor(s, request.Values) is { } problem)
        {
            throw new DomainException(problem, "This text cannot be sent as it is.");
        }

        var account = SmsQueue.AccountOf(s, cipher);
        if (!s.TestMode && account is null)
        {
            throw new DomainException("sms_not_set_up", "User name, password or sender name is missing.");
        }

        // The data of a made-up member, so no real one's goes to a test number.
        var today = clock.Today;
        var gymName = (await gym.GetAsync(ct)).GymName;
        var sample = new SmsRecipient(Guid.Empty, 0, "أحمد", "أحمد محمد", number, false, null, null, 30, today.AddDays(-27), today.AddDays(3));
        var (messages, _) = SmsRecipients.Fill(draft, [sample], gymName, today, request.Values, s.Gateway().ValueSeparator);
        var now = clock.UtcNow;
        var row = messages[0].ToRow(draft, SmsKind.Trial, s.TestMode, now, now, staffId);
        row.MemberId = null;
        row.MemberName = "";
        if (!s.TestMode)
        {
            row.State = SmsState.Sending;
            row.ClaimedAt = now;
            row.Attempts = 1;
        }

        db.SmsMessages.Add(row);
        await db.SaveChangesAsync(ct);
        if (!s.TestMode)
        {
            // Not given up when the app stops waiting: what happened to the message must be written down.
            await queue.SendNowAsync(row, s, account!, CancellationToken.None);
        }

        return new SmsTrialDto(row.State, row.Error, row.JobId, row.Answer, row.Text, row.Parts);
    }

    /// <summary>The last known balance less what was sent since.</summary>
    internal async Task<decimal?> BalanceAsync(SmsSettings s, CancellationToken ct)
    {
        if (SmsJson.Read<SmsAccountStatus?>(s.Account, null)?.Balance is not { } balance || s.AccountCheckedAt is not { } at)
        {
            return null;
        }

        var used = await db.SmsMessages.Where(m => m.SentAt > at && !m.IsTest && m.State != SmsState.Failed).SumAsync(m => (int?)m.Parts, ct) ?? 0;
        return balance - used;
    }

    private async Task<SmsSettings> RowAsync(CancellationToken ct)
    {
        if (await db.SmsSettings.FirstOrDefaultAsync(x => x.Id == SmsSettings.SingletonId, ct) is { } row)
        {
            return row;
        }

        row = new SmsSettings();
        db.SmsSettings.Add(row);
        return row;
    }

    private void Audit(DateTime now, int staffId, string action, string detail) =>
        AuditService.Add(db, now, staffId, action, AuditEntities.Messages, "settings", null, null, detail);

    private static void ClearPause(SmsSettings s)
    {
        s.PausedUntil = null;
        s.PauseError = null;
        s.PauseAnswer = null;
        s.PauseCount = 0;
    }

    private static bool SameServer(string one, string other) =>
        Uri.TryCreate(one, UriKind.Absolute, out var a) && Uri.TryCreate(other, UriKind.Absolute, out var b)
        && string.Equals(a.Host, b.Host, StringComparison.OrdinalIgnoreCase) && a.Port == b.Port;
}
