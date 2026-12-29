using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Gym.Admin.Controls;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;

namespace Gym.Admin.Pages;

/// <summary>The icons of the Messages pages.</summary>
public static class MessageIcons
{
    /// <summary>A speech bubble (the group and the templates).</summary>
    public static Geometry Bubble { get; } = Make("M4.5,4.5 H19.5 A1.5,1.5 0 0 1 21,6 V15.5 A1.5,1.5 0 0 1 19.5,17 H11.5 L7,20.5 V17 H4.5 A1.5,1.5 0 0 1 3,15.5 V6 A1.5,1.5 0 0 1 4.5,4.5 Z M7.5,9 h9 M7.5,12.5 h5.5");

    /// <summary>A paper plane.</summary>
    public static Geometry Plane { get; } = Make("M21,3 L10.5,13.5 M21,3 L14.5,21 L10.5,13.5 L3,9.5 Z");

    /// <summary>A bell.</summary>
    public static Geometry Bell { get; } = Make("M6,16.5 V11 a6,6 0 0 1 12,0 V16.5 L19.5,18.5 H4.5 Z M10,21 h4");

    /// <summary>Lines of a list.</summary>
    public static Geometry Lines { get; } = Make("M8.5,6 h12 M8.5,12 h12 M8.5,18 h12 M3.8,6 h0.8 M3.8,12 h0.8 M3.8,18 h0.8");

    private static Geometry Make(string data)
    {
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        return geometry;
    }
}

/// <summary>Small pieces the Messages pages share: the names of states and kinds, the message bubble, counted messages.</summary>
internal static class MessagesUi
{
    public static LocalText Name(SmsState state) => state switch
    {
        SmsState.Waiting => MessagesText.StateWaiting,
        SmsState.Sending => MessagesText.StateSending,
        SmsState.Sent => MessagesText.StateSent,
        SmsState.Delivered => MessagesText.StateDelivered,
        SmsState.NotDelivered => MessagesText.StateNotDelivered,
        SmsState.Failed => MessagesText.StateFailed,
        SmsState.Unknown => MessagesText.StateUnknown,
        SmsState.Cancelled => MessagesText.StateCancelled,
        _ => MessagesText.StateTest,
    };

    public static PillTone Tone(SmsState state) => state switch
    {
        SmsState.Delivered => PillTone.Good,
        SmsState.Sent or SmsState.Sending => PillTone.Info,
        SmsState.NotDelivered or SmsState.Failed => PillTone.Bad,
        SmsState.Unknown => PillTone.Warning,
        SmsState.Test => PillTone.Gold,
        _ => PillTone.Neutral,
    };

    public static LocalText Name(SmsKind kind) => kind switch
    {
        SmsKind.Manual => MessagesText.KindManual,
        SmsKind.EndingSoon => MessagesText.RuleEndingSoon,
        SmsKind.StillAttending => MessagesText.RuleStillAttending,
        SmsKind.Welcome => MessagesText.RuleWelcome,
        _ => MessagesText.KindTrial,
    };

    public static LocalText Name(SmsAudience audience) => audience switch
    {
        SmsAudience.Active => MessagesText.AudienceActive,
        SmsAudience.EndingSoon => MessagesText.AudienceEndingSoon,
        SmsAudience.Ended => MessagesText.AudienceEnded,
        SmsAudience.StillAttending => MessagesText.AudienceStillAttending,
        SmsAudience.Plan => MessagesText.AudiencePlan,
        SmsAudience.Picked => MessagesText.AudiencePicked,
        _ => MessagesText.AudienceAll,
    };

    public static LocalText Name(SmsTemplateState state) => state switch
    {
        SmsTemplateState.Sent => MessagesText.TemplateSent,
        SmsTemplateState.Approved => MessagesText.TemplateApproved,
        SmsTemplateState.Stopped => MessagesText.TemplateStopped,
        _ => MessagesText.TemplateDraft,
    };

    public static PillTone Tone(SmsTemplateState state) => state switch
    {
        SmsTemplateState.Approved => PillTone.Good,
        SmsTemplateState.Sent => PillTone.Info,
        SmsTemplateState.Stopped => PillTone.Bad,
        _ => PillTone.Neutral,
    };

