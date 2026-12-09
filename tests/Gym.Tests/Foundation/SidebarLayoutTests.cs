using Gym.UI.Shell;

namespace Gym.Tests.Foundation;

/// <summary>
/// v0.8 (owner, 2026-12-09): the sidebar's collapsible groups, an accordion. One group open at a time, the page's own
/// group opens by itself, a header click opens (or closes) a group, hidden pages and empty groups disappear, and pages
/// without a group (Reception, Cafeteria) stay a flat list.
/// </summary>
public sealed class SidebarLayoutTests
{
    private static readonly string?[] Groups = ["home", "members", "members", "staff", "staff", "staff", "settings"];

    private static bool[] All(int count) => Enumerable.Repeat(true, count).ToArray();

    [Fact]
    public void Only_the_open_group_lists_its_pages_and_every_group_has_one_header()
    {
        var entries = SidebarLayout.Compute(Groups, All(Groups.Length), "staff");

        Assert.Equal([true, true, false, true, false, false, true], entries.Select(e => e.ShowsHeader));
        Assert.Equal([false, false, false, true, true, true, false], entries.Select(e => e.ShowsItem));
        Assert.Equal([false, false, false, true, true, true, false], entries.Select(e => e.GroupOpen));
        Assert.All(entries, e => Assert.True(e.Shown));
    }

    [Fact]
    public void With_no_group_open_only_the_headers_show()
    {
        var entries = SidebarLayout.Compute(Groups, All(Groups.Length), null);

        Assert.Equal(4, entries.Count(e => e.ShowsHeader));
        Assert.DoesNotContain(entries, e => e.ShowsItem);
    }

    [Fact]
    public void A_header_click_opens_its_group_and_closes_the_other_a_click_on_the_open_one_closes_it()
    {
        Assert.Equal("staff", SidebarLayout.Toggle("members", "staff"));
        Assert.Equal("staff", SidebarLayout.Toggle(null, "staff"));
        Assert.Null(SidebarLayout.Toggle("staff", "staff"));
    }

    [Fact]
    public void Showing_a_page_opens_its_group_a_page_without_one_keeps_the_open_group()
    {
        Assert.Equal("settings", SidebarLayout.OpenFor("staff", "settings"));
        Assert.Equal("staff", SidebarLayout.OpenFor(null, "staff"));
        Assert.Equal("staff", SidebarLayout.OpenFor("staff", null));
    }

    [Fact]
    public void Pages_the_login_may_not_open_are_hidden_the_header_moves_to_the_first_allowed_page_and_an_empty_group_has_none()
    {
        // The first "members" page and every "staff" page are not allowed.
        bool[] allowed = [true, false, true, false, false, false, true];
        var entries = SidebarLayout.Compute(Groups, allowed, "members");

        Assert.Equal([true, false, true, false, false, false, true], entries.Select(e => e.Shown));
        Assert.True(entries[2].ShowsHeader); // the members group's header sits on its first allowed page
        Assert.True(entries[2].ShowsItem);
        Assert.DoesNotContain(entries.Skip(3).Take(3), e => e.ShowsHeader || e.ShowsItem); // no header for the empty staff group
        Assert.True(entries[6].ShowsHeader);
        Assert.False(entries[6].ShowsItem);
    }

    [Fact]
    public void Pages_without_a_group_stay_a_flat_list_as_in_the_station_apps()
    {
        string?[] flat = ["check-in", "new-member", "members", "private-trainers"];
        var entries = SidebarLayout.Compute(flat.Select(_ => (string?)null).ToList(), All(flat.Length), null);

        Assert.All(entries, e => Assert.True(e.Shown && e.ShowsItem && !e.ShowsHeader));

        // A station page hidden by a permission is simply left out.
        var some = SidebarLayout.Compute([null, null, null], [true, false, true], null);
        Assert.Equal([true, false, true], some.Select(e => e.ShowsItem));
    }

    [Fact]
    public void Ungrouped_pages_before_the_groups_keep_showing_while_a_group_is_open()
    {
        var entries = SidebarLayout.Compute([null, "management", "management"], [true, true, true], "management");

        Assert.Equal([false, true, false], entries.Select(e => e.ShowsHeader));
        Assert.All(entries, e => Assert.True(e.ShowsItem));
        Assert.Throws<ArgumentException>(() => SidebarLayout.Compute([null], [true, false], null));
    }
}
