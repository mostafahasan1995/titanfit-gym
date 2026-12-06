using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Gym.Contracts;
using Gym.Domain;
using Gym.Reception.Logic;
using Gym.UI;
using Gym.UI.Controls;

namespace Gym.Reception.Views;

/// <summary>
/// The manager's own member fields (H2 custom fields: text, number, day, choice; always optional) as a small form, in the
/// new member page and the "Edit details" dialog. Saved with the member through the outbox, so it works offline.
/// </summary>
public sealed class MemberFieldsForm : UserControl
{
    private readonly ResponsiveColumns grid = new() { Columns = 2, MinColumnWidth = 210, Gap = 12, RowGap = 12 };
    private readonly List<(CustomFieldDto Field, FormField Box, Control Input)> inputs = [];

    public MemberFieldsForm()
    {
        Focusable = false;
        Content = grid;
    }

    /// <summary>True when the manager defined active member fields.</summary>
    public bool HasFields => inputs.Count > 0;

    /// <summary>Builds the inputs for the active member fields with the member's values (none for a new member).</summary>
    public void Load(IEnumerable<CustomFieldDto> fields, IReadOnlyList<CustomFieldValueDto>? values)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var language = UiLanguage.Current;
        grid.Children.Clear();
        inputs.Clear();
        foreach (var field in MemberFields.Active(fields))
        {
            var value = MemberFields.ValueOf(values, field.Id);
            Control input;
            if (field.Kind == CustomFieldKind.Choice)
            {
                var combo = new ComboBox();
                combo.Items.Add(new ComboBoxItem { Content = "—", Tag = null });
                foreach (var option in field.Options)
                {
                    // "O+" stays "O+" in the Arabic layout.
                    var text = MemberFields.OptionLabel(option, language);
                    combo.Items.Add(new ComboBoxItem { Content = BidiText.HasRtl(text) ? text : BidiText.Ltr(text), Tag = option.Key });
                }

                combo.SelectedItem = combo.Items.OfType<ComboBoxItem>().FirstOrDefault(i => i.Tag is string key && key == value) ?? combo.Items[0];
                input = combo;
            }
            else
            {
                var box = new TextBox { Text = MemberFields.ForInput(field, value) };
                if (field.Kind is CustomFieldKind.Number or CustomFieldKind.Date)
                {
                    box.FlowDirection = FlowDirection.LeftToRight;
                }

                if (field.Kind == CustomFieldKind.Date)
                {
                    ThemeAssist.SetPlaceholder(box, ReceptionText.DatePlaceholder.For(language));
                }
                else if (field.Kind == CustomFieldKind.Text)
                {
                    // A phone number or a Latin text stays left to right; Arabic text right to left.
                    box.MaxLength = MemberFields.TextMaxLength;
                    box.TextChanged += (_, _) => FollowTextDirection(box);
                    FollowTextDirection(box);
                }

                input = box;
            }

            var label = MemberFields.Label(field, language);
            AutomationProperties.SetName(input, label);
            var formField = new FormField { Label = label, Content = input };
            grid.Children.Add(formField);
            inputs.Add((field, formField, input));
        }
    }

    /// <summary>The values typed (every field; a blank one clears it), or null with the problems shown under the fields.</summary>
    public IReadOnlyList<CustomFieldValueDto>? Read()
    {
        var language = UiLanguage.Current;
        var values = new List<CustomFieldValueDto>();
        var ok = true;
        foreach (var (field, box, input) in inputs)
        {
            var text = input switch
            {
                ComboBox combo => (combo.SelectedItem as ComboBoxItem)?.Tag as string,
                TextBox textBox => textBox.Text,
                _ => null,
            };
            var (value, error) = MemberFields.Read(field, text, language);
            box.Error = error;
            if (error is not null)
            {
                ok = false;
                continue;
            }

            values.Add(new CustomFieldValueDto(field.Id, value));
        }

        return ok ? values : null;
    }

    /// <summary>Empties every field (Register another).</summary>
    public void Clear()
    {
        foreach (var (_, box, input) in inputs)
        {
            box.Error = null;
            if (input is TextBox textBox)
            {
                textBox.Clear();
            }
            else if (input is ComboBox combo)
            {
                combo.SelectedIndex = 0;
            }
        }
    }

    private static void FollowTextDirection(TextBox box)
    {
        if (box.Text.Length == 0 || BidiText.HasRtl(box.Text))
        {
            box.ClearValue(FlowDirectionProperty);
        }
        else
        {
            box.FlowDirection = FlowDirection.LeftToRight;
        }
    }

    /// <summary>Smoke screenshots: a value in every field (a choice, a phone, a weight, a day).</summary>
    public void FillSample()
    {
        foreach (var (field, _, input) in inputs)
        {
            switch (input)
            {
                case ComboBox combo:
                    combo.SelectedIndex = Math.Min(5, combo.Items.Count - 1);
                    break;
                case TextBox box when field.Kind == CustomFieldKind.Number:
                    box.Text = "78.5";
                    break;
                case TextBox box when field.Kind == CustomFieldKind.Date:
                    box.Text = DateTime.Today.AddDays(-20).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
                    break;
                case TextBox box:
                    box.Text = "0944 555 019";
                    break;
            }
        }
    }
}
