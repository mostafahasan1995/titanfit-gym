using Gym.Admin.Pages;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;

namespace Gym.Admin.Logic;

/// <summary>What the manager can do with a contract in its state (the buttons of the contracts page).</summary>
public readonly record struct ContractActions(bool Edit, bool Sign, bool Delete, bool Renew, bool OpenRenewal, bool Terminate);

/// <summary>One placeholder value of a draft: its plain name, the value now, and the manager's own value (if any).</summary>
public sealed record ContractValueRow(string Key, string Label, string Now, string? Own);

/// <summary>
/// The staff contracts on screen (H3): the state's colour, name and the days, the period, what can be done, the counts
/// of the filter, the new contract's defaults, the form checks and the manager's own values. The state itself comes
/// from the server (<see cref="ContractRules.StatusOf"/>); nothing here blocks: an expiring contract is a notice.
/// </summary>
public static class ContractView
{
    /// <summary>The states of the filter, in the order of a contract's life.</summary>
    public static IReadOnlyList<ContractStatus> States { get; } =
    [
        ContractStatus.Draft, ContractStatus.Signed, ContractStatus.Active, ContractStatus.Expiring,
        ContractStatus.Expired, ContractStatus.Renewed, ContractStatus.Terminated,
    ];

    /// <summary>
    /// The contract number inside a sentence: in Arabic one left-to-right value (<see cref="BidiText.Ltr"/>), so
    /// "C-12475" does not come out as "12475-C".
    /// </summary>
    public static string NumberText(string number, AppLanguage language) => language == AppLanguage.Arabic ? BidiText.Ltr(number) : number;

    public static PillTone Tone(ContractStatus status) => status switch
    {
        ContractStatus.Signed => PillTone.Info,
        ContractStatus.Active => PillTone.Good,
        ContractStatus.Expiring => PillTone.Warning,
        ContractStatus.Expired => PillTone.Bad,
        ContractStatus.Renewed => PillTone.Info,
        _ => PillTone.Neutral,
    };

    public static LocalText Name(ContractStatus status) => status switch
    {
        ContractStatus.Draft => ContractsText.StatusDraft,
        ContractStatus.Signed => ContractsText.StatusSigned,
        ContractStatus.Active => ContractsText.StatusActive,
        ContractStatus.Expiring => ContractsText.StatusExpiring,
        ContractStatus.Expired => ContractsText.StatusExpired,
        ContractStatus.Renewed => ContractsText.StatusRenewed,
        _ => ContractsText.StatusTerminated,
    };

    /// <summary>The time line of a contract in words: starts in, days left, ends in, ended … ago, ended early.</summary>
    public static string Days(StaffContractDto contract, DateOnly today, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(contract);
        switch (contract.Status)
        {
            case ContractStatus.Draft:
            case ContractStatus.Signed:
                var until = contract.StartDate.DayNumber - today.DayNumber;
                return until > 0
                    ? ContractsText.StartsIn.Format(language, AdminText.Days(until, language))
                    : ContractsText.StartsOn.Format(language, DateText.ShortDate(contract.StartDate, language));
            case ContractStatus.Active:
                return ContractsText.DaysLeft.Format(language, AdminText.Days(contract.DaysLeft ?? 0, language));
            case ContractStatus.Expiring:
                return contract.DaysLeft is { } left && left > 0
                    ? ContractsText.EndsIn.Format(language, AdminText.Days(left, language))
                    : ContractsText.EndsToday.For(language);
            case ContractStatus.Expired:
                return ContractsText.EndedAgo.Format(language, AdminText.Days(Math.Max(1, -(contract.DaysLeft ?? -1)), language));
            case ContractStatus.Renewed:
                return ContractsText.RenewedOn.Format(language, DateText.ShortDate(contract.EndDate, language));
            default:
                return ContractsText.EndedEarly.Format(language, DateText.ShortDate(contract.TerminatedOn ?? contract.EndDate, language));
        }
    }

    /// <summary>"1 Jan 2026 → 31 Dec 2026".</summary>
    public static string Period(StaffContractDto contract, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(contract);
        return BidiText.FixNumbers($"{DateText.ShortDate(contract.StartDate, language)} → {DateText.ShortDate(contract.EndDate, language)}", language);
    }

    /// <summary>The position on a contract (frozen at signing) in the UI language.</summary>
    public static string Position(StaffContractDto contract, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(contract);
        var name = language == AppLanguage.Arabic ? contract.PositionNameAr ?? contract.PositionNameEn : contract.PositionNameEn ?? contract.PositionNameAr;
        return string.IsNullOrWhiteSpace(name) ? ContractsText.NoPosition.For(language) : name;
    }

    /// <summary>How it was signed: "Signed on the screen on 3 Dec 2026" / "Signed on paper on …"; null for a draft.</summary>
    public static string? Signed(StaffContractDto contract, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(contract);
        if (contract.SignedOn is not { } on)
        {
            return null;
        }

        var text = contract.SignMethod == ContractSignMethod.Paper ? ContractsText.SignedOnPaper : ContractsText.SignedOnScreen;
        return text.Format(language, DateText.ShortDate(on, language));
    }

    /// <summary>What the manager can do: a draft is edited, signed or deleted; a signed one renewed or ended early.</summary>
    public static ContractActions Actions(StaffContractDto contract)
    {
        ArgumentNullException.ThrowIfNull(contract);
        if (!contract.IsSigned)
        {
            return new ContractActions(Edit: true, Sign: true, Delete: true, Renew: false, OpenRenewal: false, Terminate: false);
        }

        var running = contract.Status is ContractStatus.Signed or ContractStatus.Active or ContractStatus.Expiring;
        var open = contract.Status is not (ContractStatus.Renewed or ContractStatus.Terminated);
        return new ContractActions(
            Edit: false,
            Sign: false,
            Delete: false,
            Renew: open && contract.RenewalId is null,
            OpenRenewal: contract.RenewalId is not null,
            Terminate: running);
    }

