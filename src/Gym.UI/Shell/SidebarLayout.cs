namespace Gym.UI.Shell;

/// <summary>What the sidebar shows for one page (see <see cref="SidebarLayout.Compute"/>).</summary>
/// <param name="Shown">The login may open the page (otherwise neither its item nor a group header above it shows).</param>
/// <param name="ShowsHeader">The page is the first one the login may open of its group: the group's header goes above it.</param>
/// <param name="GroupOpen">The page's group is the open one (the header's chevron points down).</param>
/// <param name="ShowsItem">The page's own item is listed: it has no group, or its group is open.</param>
public readonly record struct SidebarEntry(bool Shown, bool ShowsHeader, bool GroupOpen, bool ShowsItem);

/// <summary>
/// The sidebar's collapsible groups (v0.8, owner 2026-12-09; docs/PLAN.md "v0.8"): an accordion, only one group open at a
/// time; the group of the page on screen opens by itself; a click on a group header opens it (a click on the open one
/// closes it). Pages the login may not open stay hidden, and a group without a page the login may open has no header.
/// Pages without a group (the Reception and Cafeteria apps) are always listed. Pure logic, used by <see cref="AppShell"/>.
/// </summary>
public static class SidebarLayout
{
    /// <summary>
    /// The entry of each page, in sidebar order. <paramref name="groups"/> holds each page's group id (null: no group);
    /// the pages of a group follow each other. <paramref name="allowed"/>: whether the login may open each page.
    /// </summary>
    public static IReadOnlyList<SidebarEntry> Compute(IReadOnlyList<string?> groups, IReadOnlyList<bool> allowed, string? openGroup)
    {
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(allowed);
        if (groups.Count != allowed.Count)
        {
            throw new ArgumentException("One allowed flag per page.", nameof(allowed));
        }

        var entries = new SidebarEntry[groups.Count];
        string? previous = null;
        for (var i = 0; i < groups.Count; i++)
        {
            if (!allowed[i])
            {
                continue;
            }

            var group = groups[i];
            var open = group is not null && string.Equals(group, openGroup, StringComparison.Ordinal);
            entries[i] = new SidebarEntry(
                Shown: true,
                ShowsHeader: group is not null && !string.Equals(group, previous, StringComparison.Ordinal),
                GroupOpen: open,
                ShowsItem: group is null || open);
            previous = group;
        }

        return entries;
    }

    /// <summary>The group open after a click on <paramref name="clicked"/>'s header: it opens (the others close); a click on the open one closes it.</summary>
    public static string? Toggle(string? open, string clicked) =>
        string.Equals(open, clicked, StringComparison.Ordinal) ? null : clicked;

    /// <summary>The group open when <paramref name="pageGroup"/>'s page is shown: its own; a page without a group keeps the open one.</summary>
    public static string? OpenFor(string? open, string? pageGroup) => pageGroup ?? open;
}
