using System.Windows;
using System.Windows.Controls;
using Gym.UI;

namespace Gym.Admin.Controls;

/// <summary>Form pieces of the HR dialogs (H1) on top of <see cref="Forms"/>.</summary>
internal static class HrForms
{
    /// <summary>
    /// A choice of a few options as a segmented toggle (the EN / عربي look, themed in both themes), in a wrapping row.
    /// Returns the frame and the toggles in the given order.
    /// </summary>
    public static (Border Frame, IReadOnlyList<RadioButton> Options) Segmented(string group, params LocalText[] options)
    {
        var panel = new WrapPanel();
        var buttons = new List<RadioButton>();
        foreach (var option in options)
        {
            var button = new RadioButton { Content = option.Current, GroupName = group, MinWidth = 120, Margin = new Thickness(buttons.Count == 0 ? 0 : 4, 0, 0, 0) };
            button.SetResourceReference(FrameworkElement.StyleProperty, "Lang.Toggle");
            buttons.Add(button);
            panel.Children.Add(button);
        }

        var frame = new Border
        {
            Child = panel,
            Padding = new Thickness(4),
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        frame.SetResourceReference(Border.BackgroundProperty, "Brush.Panel2");
        frame.SetResourceReference(Border.BorderBrushProperty, "Brush.Line");
        return (frame, buttons);
    }
}