    /// <summary>The number of contracts in each state (the filter chips).</summary>
    public static IReadOnlyDictionary<ContractStatus, int> Counts(IEnumerable<StaffContractDto> contracts)
    {
        ArgumentNullException.ThrowIfNull(contracts);
        var counts = States.ToDictionary(s => s, _ => 0);
        foreach (var contract in contracts)
        {
            counts[contract.Status] = counts.GetValueOrDefault(contract.Status) + 1;
        }

        return counts;
    }

    /// <summary>The list after the filters: a state (null: all) and a staff member (null: everyone), newest start first.</summary>
    public static IReadOnlyList<StaffContractDto> Filter(IEnumerable<StaffContractDto> contracts, ContractStatus? status, int? staffId)
    {
        ArgumentNullException.ThrowIfNull(contracts);
        return contracts
            .Where(c => (status is null || c.Status == status) && (staffId is null || c.StaffId == staffId))
            .OrderByDescending(c => c.StartDate)
            .ThenByDescending(c => c.Id)
            .ToList();
    }

    /// <summary>
    /// A new contract's start, length and probation: after the staff member's latest signed contract (the day after its
    /// end, as long as it was, no probation), else today, 12 months and 3 months of probation.
    /// </summary>
    public static (DateOnly Start, int Months, int Probation) NewDefaults(IEnumerable<StaffContractDto> his, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(his);
        var last = his.Where(c => c.IsSigned && c.TerminatedOn is null).OrderByDescending(c => c.EndDate).FirstOrDefault();
        if (last is not null && last.EndDate >= today)
        {
            return (ContractRules.RenewalStart(last.EndDate), last.Months, 0);
        }

        return (today, 12, last is null ? 3 : 0);
    }

    /// <summary>The months of a contract typed in a form: 1 to 120.</summary>
    public static (int? Value, LocalText? Error) Months(string? text) => Whole(text, 1, ContractRules.MaxMonths, ContractsText.MonthsRange);

    /// <summary>The probation typed in a form: 0 to 12 months (empty = none).</summary>
    public static (int? Value, LocalText? Error) Probation(string? text) =>
        string.IsNullOrWhiteSpace(text) ? (0, null) : Whole(text, 0, ContractRules.MaxProbationMonths, ContractsText.ProbationRange);

    /// <summary>"Ends on 31 Dec 2026 · probation until 31 Mar 2026" while the form is typed.</summary>
    public static string EndsLine(DateOnly start, int? months, int? probation, AppLanguage language)
    {
        if (months is not { } m || m < 1 || m > ContractRules.MaxMonths)
        {
            return ContractsText.EndsUnknown.For(language);
        }

        var end = ContractsText.EndsOn.Format(language, DateText.ShortDate(ContractRules.EndDate(start, m), language), AdminText.Months(m, language));
        var trial = probation is { } p && p > 0 && p <= ContractRules.MaxProbationMonths && ContractRules.ProbationEnd(start, p) is { } probationEnd
            ? ContractsText.ProbationUntil.Format(language, DateText.ShortDate(probationEnd, language))
            : ContractsText.NoProbation.For(language);
        return BidiText.FixNumbers(end + " · " + trial, language);
    }

    /// <summary>Signing on the screen needs at least one signature drawn (the server says the same, <c>signature_required</c>).</summary>
    public static LocalText? SignProblem(ContractSignMethod method, bool employee, bool manager) =>
        method == ContractSignMethod.OnScreen && !employee && !manager ? DocumentErrors.SignatureRequired : null;

    /// <summary>
    /// The values the manager may set by hand on a draft: the placeholders used in its text and extra clauses (both
    /// languages) that are not dates of the contract, in the editor's order, with the value now and his own value.
    /// </summary>
    public static IReadOnlyList<ContractValueRow> ValueRows(StaffContractDetailDto detail, IEnumerable<PlaceholderInfo> placeholders, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(detail);
        ArgumentNullException.ThrowIfNull(placeholders);
        var used = DocumentText.KeysIn(detail.SectionsAr.Concat(detail.SectionsEn).Concat(detail.ExtraClausesAr).Concat(detail.ExtraClausesEn))
            .Concat(detail.Overrides.Keys)
            .ToHashSet(StringComparer.Ordinal);
        return placeholders
            .Where(p => used.Contains(p.Key) && DocumentPlaceholders.IsOverridable(p.Key))
            .Select(p => new ContractValueRow(
                p.Key,
                DocumentPreview.Label(p, language),
                detail.Values.GetValueOrDefault(p.Key) is { Length: > 0 } now ? now : DocumentText.Blank,
                detail.Overrides.GetValueOrDefault(p.Key)))
            .ToList();
    }

    /// <summary>The manager's own values to send: the non-empty ones, trimmed.</summary>
    public static IReadOnlyDictionary<string, string> Overrides(IEnumerable<(string Key, string? Own)> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, own) in values)
        {
            if (!string.IsNullOrWhiteSpace(own))
            {
                result[key] = own.Trim();
            }
        }

        return result;
    }

    private static (int? Value, LocalText? Error) Whole(string? text, int min, int max, LocalText error)
    {
        var trimmed = (text ?? "").Trim();
        return int.TryParse(trimmed, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var value) && value >= min && value <= max
            ? (value, null)
            : (null, error);
    }
}
