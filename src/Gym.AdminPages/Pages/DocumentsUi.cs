using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Gym.Contracts;
using Gym.UI;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

/// <summary>Line icons of the documents pages (24 x 24 grid, 1.8 stroke, like <see cref="UiIcons"/>).</summary>
public static class DocumentIcons
{
    /// <summary>Templates: a page with lines and a folded corner.</summary>
    public static Geometry Document { get; } = Make("M6,3 H14 L19,8 V20 A1,1 0 0 1 18,21 H6 A1,1 0 0 1 5,20 V4 A1,1 0 0 1 6,3 Z M14,3 V8 H19 M8.5,12.5 h7 M8.5,16 h7");

    /// <summary>Staff contracts: a page with a pen signing.</summary>
    public static Geometry Contract { get; } = Make("M14,21 H6 A1,1 0 0 1 5,20 V4 A1,1 0 0 1 6,3 H14 L18,7 V10 M8.5,9 h5 M8.5,12.5 h4 M13.5,20.5 l1,-3.5 l5.5,-5.5 l2.5,2.5 l-5.5,5.5 Z");

    /// <summary>Acceptances: a page with a check.</summary>
    public static Geometry Accepted { get; } = Make("M6,3 H14 L19,8 V20 A1,1 0 0 1 18,21 H6 A1,1 0 0 1 5,20 V4 A1,1 0 0 1 6,3 Z M8.5,14 l2.5,2.5 l4.5,-5");

    /// <summary>A signature: a pen line.</summary>
    public static Geometry Signature { get; } = Make("M3,18 c2.5,-6 4.5,-9 6,-9 c2,0 -1.5,8 1,8 c1.8,0 3,-4 4.5,-4 c1.2,0 1,3 2.5,3 h4 M3,21 h18");

    /// <summary>Insert a value: braces.</summary>
    public static Geometry Braces { get; } = Make("M9,4 c-2,0 -2.5,1 -2.5,3 v2.5 c0,1.5 -0.8,2.5 -2.5,2.5 c1.7,0 2.5,1 2.5,2.5 V17 c0,2 0.5,3 2.5,3 M15,4 c2,0 2.5,1 2.5,3 v2.5 c0,1.5 0.8,2.5 2.5,2.5 c-1.7,0 -2.5,1 -2.5,2.5 V17 c0,2 -0.5,3 -2.5,3");

    /// <summary>History of versions: a clock with a back arrow.</summary>
    public static Geometry History { get; } = Make("M4,12 a8,8 0 1 0 2.4,-5.7 M4,4 v4.5 h4.5 M12,8 v4.5 l3,2");

    /// <summary>A PDF file.</summary>
    public static Geometry Pdf { get; } = Make("M6,3 H14 L19,8 V20 A1,1 0 0 1 18,21 H6 A1,1 0 0 1 5,20 V4 A1,1 0 0 1 6,3 Z M14,3 V8 H19 M12,11 v6 M9.5,14.5 l2.5,2.5 l2.5,-2.5");

    private static Geometry Make(string pathData)
    {
        var geometry = Geometry.Parse(pathData);
        geometry.Freeze();
        return geometry;
    }
}

/// <summary>
/// Small pieces the documents pages share: a segmented toggle with any number of parts, the white paper frame, and the
/// hand-over between pages (the dashboard card or the Staff page opens the contracts of one person).
/// </summary>
internal static class DocumentsUi
{
    /// <summary>
    /// Set before showing the contracts page: the staff member to filter on or the contract to select (the dashboard's
    /// reminder, the Staff page's "Contracts" button). The page takes it the next time it is shown.
    /// </summary>
    public static (int? StaffId, int? ContractId)? PendingContracts { get; set; }

    /// <summary>A segmented toggle like EN / عربي with one radio button per text; the first one checked.</summary>
    public static (Border Segment, IReadOnlyList<RadioButton> Buttons) Segment(string group, int selected, params LocalText[] texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        var buttons = new List<RadioButton>();
        for (var i = 0; i < texts.Length; i++)
        {
            var button = new RadioButton { GroupName = group, Content = texts[i].Current, IsChecked = i == selected, MinWidth = 90 };
            button.SetResourceReference(FrameworkElement.StyleProperty, "Lang.Toggle");
            if (i > 0)
            {
                button.Margin = new Thickness(4, 0, 0, 0);
            }

            panel.Children.Add(button);
            buttons.Add(button);
        }

        var border = new Border
        {
            Child = panel,
            Padding = new Thickness(4),
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        border.SetResourceReference(Border.BackgroundProperty, "Brush.Panel");
        border.SetResourceReference(Border.BorderBrushProperty, "Brush.Line");
        return (border, buttons);
    }

    /// <summary>The white paper on screen with a thin border (both themes).</summary>
    public static Border PaperFrame(UIElement? paper)
    {
        var frame = new Border { Child = paper, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8) };
        frame.SetResourceReference(Border.BorderBrushProperty, "Brush.Border");
        frame.SetResourceReference(Border.BackgroundProperty, "Brush.Paper");
        return frame;
    }

    /// <summary>A caption text block (wrapping), optionally in a theme colour.</summary>
    public static TextBlock Caption(string text, string? brushKey = null) => FinanceUi.Caption(text, brushKey);

    /// <summary>A heading text block (strong).</summary>
    public static TextBlock Strong(string text, double size = 15)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = size };
        block.SetResourceReference(FrameworkElement.StyleProperty, "Text.Strong");
        return block;
    }

    /// <summary>Opens the contracts page for a staff member or on a contract (from the dashboard or the Staff page).</summary>
    public static bool OpenContracts(FrameworkElement from, PageContext context, int? staffId, int? contractId)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (ShellNavigation.Find(context, [AdminDocuments.ContractsId]) is not { } page)
        {
            return false;
        }

        PendingContracts = (staffId, contractId);
        return ShellNavigation.Go(from, context, page);
    }

    /// <summary>True when the login may edit the templates and record acknowledgements (<c>documents</c>).</summary>
    public static bool CanEditDocuments(PageContext context) => context.Session.Access.Allows(PermissionNames.Documents);

    /// <summary>True when the login may manage staff contracts (<c>documents.contracts</c>).</summary>
    public static bool CanManageContracts(PageContext context) => context.Session.Access.Allows(PermissionNames.DocumentsContracts);
}
