using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

public static class CustomFieldsText
{
    public static LocalText Nav { get; } = new("Custom fields", "الحقول الإضافية");

    public static LocalText TabMembers { get; } = new("Members", "المشتركون");

    public static LocalText TabStaff { get; } = new("Staff", "الموظفون");

    public static LocalText Add { get; } = new("Add field", "إضافة حقل");

    public static LocalText TitleMembers { get; } = new("Extra fields of members", "الحقول الإضافية للمشتركين");

    public static LocalText TitleStaff { get; } = new("Extra fields of staff", "الحقول الإضافية للموظفين");

    public static LocalText HelpMembers { get; } = new(
        "Shown in the member's details and edit form, here and at reception (also offline).",
        "تظهر في بيانات المشترك ونموذج تعديله، هنا وفي الاستقبال (حتى دون اتصال).");

    public static LocalText HelpStaff { get; } = new(
        "Shown in the staff member's details and in Staff > Edit.",
        "تظهر في بيانات الموظف وفي الموظفون > تعديل.");

    public static LocalText OptionalNote { get; } = new(
        "Every field is optional: nobody has to fill it in.", "كل حقل اختياري: لا يُلزم أحد بتعبئته.");

    public static LocalText KindText { get; } = new("Text", "نص");

    public static LocalText KindNumber { get; } = new("Number", "رقم");

    public static LocalText KindDate { get; } = new("Date", "تاريخ");

    public static LocalText KindChoice { get; } = new("Choice", "اختيار");

    public static LocalText KindLabel { get; } = new("Kind", "النوع");

    public static LocalText LabelEn { get; } = new("Label in English", "الاسم بالإنجليزية");

    public static LocalText LabelAr { get; } = new("Label in Arabic", "الاسم بالعربية");

    public static LocalText OptionsLabel { get; } = new("Choices, one per line", "الخيارات، كل خيار في سطر");

    public static LocalText OptionsHint { get; } = new(
        "English | Arabic, e.g. Morning | صباحي. One name alone is used for both.",
        "بالإنجليزية | بالعربية، مثل Morning | صباحي. الاسم الواحد يُستخدم للغتين.");

    public static LocalText OrderLabel { get; } = new("Order", "الترتيب");

    public static LocalText ActiveLabel { get; } = new("Shown (on)", "ظاهر (مفعّل)");

    public static LocalText NewTitle { get; } = new("New field", "حقل جديد");

    public static LocalText EditTitle { get; } = new("Edit field", "تعديل الحقل");

    public static LocalText OrderText { get; } = new("Order {0}", "الترتيب {0}");

    public static LocalText OptionsNeeded { get; } = new("Add at least one choice.", "أضف خيارًا واحدًا على الأقل.");

    public static LocalText Empty { get; } = new("No fields yet. Add the first one.", "لا توجد حقول بعد. أضف الأول.");

    public static LocalText Section { get; } = new("Extra fields", "حقول إضافية");

    public static LocalText NumberInvalid { get; } = new("Enter a number, e.g. 72.5.", "أدخل رقمًا، مثل 72.5.");

    public static LocalText DateInvalid { get; } = new("Pick a date.", "اختر تاريخًا.");

    public static LocalText ChoiceInvalid { get; } = new("Pick one of the choices.", "اختر أحد الخيارات.");

    public static LocalText TextTooLong { get; } = new("At most 500 characters.", "500 حرف على الأكثر.");
}

/// <summary>Admin > Custom fields (H2): the definitions of the members' and the staff's extra fields; add, edit, switch off / on.</summary>
public partial class CustomFieldsPage : PageView
{
    private CustomFieldEntity entity = CustomFieldEntity.Member;
    private IReadOnlyList<CustomFieldDto> fields = [];
    private bool updating;

