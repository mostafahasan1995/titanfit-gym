namespace Gym.Domain;

/// <summary>
/// The settings of the messages (one row, <see cref="SingletonId"/>). Off and in test mode at first: nothing leaves the PC
/// until the manager says so.
/// </summary>
public class SmsSettings
{
    public const int SingletonId = 1;
    public const int UserNameMaxLength = 100;
    public const int PasswordMaxLength = 200;
    public const int SenderMaxLength = 50;
    public const int DefaultBalanceWarning = 10_000;

    public int Id { get; set; } = SingletonId;

    public bool Enabled { get; set; }

    public bool TestMode { get; set; } = true;

    public string? UserName { get; set; }

    /// <summary>Encrypted (SmsSecret); never leaves the server.</summary>
    public byte[]? Password { get; set; }

    public string? Sender { get; set; }

    public SmsWay Way { get; set; }

    public TimeOnly AllowedFrom { get; set; } = new(9, 0);

    public TimeOnly AllowedTo { get; set; } = new(21, 0);

    /// <summary>A warning below this many messages; 0 = no warning.</summary>
    public int BalanceWarning { get; set; } = DefaultBalanceWarning;

    /// <summary>The advanced part (<see cref="SmsGateway"/> as JSON), or null for the defaults.</summary>
    public string? Gateway { get; set; }

    /// <summary>SHA-256 of the one certificate the manager accepted (when the normal check fails), or null.</summary>
    public string? CertificateFingerprint { get; set; }

    public DateTime? CertificateAcceptedAt { get; set; }

    public int? CertificateAcceptedById { get; set; }

    /// <summary>The last account answer (<see cref="SmsAccountStatus"/> as JSON), or null.</summary>
    public string? Account { get; set; }

    public DateTime? AccountCheckedAt { get; set; }

    /// <summary>The queue waits until then after a problem of the account or the connection.</summary>
    public DateTime? PausedUntil { get; set; }

    public SmsError? PauseError { get; set; }

    /// <summary>What Syriatel said (without the password), or null.</summary>
    public string? PauseAnswer { get; set; }

    /// <summary>Problems in a row: the pause grows with them.</summary>
    public int PauseCount { get; set; }

    /// <summary>
    /// The database's epoch the queue was last worked on in. Another one means the database was restored since: what waited in
    /// the backup may have been sent after it, so it is cancelled and not sent twice.
    /// </summary>
    public Guid? Epoch { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public int? UpdatedById { get; set; }
}

/// <summary>A text with blanks that Syriatel approves: the management adds it here with the code it gets.</summary>
public class SmsTemplate
{
    public const int KeyMaxLength = 32;
    public const int NameMaxLength = 100;
    public const int CodeMaxLength = 100;
    public const int NotesMaxLength = 500;

    public int Id { get; set; }

    /// <summary>The four ready drafts; null for the gym's own.</summary>
    public string? Key { get; set; }

    public string Name { get; set; } = "";

    /// <summary>Syriatel's code of the approved template, or null while there is none.</summary>
    public string? Code { get; set; }

    public string Text { get; set; } = "";

    /// <summary>What fills each blank (<see cref="SmsBlankDef"/> list as JSON).</summary>
    public string Blanks { get; set; } = "[]";

    public SmsTemplateState State { get; set; }

    public string? Notes { get; set; }

    /// <summary>The day of its state (sent, approved…).</summary>
    public DateOnly? StateDate { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public int? UpdatedById { get; set; }
}

/// <summary>An automatic message, one row per kind. All off at first.</summary>
public class SmsRule
{
    public const int DefaultCameWithin = 7;

    public int Id { get; set; }

    public SmsRuleKind Kind { get; set; }

    public bool Enabled { get; set; }

    public int? TemplateId { get; set; }

    /// <summary>Before the end (<see cref="SmsRuleKind.EndingSoon"/>) or after it (<see cref="SmsRuleKind.StillAttending"/>).</summary>
    public int[] Days { get; set; } = [];

    public TimeOnly Hour { get; set; } = new(12, 0);

    /// <summary>Still attending: he came in the last N days.</summary>
    public int CameWithinDays { get; set; } = DefaultCameWithin;

    /// <summary>The texts for the typed blanks of the template (number → text, JSON).</summary>
    public string Values { get; set; } = "{}";

    /// <summary>The last day it ran, so it runs once a day.</summary>
    public DateOnly? LastRunOn { get; set; }

    /// <summary>Welcome: only members who joined since it was switched on.</summary>
    public DateTime? EnabledAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public int? UpdatedById { get; set; }
}

/// <summary>One press of Send, or one run of a rule.</summary>
public class SmsBatch
{
    public int Id { get; set; }

    /// <summary>Given by the app, so a second press of Send is the same batch.</summary>
    public Guid RequestId { get; set; }

    public SmsKind Kind { get; set; }

    public SmsAudience? Audience { get; set; }

    /// <summary>The days or the plan of the audience.</summary>
    public int? AudienceValue { get; set; }

    public int? TemplateId { get; set; }

    /// <summary>The text with its blanks.</summary>
    public string Text { get; set; } = "";

    /// <summary>When it was asked to go (UTC).</summary>
    public DateTime ScheduledAt { get; set; }

    /// <summary>How many messages it has.</summary>
    public int Total { get; set; }

    public bool IsTest { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>Null: the program (a rule).</summary>
    public int? CreatedById { get; set; }
}

/// <summary>One message to one number: the queue and the log in one.</summary>
public class SmsMessage
{
    public const int NameMaxLength = 320;
    public const int NumberMaxLength = 16;
    public const int DedupeKeyMaxLength = 64;
    public const int JobIdMaxLength = 64;

    public long Id { get; set; }

    public int? BatchId { get; set; }

    public Guid? MemberId { get; set; }

    /// <summary>The member's name on that day.</summary>
    public string MemberName { get; set; } = "";

    /// <summary><c>09XXXXXXXX</c>.</summary>
    public string Number { get; set; } = "";

    public SmsKind Kind { get; set; }

    public int? TemplateId { get; set; }

    /// <summary>The template's name on that day.</summary>
    public string? TemplateName { get; set; }

    /// <summary>Syriatel's code on that day.</summary>
    public string? TemplateCode { get; set; }

    /// <summary>The values of the blanks, in order.</summary>
    public string[] Values { get; set; } = [];

    /// <summary>The whole text, with its blanks filled.</summary>
    public string Text { get; set; } = "";

    public int Parts { get; set; }

    public SmsState State { get; set; }

    public bool IsTest { get; set; }

    /// <summary>One reminder per membership, rule and N (<see cref="SmsRuleDates.Key"/>); null for messages sent by hand.</summary>
    public string? DedupeKey { get; set; }

    /// <summary>Not before (UTC).</summary>
    public DateTime NotBefore { get; set; }

    /// <summary>A reminder is only good on this day; later it is cancelled.</summary>
    public DateOnly? ExpiresOn { get; set; }

    public int Attempts { get; set; }

    public DateTime? ClaimedAt { get; set; }

    public DateTime? SentAt { get; set; }

    public string? JobId { get; set; }

    /// <summary>What Syriatel answered, as it came but without the password.</summary>
    public string? Answer { get; set; }

    public SmsError? Error { get; set; }

    /// <summary>When its job is asked about next.</summary>
    public DateTime? NextCheckAt { get; set; }

    public int Checks { get; set; }

    public DateTime StateAt { get; set; }

    /// <summary>The failed message this one sends again.</summary>
    public long? ResentOfId { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>Null: the program (a rule).</summary>
    public int? CreatedById { get; set; }
}
