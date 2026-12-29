using Gym.Admin.Pages;
using Gym.Contracts;
using Gym.UI;

namespace Gym.Admin.Logic;

/// <summary>A staff member's own choice for one permission: follow his position, give it to him, or take it from him.</summary>
public enum OverrideChoice
{
    Inherit,
    Grant,
    Deny,
}

/// <summary>A group of the permission catalog as the Permissions page lists it.</summary>
public sealed record PermissionGroup(string Key, LocalText Title, IReadOnlyList<PermissionInfo> Items);

/// <summary>
/// The Permissions page (H2, docs/PLAN.md "Dynamic staff, lists and network (H2)"): the catalog in its groups with a
/// one-line explanation per permission, a position's set (ticked or not), a staff member's overrides (inherit / grant /
/// deny) and the effective result (<see cref="PermissionRules.Effective"/>, the same rule as the server), and the requests.
/// </summary>
public static class PermissionMatrix
{
    /// <summary>The catalog's groups in catalog order, each with its permissions in catalog order.</summary>
    public static IReadOnlyList<PermissionGroup> Groups(IReadOnlyList<PermissionInfo> catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog
            .GroupBy(p => p.Group, StringComparer.Ordinal)
            .Select(g => new PermissionGroup(g.Key, GroupTitle(g.Key), g.ToList()))
            .ToList();
    }

    public static LocalText GroupTitle(string group) => group switch
    {
        PermissionCatalog.GroupApps => PermissionsText.GroupApps,
        PermissionCatalog.GroupReception => PermissionsText.GroupReception,
        PermissionCatalog.GroupCafeteria => PermissionsText.GroupCafeteria,
        PermissionCatalog.GroupAdmin => PermissionsText.GroupAdmin,
        PermissionCatalog.GroupHr => PermissionsText.GroupHr,
        PermissionCatalog.GroupFinance => PermissionsText.GroupFinance,
        PermissionCatalog.GroupAccounting => PermissionsText.GroupAccounting,
        PermissionCatalog.GroupDocuments => PermissionsText.GroupDocuments,
        PermissionCatalog.GroupMessages => PermissionsText.GroupMessages,
        _ => new LocalText(group, group),
    };

    /// <summary>The permission's title in the language (the catalog's label).</summary>
    public static string Title(PermissionInfo info, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(info);
        return language == AppLanguage.Arabic ? info.LabelAr : info.LabelEn;
    }

    /// <summary>The one-line explanation under the title (what the permission lets the person do).</summary>
    public static LocalText Explanation(string name) => PermissionHelp.ByName.TryGetValue(name, out var text) ? text : PermissionsText.NoExplanation;

    /// <summary>The position's set as a set of names (the Administrator: every name).</summary>
    public static HashSet<string> SetOf(PositionPermissionsDto position)
    {
        ArgumentNullException.ThrowIfNull(position);
        return new HashSet<string>(position.IsAdministrator ? PermissionCatalog.Names : position.Permissions, StringComparer.Ordinal);
    }

    /// <summary>True when the ticks differ from the saved set.</summary>
    public static bool HasChanges(IReadOnlySet<string> saved, IReadOnlySet<string> shown)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(shown);
        return !saved.SetEquals(shown);
    }

    /// <summary>The ticks as the request (known names only, in catalog order).</summary>
    public static SetPositionPermissionsRequest PositionRequest(IReadOnlySet<string> shown)
    {
        ArgumentNullException.ThrowIfNull(shown);
        return new SetPositionPermissionsRequest(PermissionCatalog.Names.Where(shown.Contains).ToList());
    }

    /// <summary>A staff member's choice per permission (every catalog name; inherit when he has no override).</summary>
    public static Dictionary<string, OverrideChoice> Choices(IReadOnlyList<PermissionOverrideDto> overrides)
    {
        ArgumentNullException.ThrowIfNull(overrides);
        var choices = PermissionCatalog.Names.ToDictionary(n => n, _ => OverrideChoice.Inherit, StringComparer.Ordinal);
        foreach (var o in overrides.Where(o => choices.ContainsKey(o.Name)))
        {
            choices[o.Name] = o.Granted ? OverrideChoice.Grant : OverrideChoice.Deny;
        }

        return choices;
    }

    /// <summary>The overrides of the choices (grants and denies only, in catalog order).</summary>
    public static IReadOnlyList<PermissionOverrideDto> Overrides(IReadOnlyDictionary<string, OverrideChoice> choices)
    {
        ArgumentNullException.ThrowIfNull(choices);
        return PermissionCatalog.Names
            .Where(n => choices.TryGetValue(n, out var c) && c != OverrideChoice.Inherit)
            .Select(n => new PermissionOverrideDto(n, choices[n] == OverrideChoice.Grant))
            .ToList();
    }

    /// <summary>The effective permissions with these choices (the server's rule: role Admin has everything).</summary>
    public static AccessDto Effective(StaffPermissionsDto staff, IReadOnlyDictionary<string, OverrideChoice> choices)
    {
        ArgumentNullException.ThrowIfNull(staff);
        return PermissionRules.Effective(staff.Role, staff.PositionPermissions, Overrides(choices));
    }

    /// <summary>True when the choices differ from the saved overrides.</summary>
    public static bool HasChanges(IReadOnlyList<PermissionOverrideDto> saved, IReadOnlyDictionary<string, OverrideChoice> shown)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(shown);
        var before = Choices(saved);
        return PermissionCatalog.Names.Any(n => before[n] != (shown.TryGetValue(n, out var c) ? c : OverrideChoice.Inherit));
    }

    /// <summary>"12 of 41 allowed".</summary>
    public static string CountText(int allowed, AppLanguage language) =>
        PermissionsText.AllowedCount.Format(language, NumberText.Format(allowed), NumberText.Format(PermissionCatalog.Names.Count));

    /// <summary>"Last change: Khaled, 5 Dec 2026 10:00." or "No change yet." for a position's set.</summary>
    public static string LastChange(string? by, DateTime? at, AppLanguage language) => at is { } changed
        ? PermissionsText.LastChange.Format(language, by ?? "", DateText.DateAndTime(changed, language))
        : PermissionsText.NeverChanged.For(language);
}