    public static LocalText Name(SmsBlank blank) => blank switch
    {
        SmsBlank.FirstName => MessagesText.BlankFirstName,
        SmsBlank.FullName => MessagesText.BlankFullName,
        SmsBlank.Plan => MessagesText.BlankPlan,
        SmsBlank.StartDate => MessagesText.BlankStartDate,
        SmsBlank.EndDate => MessagesText.BlankEndDate,
        SmsBlank.DaysLeft => MessagesText.BlankDaysLeft,
        SmsBlank.GymName => MessagesText.BlankGymName,
        _ => MessagesText.BlankTyped,
    };

    /// <summary>"رسالة واحدة", "رسالتان", "5 رسائل", "34 رسالة".</summary>
    public static string Count(int messages, AppLanguage language) =>
        AdminText.Counted(messages, MessagesText.OnePart, MessagesText.TwoParts, MessagesText.FewParts, MessagesText.ManyParts, language);

    /// <summary>"82 حرف · رسالتان".</summary>
    public static string Length(string text, AppLanguage language)
    {
        var length = SmsText.Measure(text);
        return MessagesText.Length.Format(language, NumberText.Format(length.Characters), Count(length.Parts, language));
    }

    public static string BlankName(SmsBlankDef? blank, int number, AppLanguage language) =>
        blank is { Source: SmsBlank.Typed, Label: { Length: > 0 } label } ? label
        : blank is null ? MessagesText.BlankNumber.Format(language, number)
        : Name(blank.Source).For(language);

    /// <summary>The template with the data of an invented member (the typed blanks show what is to be typed).</summary>
    public static string Example(string text, IReadOnlyList<SmsBlankDef> blanks, AppLanguage language)
    {
        var today = FinanceUi.Today;
        var values = SmsText.Blanks(text).ToDictionary(n => n, n =>
        {
            var blank = blanks.FirstOrDefault(b => b.Number == n);
            return blank?.Source switch
            {
                SmsBlank.FirstName => "سامر",
                SmsBlank.FullName => "سامر الأحمد",
                SmsBlank.Plan => SmsText.ArabicDays(30),
                SmsBlank.StartDate => SmsText.Date(today.AddDays(-26)),
                SmsBlank.EndDate => SmsText.Date(today.AddDays(3)),
                SmsBlank.DaysLeft => "3",
                SmsBlank.GymName => GymSettings.DefaultGymName,
                _ => "«" + BlankName(blank, n, language) + "»",
            };
        });
        return SmsText.Fill(text, values);
    }

    /// <summary>A phone number shown left to right in any sentence.</summary>
    public static string Phone(string number) => BidiText.Ltr(Logic.PhoneText.Format(number));

    /// <summary>A message as it looks on the phone.</summary>
    public static Border Bubble(TextBlock text)
    {
        text.SetResourceReference(FrameworkElement.StyleProperty, "Text.Body");
        text.TextWrapping = TextWrapping.Wrap;
        text.TextTrimming = TextTrimming.None;
        text.FontSize = 15;
        text.LineHeight = 24;
        var bubble = new Border { Child = text, Padding = new Thickness(16, 12, 16, 12), CornerRadius = new CornerRadius(16, 16, 16, 4), BorderThickness = new Thickness(1) };
        bubble.SetResourceReference(Border.BackgroundProperty, "Brush.Tinted");
        bubble.SetResourceReference(Border.BorderBrushProperty, "Brush.TintedLine");
        return bubble;
    }

    public static Border Bubble(string text)
    {
        var block = new TextBlock();
        ShowMessage(block, text);
        return Bubble(block);
    }

    /// <summary>The text of a message in its own direction, also when the program is in the other language.</summary>
    public static void ShowMessage(TextBlock block, string text)
    {
        block.Text = text;
        block.FlowDirection = DirectionOf(text);
    }

    /// <summary>An input for the text of a message: it follows the direction of what is typed.</summary>
    public static TextBox MessageInput(TextBox box)
    {
        box.Padding = LongTextPadding;
        void Follow()
        {
            if (box.Text.Length == 0)
            {
                box.ClearValue(FrameworkElement.FlowDirectionProperty);
            }
            else
            {
                box.FlowDirection = DirectionOf(box.Text);
            }
        }

        box.TextChanged += (_, _) => Follow();
        Follow();
        return box;
    }

    /// <summary>What Syriatel answered: read only, but it can be selected and copied.</summary>
    public static TextBox RawAnswer(string? answer) => new()
    {
        Text = answer ?? "",
        IsReadOnly = true,
        TextWrapping = TextWrapping.Wrap,
        AcceptsReturn = true,
        FlowDirection = FlowDirection.LeftToRight,
        MaxHeight = 150,
        FontSize = 13,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        VerticalContentAlignment = VerticalAlignment.Top,
        Padding = LongTextPadding,
    };

