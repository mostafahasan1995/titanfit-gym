using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace Gym.Domain;

/// <summary>What Syriatel said to a send call: a job number, or an error.</summary>
public sealed record SmsSendAnswer(string? JobId, SmsError? Error)
{
    public bool IsGood => Error is null;
}

/// <summary>What <c>CheckUserStatus</c> says about the account. Dates stay as Syriatel writes them (the form is not documented).</summary>
public sealed record SmsAccountStatus(
    string? Name,
    TimeOnly? AccessFrom,
    TimeOnly? AccessTo,
    bool? UsingApi,
    decimal? Balance,
    string? ExpiryDate,
    bool? Active);

/// <summary>What <c>CheckJobStatus</c> says about a job.</summary>
/// <param name="ByNumber">The state of each number that has a line (<see cref="SmsNumber"/> form).</param>
public sealed record SmsJobStatus(int Delivered, int NotDelivered, int Failed, int Processing, IReadOnlyDictionary<string, SmsState> ByNumber)
{
    public int Total => Delivered + NotDelivered + Failed + Processing;

    /// <summary>
    /// The final state of one number of the job, or null when it is still on its way. Without a line for the number only a
    /// summary where all of the job is in one state tells it.
    /// </summary>
    public SmsState? StateOf(string number)
    {
        if (ByNumber.TryGetValue(number, out var state))
        {
            return state == SmsState.Sent ? null : state;
        }

        return Processing > 0 || Total == 0 ? null
            : Delivered == Total ? SmsState.Delivered
            : NotDelivered == Total ? SmsState.NotDelivered
            : Failed == Total ? SmsState.Failed
            : null;
    }
}

/// <summary>Reads the plain-text answers of Syriatel's pages (its PDF "BMS API"), leniently.</summary>
public static partial class SmsAnswers
{
    /// <summary>A whole number: the job number.</summary>
    public const string DefaultGoodAnswer = @"^\s*\d+\s*$";

    /// <summary>The most characters of an answer that are kept.</summary>
    public const int MaxLength = 1500;

    private static readonly TimeSpan PatternTimeout = TimeSpan.FromMilliseconds(250);

    /// <summary>The sentences of the PDF, by the words that tell them apart.</summary>
    private static readonly (string Words, SmsError Error)[] Sentences =
    [
        ("missing required parameter", SmsError.MissingParameters),
        ("password is incorrect", SmsError.WrongLogin),
        ("user isn't active", SmsError.NotActive),
        ("user is not active", SmsError.NotActive),
        ("permission to use api", SmsError.NoApiRight),
        ("can't perform this action", SmsError.NotAllowed),
        ("invalid date format", SmsError.BadDate),
        ("invalid mobile number", SmsError.BadNumber),
        ("sender doesn't exist", SmsError.WrongSender),
        ("not allowed to send during this period", SmsError.OutsideHours),
        ("have enough balance", SmsError.NoBalance),
        ("internal error", SmsError.Internal),
        ("job id doesn't exist", SmsError.JobNotFound),
        ("belong to the parent account", SmsError.AccountNotFound),
    ];

    /// <summary>The text of an answer: without the HTML a page may put around or after it.</summary>
    public static string TextOf(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "";
        }