    public CustomFieldsPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
    }

    private IReadOnlyList<CustomFieldDto> Shown => fields.Where(f => f.Entity == entity).OrderBy(f => f.SortOrder).ThenBy(f => f.Id).ToList();

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        fields = await Context.Api.GetCustomFieldsAsync(includeInactive: true, ct: cancellationToken).ConfigureAwait(true);
        Render();
    }

    public override void OnLanguageChanged() => Render();

    /// <summary>Smoke screenshots: the staff fields.</summary>
    internal void ShowStaffForSmoke() => SetEntity(CustomFieldEntity.Staff);

    /// <summary>Smoke screenshots: the edit form of the members' choice field (the blood type).</summary>
    internal void EditChoiceForSmoke()
    {
        SetEntity(CustomFieldEntity.Member);
        if (Shown.FirstOrDefault(f => f.Kind == CustomFieldKind.Choice) is { } field)
        {
            _ = EditAsync(field);
        }
    }

    private void SetEntity(CustomFieldEntity shown)
    {
        entity = shown;
        updating = true;
        MembersTab.IsChecked = shown == CustomFieldEntity.Member;
        StaffTab.IsChecked = shown == CustomFieldEntity.Staff;
        updating = false;
        Render();
    }

    private void Render()
    {
        var language = Context.Language;
        var shown = Shown;
        ListTitle.Text = (entity == CustomFieldEntity.Staff ? CustomFieldsText.TitleStaff : CustomFieldsText.TitleMembers).For(language);
        HelpText.Text = (entity == CustomFieldEntity.Staff ? CustomFieldsText.HelpStaff : CustomFieldsText.HelpMembers).For(language);
        CountText.Text = BidiText.FixNumbers(
            ListsText.CountText.Format(language, NumberText.Format(shown.Count(f => f.IsActive)), NumberText.Format(shown.Count(f => !f.IsActive))),
            language);
        ListPanel.Children.Clear();
        foreach (var field in shown)
        {
            ListPanel.Children.Add(Row(field, language));
        }

        EmptyText.Visibility = shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private Border Row(CustomFieldDto field, AppLanguage language)
    {
        var edit = new Button { Content = CommonText.Edit.For(language) };
        edit.SetResourceReference(StyleProperty, "Button.Ghost");
        edit.Click += async (_, _) => await RunAsync(() => EditAsync(field)).ConfigureAwait(true);
        var toggle = new Button { Content = (field.IsActive ? ExpensesText.Deactivate : ExpensesText.Activate).For(language), Margin = new Thickness(6, 0, 0, 0) };
        toggle.SetResourceReference(StyleProperty, "Button.Ghost");
        toggle.Click += async (_, _) => await RunAsync(() => SaveAsync(field, new SaveCustomFieldRequest(
            field.Entity, field.LabelEn, field.LabelAr, field.Kind, field.Options, field.SortOrder, !field.IsActive))).ConfigureAwait(true);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        buttons.Children.Add(edit);
        buttons.Children.Add(toggle);
        DockPanel.SetDock(buttons, Dock.Right);

        var name = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 4), TextWrapping = TextWrapping.Wrap, FontSize = 15 };
        name.SetResourceReference(StyleProperty, "Text.Strong");
        BidiText.SetText(name, CustomFieldLogic.Label(field, language));
        var title = new WrapPanel();
        title.Children.Add(name);
        title.Children.Add(new StatusPill
        {
            Text = CustomFieldLogic.KindName(field.Kind).For(language),
            Tone = PillTone.Info,
            Margin = new Thickness(0, 0, 6, 4),
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (!field.IsActive)
        {
            title.Children.Add(new StatusPill
            {
                Text = ListsText.Off.For(language),
                Tone = PillTone.Neutral,
                Margin = new Thickness(0, 0, 6, 4),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        var caption = new TextBlock { TextWrapping = TextWrapping.Wrap };
        caption.SetResourceReference(StyleProperty, "Text.Caption");
        BidiText.SetText(caption, CustomFieldLogic.InSentence(CustomFieldLogic.OtherLabel(field, language), language) + " · "
            + CustomFieldsText.OrderText.Format(language, field.SortOrder.ToString(CultureInfo.InvariantCulture)));
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(title);
        text.Children.Add(caption);
        if (field.Kind == CustomFieldKind.Choice)
        {
            var options = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
            options.SetResourceReference(StyleProperty, "Text.Caption");
            options.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextTertiary");
            BidiText.SetText(options, CustomFieldLogic.OptionsText(field, language));
            text.Children.Add(options);
        }

        var line = new DockPanel();
        line.Children.Add(buttons);
        line.Children.Add(text);
        var border = new Border { Child = line, Padding = new Thickness(14, 8, 8, 8), Margin = new Thickness(0, 0, 0, 8), Opacity = field.IsActive ? 1 : 0.8 };
        border.SetResourceReference(StyleProperty, "Card.Inset");
        return border;
    }

    /// <summary>Adds (<paramref name="field"/> null) or edits a field of the shown entity.</summary>
    private async Task EditAsync(CustomFieldDto? field)
    {
        var language = Context.Language;
        var shownEntity = field?.Entity ?? entity;
        var en = Forms.Text(CustomFieldsText.LabelEn, field?.LabelEn, leftToRight: true, maxLength: 64);
        var ar = Forms.Text(CustomFieldsText.LabelAr, field?.LabelAr, maxLength: 64);
        ar.Box.FlowDirection = FlowDirection.RightToLeft;
        var kind = Forms.Pick(
            CustomFieldsText.KindLabel,
            Enum.GetValues<CustomFieldKind>().Select(k => new Choice(k, CustomFieldLogic.KindName(k).For(language))),
            field?.Kind ?? CustomFieldKind.Text);
        var order = Forms.Text(
            CustomFieldsText.OrderLabel,
            (field?.SortOrder ?? CustomFieldLogic.NextSortOrder(fields, shownEntity)).ToString(CultureInfo.InvariantCulture),
            leftToRight: true,
            maxLength: 3);
        var options = Forms.MultiLine(CustomFieldsText.OptionsLabel, field is null ? null : CustomFieldLogic.OptionsEditText(field.Options), 3000);
        options.Field.Hint = CustomFieldsText.OptionsHint.For(language);
        var active = Forms.Check(CustomFieldsText.ActiveLabel, field?.IsActive ?? true);
        void ShowOptions() => options.Field.Visibility = Forms.Selected<CustomFieldKind>(kind.Box) == CustomFieldKind.Choice ? Visibility.Visible : Visibility.Collapsed;
        kind.Box.SelectionChanged += (_, _) => ShowOptions();
        ShowOptions();

        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = field is null ? CustomFieldsText.NewTitle : CustomFieldsText.EditTitle,
            Content = Forms.Stack(
                Forms.Columns(en.Field, ar.Field),
                Forms.Columns(kind.Field, order.Field),
                options.Field,
                active,
                Forms.Note(CustomFieldsText.OptionalNote.For(language))),
            PrimaryText = CommonText.Save,
            Width = 640,
            OnPrimary = async () =>
            {
                var result = CustomFieldLogic.Validate(
                    shownEntity, en.Box.Text, ar.Box.Text, Forms.Selected<CustomFieldKind>(kind.Box), options.Box.Text, order.Box.Text, active.IsChecked == true, field);
                en.Field.Error = result.EnError?.For(language);
                ar.Field.Error = result.ArError?.For(language);
                options.Field.Error = result.OptionsError?.For(language);
                order.Field.Error = result.OrderError?.For(language);
                return result.Request is { } request && await SaveAsync(field, request).ConfigureAwait(true);
            },
        }).ConfigureAwait(true);
    }

    /// <summary>Creates or updates a field and shows the list again. True when saved.</summary>
    private async Task<bool> SaveAsync(CustomFieldDto? field, SaveCustomFieldRequest request)
    {
        try
        {
            _ = field is null
                ? await Context.Api.CreateCustomFieldAsync(request).ConfigureAwait(true)
                : await Context.Api.UpdateCustomFieldAsync(field.Id, request).ConfigureAwait(true);
            fields = await Context.Api.GetCustomFieldsAsync(includeInactive: true).ConfigureAwait(true);
        }
        catch (GymApiException ex)
        {
            Context.Ui.Toast(H2Errors.Describe(ex, Context.Language), ToastKind.Error);
            return false;
        }

        Context.Ui.Toast(AdminText.Saved);
        Render();
        return true;
    }

    private async Task RunAsync(Func<Task> work)
    {
        try
        {
            await work().ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Any failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }
    }

    private void OnTabChecked(object sender, RoutedEventArgs e)
    {
        if (updating || !IsLoaded)
        {
            return;
        }

        entity = ReferenceEquals(sender, StaffTab) ? CustomFieldEntity.Staff : CustomFieldEntity.Member;
        Render();
    }

    private async void OnAddClick(object sender, RoutedEventArgs e) => await RunAsync(() => EditAsync(null)).ConfigureAwait(true);
}