    private static Thickness LongTextPadding => new(14, 10, 14, 10);

    private static FlowDirection DirectionOf(string text) => BidiText.HasRtl(text) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    /// <summary>A name and its value on one line.</summary>
    public static Grid Line(LocalText name, string value, bool leftToRight = false)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
        grid.Children.Add(FinanceUi.Caption(name.Current));
        var text = DocumentsUi.Strong(value, 14);
        text.TextWrapping = TextWrapping.Wrap;
        text.TextTrimming = TextTrimming.None;
        text.HorizontalAlignment = HorizontalAlignment.Left;
        if (leftToRight)
        {
            text.FlowDirection = FlowDirection.LeftToRight;
        }

        Grid.SetColumn(text, 1);
        grid.Children.Add(text);
        return grid;
    }

    /// <summary>The hours of a day to choose from, with <paramref name="current"/> chosen.</summary>
    public static void FillHours(ComboBox box, TimeOnly current)
    {
        box.FlowDirection = FlowDirection.LeftToRight;
        box.ItemsSource = Logic.BackupTimes.Choices(current).Select(t => new Choice(t, Logic.BackupTimes.Format(t))).ToList();
        box.SelectedItem = box.Items.OfType<Choice>().First(c => Equals(c.Value, new TimeOnly(current.Hour, current.Minute)));
    }

    /// <summary>Puts <paramref name="choices"/> in the list and keeps what was chosen, or chooses <paramref name="selected"/>.</summary>
    public static void Fill(ComboBox box, IEnumerable<Choice> choices, object? selected)
    {
        var list = choices.ToList();
        box.ItemsSource = list;
        box.SelectedItem = list.FirstOrDefault(c => Equals(c.Value, selected)) ?? list.FirstOrDefault();
    }

    /// <summary>The members of a list with their numbers, for a dialog.</summary>
    public static StackPanel MemberList(IReadOnlyList<SmsMemberDto> members)
    {
        var panel = new StackPanel();
        foreach (var member in members)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var name = DocumentsUi.Strong(member.FullName, 14);
            name.FlowDirection = BidiText.HasRtl(member.FullName) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            name.HorizontalAlignment = HorizontalAlignment.Left;
            row.Children.Add(name);
            var phone = FinanceUi.Caption(string.IsNullOrWhiteSpace(member.Phone) ? "—" : member.Phone);
            phone.FlowDirection = FlowDirection.LeftToRight;
            phone.HorizontalAlignment = HorizontalAlignment.Left;
            Grid.SetColumn(phone, 1);
            row.Children.Add(phone);
            panel.Children.Add(row);
        }

        return panel;
    }
}

/// <summary>The inputs for the blanks of a template that are typed when sending.</summary>
internal sealed class TypedValues : StackPanel
{
    private readonly Dictionary<int, TextBox> boxes = [];

    public event EventHandler? Changed;

    public IReadOnlyDictionary<int, string> Values => boxes.ToDictionary(b => b.Key, b => b.Value.Text.Trim());

    /// <summary>One input for each typed blank; what was typed for the same number stays.</summary>
    public void Show(SmsTemplateDto? template, AppLanguage language, IReadOnlyDictionary<int, string>? values = null)
    {
        var typed = values ?? Values;
        boxes.Clear();
        Children.Clear();
        foreach (var number in template is null ? [] : SmsText.Blanks(template.Text))
        {
            var blank = template!.Blanks.FirstOrDefault(b => b.Number == number);
            if (blank is not null && blank.Source != SmsBlank.Typed)
            {
                continue;
            }

            var box = new TextBox { Text = typed.GetValueOrDefault(number) ?? "", MaxLength = SmsText.ValueMaxLength };
            box.TextChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
            boxes[number] = box;
            Children.Add(new FormField { Label = BlankName(blank, number, language), Content = box, Margin = new Thickness(0, 12, 0, 0) });
        }
    }

    private static string BlankName(SmsBlankDef? blank, int number, AppLanguage language) =>
        string.IsNullOrWhiteSpace(blank?.Label)
            ? MessagesText.BlankNumber.Format(language, number)
            : blank.Label + " " + BidiText.Ltr("(" + number.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")");
}