        var page = HtmlStart().Match(raw);
        var text = page.Success && raw[..page.Index].Trim().Length > 0 ? raw[..page.Index] : raw;
        text = Invisible().Replace(text, " ");
        text = WebUtility.HtmlDecode(Tag().Replace(text, " "));
        return text.Trim('\uFEFF', ' ', '\r', '\n', '\t');
    }

    /// <param name="goodAnswer">How a good answer looks (settings); a group named <c>job</c> is the job number, else its first digits.</param>
    public static SmsSendAnswer Send(string? raw, string goodAnswer = DefaultGoodAnswer)
    {
        var text = TextOf(raw);
        if (IsPattern(goodAnswer))
        {
            try
            {
                var match = Regex.Match(text, goodAnswer, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, PatternTimeout);
                if (match.Success)
                {
                    var job = match.Groups["job"] is { Success: true } group ? group.Value : Digits().Match(match.Value).Value;
                    return new SmsSendAnswer(job.Length == 0 ? null : job.Length <= 64 ? job : job[..64], null);
                }
            }
            catch (RegexMatchTimeoutException)
            {
                // A pattern that takes for ever finds nothing.
            }
        }

        return new SmsSendAnswer(null, ErrorOf(text) ?? SmsError.Unreadable);
    }

    /// <summary>The error a sentence stands for, or null when it is none of them.</summary>
    public static SmsError? ErrorOf(string? text)
    {
        var plain = Spaces().Replace((text ?? "").Replace('’', '\'').Replace('‘', '\'').Replace('`', '\''), " ").ToLowerInvariant();
        foreach (var (words, error) in Sentences)
        {
            if (plain.Contains(words, StringComparison.Ordinal))
            {
                return error;
            }
        }

        return null;
    }

    /// <summary>The account, or null when the answer is not one.</summary>
    public static SmsAccountStatus? Account(string? raw)
    {
        var text = TextOf(raw);
        var balance = Field(text, "SMSBalance");
        var active = Field(text, "Active");
        if (balance is null && active is null)
        {
            return null;
        }

        var name = Member.JoinNames(Field(text, "FirstName"), Field(text, "LastName"));
        return new SmsAccountStatus(
            name.Length == 0 ? null : name,
            Time(Field(text, "AccessTimeStart")),
            Time(Field(text, "AccessTimeEnd")),
            Flag(Field(text, "UsingAPI")),
            decimal.TryParse(balance, NumberStyles.Number, CultureInfo.InvariantCulture, out var number) ? number : null,
            Field(text, "ExpiryDate") is { Length: > 0 } expiry ? expiry : null,
            Flag(active));
    }

    /// <summary>The job, or null when the answer is not one.</summary>
    public static SmsJobStatus? Job(string? raw)
    {
        var text = TextOf(raw);
        var byNumber = new Dictionary<string, SmsState>(StringComparer.Ordinal);
        foreach (Match line in JobLine().Matches(text))
        {
            if (SmsNumber.Normalize(line.Groups["to"].Value) is { } number)
            {
                byNumber[number] = StateOf(line.Groups["status"].Value);
            }
        }

        var counts = JobCounts().Matches(text);
        if (byNumber.Count == 0 && counts.Count == 0)
        {
            return null;
        }

        return new SmsJobStatus(Sum(counts, "d"), Sum(counts, "u"), Sum(counts, "f"), Sum(counts, "p"), byNumber);
    }

    /// <summary>True for a pattern that .NET can read.</summary>
    public static bool IsPattern(string? pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return false;
        }

        try
        {
            _ = new Regex(pattern, RegexOptions.None, PatternTimeout);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static SmsState StateOf(string status)
    {
        var plain = new string(status.Where(char.IsLetter).ToArray()).ToLowerInvariant();
        return plain.StartsWith("undeliver", StringComparison.Ordinal) || plain.StartsWith("notdeliver", StringComparison.Ordinal) ? SmsState.NotDelivered
            : plain.StartsWith("deliver", StringComparison.Ordinal) ? SmsState.Delivered
            : plain.StartsWith("fail", StringComparison.Ordinal) ? SmsState.Failed
            : SmsState.Sent;
    }

    private static int Sum(MatchCollection matches, string group) =>
        matches.Sum(m => int.TryParse(m.Groups[group].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0);

    private static string? Field(string text, string name)
    {
        var match = Regex.Match(
            text, $@"(?:^|[,\s]){name}\s*:\s*(?<value>[^,\r\n]*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, PatternTimeout);
        return match.Success ? match.Groups["value"].Value.Trim() : null;
    }

    private static bool? Flag(string? value) => value?.Trim().TrimEnd('.').ToLowerInvariant() switch
    {
        "true" or "1" or "yes" or "y" or "active" => true,
        "false" or "0" or "no" or "n" or "inactive" => false,
        _ => null,
    };

    /// <summary>HHMM as Syriatel writes it (900 = 09:00), also with a colon; 2400 is the end of the day.</summary>
    private static TimeOnly? Time(string? value)
    {
        var digits = SearchText.DigitsOnly(value);
        if (digits.Length is 0 or > 4 || !int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            return null;
        }

        var (hour, minute) = (number / 100, number % 100);
        return hour == 24 && minute == 0 ? new TimeOnly(23, 59) : hour < 24 && minute < 60 ? new TimeOnly(hour, minute) : null;
    }

    [GeneratedRegex(@"<!doctype|<html", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HtmlStart();

    [GeneratedRegex(@"<(script|style|head)\b.*?</\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Invisible();

    [GeneratedRegex(@"</?[a-z!][^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();

    [GeneratedRegex(@"\d+", RegexOptions.CultureInvariant)]
    private static partial Regex Digits();

    [GeneratedRegex(@"\bTo\s*:\s*(?<to>\+?\d+).*?\bStatus\s*:\s*(?<status>[^,\r\n]*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JobLine();

    [GeneratedRegex(
        @"(?<!Un)Delivered\s*:\s*(?<d>\d+)\s*,\s*UnDelivered\s*:\s*(?<u>\d+)\s*,\s*Failed\s*:\s*(?<f>\d+)\s*,\s*Processing\s*:\s*(?<p>\d+)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JobCounts();
}
