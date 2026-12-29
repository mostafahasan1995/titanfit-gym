namespace Gym.Domain;

/// <summary>
/// The "advanced" part of the message settings: everything about Syriatel's pages that is only known for certain after the
/// contract. Data, not code: a surprise is corrected in the settings, without a new version. The defaults are what its PDF
/// and its contact say (docs/PLAN.md "Messages").
/// </summary>
public sealed record SmsGateway
{
    public const string DefaultAddress = "https://bms.syriatel.sy/API/";

    public string BaseAddress { get; init; } = DefaultAddress;

    // The four pages.
    public string SendPage { get; init; } = "SendSMS.aspx";

    public string TemplatePage { get; init; } = "SendTemplateSMS.aspx";

    public string AccountPage { get; init; } = "CheckUserStatus.aspx";

    public string JobPage { get; init; } = "CheckJobStatus.aspx";

    // The names of the parameters.
    public string UserParameter { get; init; } = "user_name";

    public string PasswordParameter { get; init; } = "password";

    public string SenderParameter { get; init; } = "sender";

    public string ToParameter { get; init; } = "to";

    public string TextParameter { get; init; } = "msg";

    public string JobNameParameter { get; init; } = "job_name";

    public string TemplateCodeParameter { get; init; } = "template_code";

    public string ValuesParameter { get; init; } = "param_list";

    public string AccountParameter { get; init; } = "target_user_name";

    public string JobIdParameter { get; init; } = "job_id";

    /// <summary>More parameters for the two sending pages, as in an address: <c>name=value&amp;name=value</c>. Usually empty.</summary>
    public string ExtraParameters { get; init; } = "";

    public SmsNumberFormat TemplateNumbers { get; init; } = SmsNumberFormat.Local;

    public SmsNumberFormat TextNumbers { get; init; } = SmsNumberFormat.International;

    /// <summary>Between the values of a template.</summary>
    public string ValueSeparator { get; init; } = ";";

    /// <summary>Between the numbers of one free text.</summary>
    public string NumberSeparator { get; init; } = ";";

    /// <summary>How a good answer looks (a .NET pattern); a group named <c>job</c> is the job number.</summary>
    public string GoodAnswer { get; init; } = SmsAnswers.DefaultGoodAnswer;

    /// <summary>The most numbers in one free text.</summary>
    public int NumbersPerCall { get; init; } = 50;

    /// <summary>The longest list of parameters a server takes (2048 on a usual Windows server): fewer numbers per call above it.</summary>
    public int AddressLength { get; init; } = 2000;

    /// <summary>How long a call waits for its answer.</summary>
    public int TimeoutSeconds { get; init; } = 60;

    /// <summary>The pause between two calls.</summary>
    public int PauseMilliseconds { get; init; } = 1000;

    /// <summary>What is wrong with these settings, or null.</summary>
    public string? Problem()
    {
        if (!Uri.TryCreate(BaseAddress, UriKind.Absolute, out var address) || address.Scheme != Uri.UriSchemeHttps
            || address.UserInfo.Length > 0 || address.Query.Length > 0 || address.Fragment.Length > 0)
        {
            return "sms_bad_address";
        }

        string[] pages = [SendPage, TemplatePage, AccountPage, JobPage];
        string[] names =
        [
            UserParameter, PasswordParameter, SenderParameter, ToParameter, TextParameter, TemplateCodeParameter, ValuesParameter,
            AccountParameter, JobIdParameter,
        ];
        if (pages.Any(p => string.IsNullOrWhiteSpace(p) || p.Length > 200 || p.IndexOfAny(['?', '#', ' ', ':', '\\', '@']) >= 0 || p.StartsWith("//", StringComparison.Ordinal)))
        {
            return "sms_bad_page";
        }

        // Only the name of the job may be left out.
        if (names.Any(string.IsNullOrWhiteSpace)
            || names.Append(JobNameParameter).Any(n => n is null || n.Length > 60 || n.IndexOfAny(['&', '=', '?', '#', ' ']) >= 0))
        {
            return "sms_bad_parameter";
        }

        if (string.IsNullOrEmpty(ValueSeparator) || string.IsNullOrEmpty(NumberSeparator) || ValueSeparator.Length > 5 || NumberSeparator.Length > 5
            || ExtraParameters is null || ExtraParameters.Length > 300 || ExtraParameters.Contains('#', StringComparison.Ordinal))
        {
            return "sms_bad_separator";
        }

        if (GoodAnswer is null || GoodAnswer.Length > 300 || !SmsAnswers.IsPattern(GoodAnswer))
        {
            return "sms_bad_pattern";
        }

        return NumbersPerCall is < 1 or > 500 || AddressLength is < 200 or > 100_000 || TimeoutSeconds is < 5 or > 300 || PauseMilliseconds is < 0 or > 60_000 ? "sms_bad_number" : null;
    }
}
