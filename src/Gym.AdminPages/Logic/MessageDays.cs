using Gym.Domain;

namespace Gym.Admin.Logic;

/// <summary>The days of an automatic message as they are typed: "3", "7, 3", "٧، ٣" or "7 3".</summary>
public static class MessageDays
{
    /// <summary>A reminder on the last day is 0 days before the end; after the end the first day is 1.</summary>
    public static int Min(SmsRuleKind kind) => kind == SmsRuleKind.EndingSoon ? 0 : 1;

    /// <summary>The numbers, or null when there is none or one is not valid.</summary>
    public static IReadOnlyList<int>? Parse(string? text, SmsRuleKind kind)
    {
        var days = new List<int>();
        foreach (var part in (text ?? "").Split([',', '،', ';', '؛', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (FormChecks.WholeNumber(part, Min(kind), SmsRuleDates.MaxDays).Value is not { } day)
            {
                return null;
            }

            days.Add(day);
        }

        return days.Count > 0 ? days : null;
    }
}
