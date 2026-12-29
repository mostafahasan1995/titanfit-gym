namespace Gym.Domain;

/// <summary>How messages leave: Syriatel's approved templates (the API contract) or any text.</summary>
public enum SmsWay
{
    Template,
    FreeText,
}

/// <summary>Where a template stands with Syriatel.</summary>
public enum SmsTemplateState
{
    Draft,
    Sent,
    Approved,
    Stopped,
}

/// <summary>What fills a blank of a template.</summary>
public enum SmsBlank
{
    /// <summary>Typed when sending (one value for everybody).</summary>
    Typed,
    FirstName,
    FullName,
    Plan,
    StartDate,
    EndDate,
    DaysLeft,
    GymName,
}

/// <summary>The automatic messages.</summary>
public enum SmsRuleKind
{
    /// <summary>N days before the membership ends.</summary>
    EndingSoon,

    /// <summary>The membership ended and he still comes without renewing; those who left get nothing.</summary>
    StillAttending,

    /// <summary>The first membership of a new member.</summary>
    Welcome,
}

/// <summary>Where a message comes from.</summary>
public enum SmsKind
{
    Manual,
    EndingSoon,
    StillAttending,
    Welcome,

    /// <summary>"Send one test message" of the settings.</summary>
    Trial,
}

public enum SmsState
{
    /// <summary>In the queue.</summary>
    Waiting,

    /// <summary>Claimed by the worker: the call is running (found after a restart: <see cref="Unknown"/>).</summary>
    Sending,

    /// <summary>Syriatel took it and gave a job number.</summary>
    Sent,
    Delivered,
    NotDelivered,
    Failed,

    /// <summary>It left the PC and no clear answer came: maybe sent. Never sent again by itself.</summary>
    Unknown,
    Cancelled,

    /// <summary>Written in test mode: nothing left the PC.</summary>
    Test,
}

public enum SmsAudience
{
    All,
    Active,

    /// <summary>The membership ends within N days.</summary>
    EndingSoon,

    /// <summary>Ended and not renewed (optional: within the last N days).</summary>
    Ended,

    /// <summary>Ended, and he came since without renewing.</summary>
    StillAttending,

    /// <summary>A valid membership of one plan.</summary>
    Plan,

    /// <summary>Picked by hand.</summary>
    Picked,
}

/// <summary>The form a mobile number has in a call.</summary>
public enum SmsNumberFormat
{
    /// <summary>09XXXXXXXX.</summary>
    Local,

    /// <summary>9639XXXXXXXX.</summary>
    International,
}

/// <summary>Why a message or a check did not work. Stored and sent by name; the app says it in words.</summary>
public enum SmsError
{
    // Sentences of Syriatel.
    MissingParameters,
    WrongLogin,
    NotActive,
    NoApiRight,
    NotAllowed,
    BadDate,
    BadNumber,
    WrongSender,
    OutsideHours,
    NoBalance,
    Internal,
    JobNotFound,
    AccountNotFound,

    /// <summary>An answer that is neither a job number nor a sentence we know (kept as it came).</summary>
    Unreadable,

    // The way to Syriatel.

    /// <summary>No connection (no internet, or the address is not Syrian): nothing left the PC.</summary>
    NoConnection,

    /// <summary>The server refused us (403): the internet address is not Syrian.</summary>
    Blocked,

    /// <summary>The page does not exist (404) or the server sends us somewhere else.</summary>
    WrongAddress,

    /// <summary>The certificate is not a known one: the manager has to accept it once.</summary>
    Certificate,

    /// <summary>The call left and no answer came.</summary>
    NoAnswer,

    /// <summary>The server answered with an error of its own (5xx).</summary>
    ServerError,

    // Our side.

    /// <summary>User name, password or sender name missing.</summary>
    NotSetUp,

    /// <summary>The stored password cannot be read (another PC's key): enter it again.</summary>
    PasswordLost,

    /// <summary>Only approved templates can be sent, and this message has no Syriatel template code.</summary>
    NoTemplateCode,

    /// <summary>A reminder that could not leave on its day.</summary>
    TooLate,

    /// <summary>Another member with the same number got the same text.</summary>
    SameNumber,

    /// <summary>The server stopped in the middle of the call.</summary>
    Interrupted,

    /// <summary>Cancelled by a person.</summary>
    ByHand,

    /// <summary>It waited in a backup that was restored since: maybe it was sent after that backup.</summary>
    Restored,
}

/// <summary>What fills one blank of a template: <c>(1)</c>, <c>(2)</c>…</summary>
/// <param name="Label">What to type, for <see cref="SmsBlank.Typed"/> ("the day off").</param>
public sealed record SmsBlankDef(int Number, SmsBlank Source, string? Label = null);
