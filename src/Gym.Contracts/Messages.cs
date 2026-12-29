namespace Gym.Contracts;

// Messages to the members' phones through Syriatel (docs/PLAN.md "Messages"). Only the server talks to Syriatel; the apps ask
// the server. The password is never in an answer: only whether one is set.

/// <summary>Where the messages stand: the line at the top of the pages.</summary>
/// <param name="IsSetUp">User name, password and sender name are there.</param>
/// <param name="Balance">Syriatel's last balance, less what was sent since; null while it was never read.</param>
/// <param name="IsLow">Below <paramref name="BalanceWarning"/>.</param>
/// <param name="PausedUntil">The queue waits after a problem; it goes on by itself then.</param>
public sealed record SmsStatusDto(
    bool Enabled,
    bool TestMode,
    SmsWay Way,
    bool IsSetUp,
    decimal? Balance,
    DateTime? BalanceAt,
    int BalanceWarning,
    bool IsLow,
    DateTime? PausedUntil,
    SmsError? PauseError,
    string? PauseAnswer,
    int Waiting,
    TimeOnly AllowedFrom,
    TimeOnly AllowedTo);

/// <summary>What the Send page offers.</summary>
public sealed record SmsOptionsDto(SmsStatusDto Status, IReadOnlyList<SmsTemplateDto> Templates, IReadOnlyList<SmsPlanDto> Plans);

public sealed record SmsPlanDto(int Id, int Days);

/// <param name="Number">The mobile number as <c>09XXXXXXXX</c>, or null when <paramref name="Phone"/> is not one.</param>
public sealed record SmsMemberDto(Guid Id, string MemberNoText, string FullName, string? Phone, string? Number, bool NoMessages, DateOnly? EndDate);

/// <summary>Who gets what, and when.</summary>
/// <param name="Value">The days of <see cref="SmsAudience.EndingSoon"/> and <see cref="SmsAudience.Ended"/>, the plan of <see cref="SmsAudience.Plan"/>.</param>
/// <param name="Text">A free text, when there is no template.</param>
/// <param name="Values">The typed blanks: number → text.</param>
/// <param name="SendAt">The gym's local time, or null for now.</param>
/// <param name="RequestId">Made once per press of Send: the same one again is the same sending.</param>
public sealed record SmsSendRequest(
    SmsAudience Audience,
    int? Value = null,
    IReadOnlyList<Guid>? MemberIds = null,
    int? TemplateId = null,
    string? Text = null,
    IReadOnlyDictionary<int, string>? Values = null,
    DateTime? SendAt = null,
    Guid RequestId = default);

/// <param name="Messages">How many messages go out (one per number and text).</param>
/// <param name="Parts">What they take off the balance.</param>
/// <param name="Samples">The first ones, with the real data.</param>
/// <param name="WithoutNumber">Members of the audience without a valid mobile number.</param>
/// <param name="NoMessages">Members of the audience who want no messages.</param>
/// <param name="SameNumber">Members who share a number with another one and get the same text: one message for them.</param>
/// <param name="Problem">Why Send would be refused now (an error code), or null.</param>
/// <param name="StartsAt">When the first one leaves (UTC), by the allowed hours.</param>
public sealed record SmsPreviewDto(
    int Messages,
    int Parts,
    int MaxParts,
    IReadOnlyList<SmsPreviewItemDto> Samples,
    IReadOnlyList<SmsMemberDto> WithoutNumber,
    int NoMessages,
    int SameNumber,
    decimal? Balance,
    string? Problem,
    DateTime StartsAt);

public sealed record SmsPreviewItemDto(Guid? MemberId, string MemberName, string Number, string Text, int Characters, int Parts);

public sealed record SmsBatchDto(int Id, int Total, bool IsTest, DateTime ScheduledAt);

/// <summary>The numbers of an audience, for an advertisement on Syriatel's own site.</summary>
public sealed record SmsNumbersDto(IReadOnlyList<SmsNumberRowDto> Rows, int WithoutNumber, int NoMessages);

/// <param name="Number"><c>9639XXXXXXXX</c>.</param>
public sealed record SmsNumberRowDto(string Number, string Name);

public sealed record SmsTemplateDto(
    int Id,
    string? Key,
    string Name,
    string? Code,
    string Text,
    IReadOnlyList<SmsBlankDef> Blanks,
    SmsTemplateState State,
    string? Notes,
    DateOnly? StateDate,
    DateTime UpdatedAt,
    bool IsUsedByRule = false);

public sealed record SaveSmsTemplateRequest(
    string Name,
    string? Code,
    string Text,
    IReadOnlyList<SmsBlankDef>? Blanks,
    SmsTemplateState State,
    string? Notes = null,
    DateOnly? StateDate = null);

