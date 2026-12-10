using System.Windows;
using System.Windows.Controls;
using Gym.Admin.Logic;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;

namespace Gym.Admin.Controls;

/// <summary>
/// The inputs of the custom fields (H2) in an edit form (a member or a staff member): one labelled input per active field,
/// filled with the stored value (text and number boxes, a date picker, a drop-down of the choices), read back as the
/// canonical values (a blank one clears the value). Every field is optional.
/// </summary>
internal sealed class CustomFieldInputs
{
    private readonly List<Input> inputs = [];

    private CustomFieldInputs()
    {
    }

    /// <summary>True when there is no active field.</summary>
    public bool IsEmpty => inputs.Count == 0;

    /// <summary>The inputs of the active fields (of one entity), in their order.</summary>
    public static CustomFieldInputs Create(IReadOnlyList<CustomFieldDto> fields, IReadOnlyList<CustomFieldValueDto>? values, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var result = new CustomFieldInputs();
        foreach (var field in fields.Where(f => f.IsActive).OrderBy(f => f.SortOrder).ThenBy(f => f.Id))
        {
            var value = CustomFieldLogic.ValueOf(values, field.Id);
            FrameworkElement control;
            Func<string?> read;
            switch (field.Kind)
            {
                case CustomFieldKind.Date:
                {
                    var picker = new DatePicker { SelectedDate = CustomFieldLogic.ParseDay(value)?.ToDateTime(TimeOnly.MinValue) };
                    ThemeAssist.SetPlaceholder(picker, CommonText.PickDate.For(language));
                    control = picker;
                    read = () => picker.SelectedDate is { } date ? CustomFieldLogic.DayValue(DateOnly.FromDateTime(date)) : null;
                    break;
                }

                case CustomFieldKind.Choice:
                {
                    var choices = new List<Choice> { new(null, AdminText.Dash.For(language)) };
                    choices.AddRange(field.Options.Select(o => new Choice(o.Key, CustomFieldLogic.OptionLabel(o, language))));
                    var box = new ComboBox { ItemsSource = choices };
                    box.SelectedItem = choices.FirstOrDefault(c => Equals(c.Value, value)) ?? choices[0];
                    control = box;
                    read = () => box.SelectedItem is Choice { Value: string key } ? key : null;
                    break;
                }

                default:
                {
                    var box = new TextBox { Text = value ?? "", MaxLength = field.Kind == CustomFieldKind.Number ? 30 : MemberFieldValue.ValueMaxLength };
                    if (field.Kind == CustomFieldKind.Number)
                    {
                        box.FlowDirection = FlowDirection.LeftToRight;
                    }

                    control = box;
                    read = () => box.Text;
                    break;
                }
            }

            var form = new FormField { Label = CustomFieldLogic.Label(field, language), Content = control };
            result.inputs.Add(new Input(field, form, read));
        }

        return result;
    }

    /// <summary>The inputs two by two (like the other form rows).</summary>
    public IReadOnlyList<UIElement> Rows()
    {
        var rows = new List<UIElement>();
        for (var i = 0; i < inputs.Count; i += 2)
        {
            rows.Add(i + 1 < inputs.Count ? Forms.Columns(inputs[i].Form, inputs[i + 1].Form) : Forms.Columns(inputs[i].Form, new Border()));
        }

        return rows;
    }

    /// <summary>The values typed (canonical; null clears), or null after showing the errors under the inputs.</summary>
    public IReadOnlyList<CustomFieldValueDto>? Read(AppLanguage language)
    {
        var values = new List<CustomFieldValueDto>();
        var ok = true;
        foreach (var input in inputs)
        {
            var (value, error) = CustomFieldLogic.Normalize(input.Field, input.Read());
            input.Form.Error = error?.For(language);
            ok &= error is null;
            values.Add(new CustomFieldValueDto(input.Field.Id, value));
        }

        return ok ? values : null;
    }

    private sealed record Input(CustomFieldDto Field, FormField Form, Func<string?> Read);
}
