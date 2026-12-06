using Gym.Contracts;

namespace Gym.Cafeteria;

/// <summary>
/// What the manager allows a login in the Cafeteria app (H2: his position's permissions ± his overrides): the sidebar hides
/// the pages without their permission (<see cref="Gym.UI.Shell.AppDefinition.CanOpenPage"/>); the pages turn off the
/// actions (items, stock, shift close, everyone's shifts). The server checks the same names.
/// </summary>
public static class CafeteriaPermissions
{
    /// <summary>The permission a sidebar page needs, or null.</summary>
    public static string? ForPage(string pageId) => pageId switch
    {
        "cashier" or "shift-close" or "receipts" => PermissionNames.CafeteriaSell,
        "stock" => PermissionNames.CafeteriaStock,
        "stock-count" => PermissionNames.CafeteriaStockCount,
        _ => null,
    };

    /// <summary>Whether the login may open the page (every page without a permission).</summary>
    public static bool CanOpen(string pageId, AccessDto access)
    {
        ArgumentNullException.ThrowIfNull(access);
        return ForPage(pageId) is not { } name || access.Allows(name);
    }
}