public sealed record SmsRuleDto(
    SmsRuleKind Kind,
    bool Enabled,
    int? TemplateId,
    IReadOnlyList<int> Days,
    TimeOnly Hour,
    int CameWithinDays,
    IReadOnlyDictionary<int, string> Values,
    DateOnly? LastRunOn);

public sealed record SaveSmsRuleRequest(
    bool Enabled,
    int? TemplateId,
    IReadOnlyList<int>? Days,
    TimeOnly Hour,
    int CameWithinDays = SmsRule.DefaultCameWithin,
    IReadOnlyDictionary<int, string>? Values = null);

/// <summary>Who would get an automatic message today.</summary>
/// <param name="Already">Members who got this one already.</param>
/// <param name="Problem">Why it would not run (an error code), or null.</param>
public sealed record SmsRulePreviewDto(
    IReadOnlyList<SmsPreviewItemDto> Items, IReadOnlyList<SmsMemberDto> WithoutNumber, int NoMessages, int Already, string? Problem);

/// <param name="CanResend">Failed, not delivered, unknown or cancelled, and not sent again yet.</param>
public sealed record SmsMessageDto(
    long Id,
    Guid? MemberId,
    string MemberName,
    string Number,
    SmsKind Kind,
    string? TemplateName,
    string Text,
    int Parts,
    SmsState State,
    bool IsTest,
    SmsError? Error,
    string? JobId,
    string? Answer,
    DateTime NotBefore,
    DateTime CreatedAt,
    string? CreatedBy,
    DateTime? SentAt,
    DateTime StateAt,
    bool CanResend,
    bool CanCancel);

/// <param name="States">How many of each state in the whole filter, not only this page.</param>
public sealed record SmsLogDto(
    IReadOnlyList<SmsMessageDto> Items, int Total, int Page, int PageSize, int Parts, IReadOnlyDictionary<SmsState, int> States);

/// <summary>The messages of one day or month.</summary>
/// <param name="Period">The day, or the first day of the month.</param>
/// <param name="Sent">Left the PC with a job number (delivered or not).</param>
/// <param name="Parts">What <paramref name="Sent"/> took off the balance.</param>
public sealed record SmsTotalDto(DateOnly Period, int Sent, int Parts, int Delivered, int NotDelivered, int Failed, int Unknown, int Test);

/// <summary>Messages to send again or to cancel.</summary>
/// <param name="MaybeSent">Also the unknown ones: they may arrive twice.</param>
public sealed record SmsIdsRequest(IReadOnlyList<long> Ids, bool MaybeSent = false);

/// <param name="Skipped">Not in a state for it (any more).</param>
public sealed record SmsChangedDto(int Changed, int Skipped);

/// <summary>The settings; the password only as "set" or "not set".</summary>
/// <param name="PasswordLost">A password is stored that this PC cannot read (a backup of another PC): enter it again.</param>
public sealed record SmsSettingsDto(
    bool Enabled,
    bool TestMode,
    string? UserName,
    bool PasswordSet,
    bool PasswordLost,
    string? Sender,
    SmsWay Way,
    TimeOnly AllowedFrom,
    TimeOnly AllowedTo,
    int BalanceWarning,
    SmsGateway Gateway,
    string? CertificateFingerprint,
    DateTime? CertificateAcceptedAt,
    SmsAccountStatus? Account,
    DateTime? AccountCheckedAt);

/// <param name="Password">Null keeps the stored one; an empty text removes it.</param>
public sealed record SaveSmsSettingsRequest(
    bool Enabled,
    bool TestMode,
    string? UserName,
    string? Password,
    string? Sender,
    SmsWay Way,
    TimeOnly AllowedFrom,
    TimeOnly AllowedTo,
    int BalanceWarning,
    SmsGateway? Gateway = null)
{
    /// <summary>Without the password: a record prints its values.</summary>
    public override string ToString() => $"{nameof(SaveSmsSettingsRequest)} {{ {nameof(UserName)} = {UserName} }}";
}

/// <summary>What "Check the account" found.</summary>
/// <param name="Answer">What Syriatel answered, as it came but without the password.</param>
/// <param name="Certificate">The fingerprint of a certificate to accept (<see cref="SmsError.Certificate"/>).</param>
/// <param name="CertificateChanged">Another certificate was accepted before: Syriatel changed it, or somebody is in between.</param>
public sealed record SmsCheckDto(
    SmsError? Error, SmsAccountStatus? Account, string? Answer, string? Certificate = null, string? CertificateSubject = null, bool CertificateChanged = false);

public sealed record AcceptSmsCertificateRequest(string Fingerprint);

/// <summary>One test message to one number, by a template or as a free text.</summary>
public sealed record SmsTrialRequest(string Number, int? TemplateId = null, string? Text = null, IReadOnlyDictionary<int, string>? Values = null);

/// <summary>What happened to the test message, with the raw answer (without the password).</summary>
public sealed record SmsTrialDto(SmsState State, SmsError? Error, string? JobId, string? Answer, string Text, int Parts);
