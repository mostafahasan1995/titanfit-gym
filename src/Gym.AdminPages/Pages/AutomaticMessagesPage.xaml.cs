using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

/// <summary>Automatic messages (v0.9, docs/PLAN.md "Messages"): the three rules, each in a card that is saved on its own.</summary>
public partial class AutomaticMessagesPage : PageView
{
    private readonly List<MessageRuleCard> cards = [];
    private IReadOnlyList<SmsTemplateDto> templates = [];
    private SmsStatusDto? status;

    public AutomaticMessagesPage(PageContext context)
        : base(context) => InitializeComponent();

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        status = await Context.Api.GetSmsStatusAsync(cancellationToken).ConfigureAwait(true);
        templates = await Context.Api.GetSmsTemplatesAsync(cancellationToken).ConfigureAwait(true);
        Draw(await Context.Api.GetSmsRulesAsync(cancellationToken).ConfigureAwait(true));
    }

    public override void OnLanguageChanged() => Draw(cards.Select(c => c.Rule).ToList());

    internal Task ShowForSmokeAsync(SmsRuleKind kind)
    {
        var card = cards.First(c => c.Rule.Kind == kind);
        card.View.BringIntoView();
        return Task.CompletedTask;
    }

    internal Task TodayForSmokeAsync(SmsRuleKind kind)
    {
        _ = TodayAsync(cards.First(c => c.Rule.Kind == kind));
        return Task.CompletedTask;
    }

    private void Draw(IReadOnlyList<SmsRuleDto> rules)
    {
        StatusBar.Show(status, Context.Language);
        cards.Clear();
        Cards.Children.Clear();
        foreach (var rule in rules.OrderBy(r => r.Kind))
        {
            var card = new MessageRuleCard(rule, templates, Context.Language);
            card.SaveClicked += async (_, _) => await RunAsync(() => SaveAsync(card)).ConfigureAwait(true);
            card.TodayClicked += async (_, _) => await RunAsync(() => TodayAsync(card)).ConfigureAwait(true);
            cards.Add(card);
            Cards.Children.Add(card.View);
        }
    }

    private async Task SaveAsync(MessageRuleCard card)
    {
        if (card.Read(Context.Language) is { } request)
        {
            card.Saved(await Context.Api.SaveSmsRuleAsync(card.Rule.Kind, request).ConfigureAwait(true), Context.Language);
            Context.Ui.Toast(AdminText.Saved);
        }
    }

    private async Task TodayAsync(MessageRuleCard card)
    {
        if (card.IsChanged)
        {
            Context.Ui.Toast(MessagesText.SaveFirst, ToastKind.Warning);
            return;
        }

        var language = Context.Language;
        var today = await Context.Api.PreviewSmsRuleAsync(card.Rule.Kind).ConfigureAwait(true);
        var content = new StackPanel();
        void Add(string text, string? brush = null)
        {
            var line = FinanceUi.Caption(BidiText.FixNumbers(text, language), brush);
            line.FontSize = 14;
            line.Margin = new Thickness(0, 0, 0, 8);
            content.Children.Add(line);
        }

        if (today.Problem is { } problem)
        {
            Add(MessagesText.TodayProblem.Format(language, MessageErrors.OfCode(problem, language)), "Brush.Warning");
        }

        Add(today.Items.Count == 0 ? MessagesText.TodayNobody.For(language) : MessagesText.TodayCount.Format(language, NumberText.Format(today.Items.Count)));
        if (today.Already > 0)
        {
            Add(MessagesText.TodayAlready.Format(language, NumberText.Format(today.Already)));
        }

        if (today.NoMessages > 0)
        {
            Add(MessagesText.NoMessagesCount.Format(language, NumberText.Format(today.NoMessages)));
        }

        foreach (var item in today.Items)
        {
            var head = FinanceUi.Caption(MessagesText.SampleOf.Format(language, item.MemberName, MessagesUi.Phone(item.Number)));
            head.Margin = new Thickness(0, 6, 0, 4);
            content.Children.Add(head);
            content.Children.Add(MessagesUi.Bubble(item.Text));
        }

        if (today.WithoutNumber.Count > 0)
        {
            var head = FinanceUi.Caption(BidiText.FixNumbers(MessagesText.WithoutNumber.Format(language, NumberText.Format(today.WithoutNumber.Count)), language), "Brush.Warning");
            head.Margin = new Thickness(0, 14, 0, 6);
            content.Children.Add(head);
            content.Children.Add(MessagesUi.MemberList(today.WithoutNumber));
        }

        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = MessagesText.WhoToday,
            Message = MessagesUi.Name(MessageRuleCard.KindOf(card.Rule.Kind)),
            Content = content,
            PrimaryText = CommonText.Close,
            SecondaryText = null,
            Width = 600,
        }).ConfigureAwait(true);
    }

    private async Task RunAsync(Func<Task> work)
    {
        try
        {
            await work().ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Show any failure as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.Toast(MessageErrors.Describe(ex, Context.Language), ToastKind.Error);
        }
    }
}

/// <summary>The card of one automatic message.</summary>
internal sealed class MessageRuleCard
{
    private readonly CheckBox on;
    private readonly ComboBox template = new();
    private readonly FormField? daysField;
    private readonly TextBox days = new() { MaxLength = 40, FlowDirection = FlowDirection.LeftToRight };
    private readonly FormField? withinField;
    private readonly TextBox within = new() { MaxLength = 3 };
    private readonly ComboBox hour = new();
    private readonly TypedValues values = new();
    private readonly Button save;
    private readonly TextBlock last = FinanceUi.Caption("");
    private readonly IReadOnlyList<SmsTemplateDto> templates;

    public MessageRuleCard(SmsRuleDto rule, IReadOnlyList<SmsTemplateDto> templates, AppLanguage language)
    {
        Rule = rule;
        this.templates = templates;
        var (title, hint) = rule.Kind switch
        {
            SmsRuleKind.EndingSoon => (MessagesText.RuleEndingSoon, MessagesText.RuleEndingSoonHint),
            SmsRuleKind.StillAttending => (MessagesText.RuleStillAttending, MessagesText.RuleStillAttendingHint),
            _ => (MessagesText.RuleWelcome, MessagesText.RuleWelcomeHint),
        };

        on = Forms.Check(MessagesText.RuleOn, rule.Enabled);
        on.VerticalAlignment = VerticalAlignment.Top;
        on.Margin = new Thickness(14, 0, 0, 0);
        var head = new DockPanel();
        DockPanel.SetDock(on, Dock.Right);
        head.Children.Add(on);
        var titleText = DocumentsUi.Strong(title.For(language), 17);
        head.Children.Add(new StackPanel { Children = { titleText, FinanceUi.Caption(hint.For(language)) } });

        MessagesUi.Fill(
            template,
            templates.Where(t => t.State != SmsTemplateState.Stopped || t.Id == rule.TemplateId).Select(t => new Choice(t.Id, t.Name)).Prepend(new Choice(null, MessagesText.NoTemplateChosen.For(language))),
            rule.TemplateId);
        MessagesUi.FillHours(hour, rule.Hour);
        days.Text = string.Join(", ", rule.Days);
        within.Text = rule.CameWithinDays.ToString(CultureInfo.InvariantCulture);

        var row = new ResponsiveColumns { Columns = rule.Kind switch { SmsRuleKind.EndingSoon => 3, SmsRuleKind.StillAttending => 4, _ => 2 }, MinColumnWidth = 130, Gap = 14, RowGap = 10, Margin = new Thickness(0, 12, 0, 0) };
        row.Children.Add(Forms.Field(MessagesText.Template, template, null));
        if (rule.Kind != SmsRuleKind.Welcome)
        {
            daysField = Forms.Field(rule.Kind == SmsRuleKind.EndingSoon ? MessagesText.DaysBefore : MessagesText.DaysAfter, days, MessagesText.DaysHint);
            row.Children.Add(daysField);
        }

        if (rule.Kind == SmsRuleKind.StillAttending)
        {
            withinField = Forms.Field(MessagesText.CameWithin, within, null);
            row.Children.Add(withinField);
        }

        row.Children.Add(Forms.Field(MessagesText.Hour, hour, null));
        values.Show(Template, language, rule.Values);

        save = new Button { Content = CommonText.Save.For(language), Margin = new Thickness(0, 0, 10, 0), IsEnabled = false };
        save.SetResourceReference(FrameworkElement.StyleProperty, "Button.Secondary");
        ThemeAssist.SetIcon(save, UiIcons.Check);
        save.Click += (_, _) => SaveClicked?.Invoke(this, EventArgs.Empty);
        var today = new Button { Content = MessagesText.WhoToday.For(language), Margin = new Thickness(0, 0, 14, 0) };
        today.SetResourceReference(FrameworkElement.StyleProperty, "Button.Ghost");
        ThemeAssist.SetIcon(today, UiIcons.Users);
        today.Click += (_, _) => TodayClicked?.Invoke(this, EventArgs.Empty);
        last.VerticalAlignment = VerticalAlignment.Center;
        var actions = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        actions.Children.Add(save);
        actions.Children.Add(today);
        actions.Children.Add(last);

        var card = new Border { Child = new StackPanel { Children = { head, row, values, actions } }, Padding = new Thickness(20, 16, 20, 14), Margin = new Thickness(0, 0, 0, 14) };
        card.SetResourceReference(FrameworkElement.StyleProperty, "Card");
        View = card;
        ShowLast(language);

        on.Checked += (_, _) => Changed();
        on.Unchecked += (_, _) => Changed();
        template.SelectionChanged += (_, _) =>
        {
            values.Show(Template, UiLanguage.Current);
            Changed();
        };
        days.TextChanged += (_, _) => Changed();
        within.TextChanged += (_, _) => Changed();
        hour.SelectionChanged += (_, _) => Changed();
        values.Changed += (_, _) => Changed();
    }

    public event EventHandler? SaveClicked;

    public event EventHandler? TodayClicked;

    public SmsRuleDto Rule { get; private set; }

    public Border View { get; }

    public bool IsChanged => save.IsEnabled;

    private SmsTemplateDto? Template => FinanceUi.SelectedId(template) is { } id ? templates.FirstOrDefault(t => t.Id == id) : null;

    public static SmsKind KindOf(SmsRuleKind kind) => kind switch
    {
        SmsRuleKind.EndingSoon => SmsKind.EndingSoon,
        SmsRuleKind.StillAttending => SmsKind.StillAttending,
        _ => SmsKind.Welcome,
    };

    /// <summary>The card as a request, or null (with the message at the field).</summary>
    public SaveSmsRuleRequest? Read(AppLanguage language)
    {
        IReadOnlyList<int>? list = [];
        if (daysField is not null)
        {
            list = MessageDays.Parse(days.Text, Rule.Kind);
            daysField.Error = list is null
                ? BidiText.FixNumbers(MessagesText.DaysInvalid.Format(language, MessageDays.Min(Rule.Kind), SmsRuleDates.MaxDays), language)
                : null;
        }

        var came = Rule.CameWithinDays;
        if (withinField is not null)
        {
            var (value, error) = FormChecks.WholeNumber(within.Text, 1, SmsRuleDates.MaxDays);
            withinField.Error = error?.For(language);
            if (value is null)
            {
                return null;
            }

            came = value.Value;
        }

        return list is null ? null : new SaveSmsRuleRequest(on.IsChecked == true, Template?.Id, list, Forms.Selected<TimeOnly>(hour), came, values.Values);
    }

    public void Saved(SmsRuleDto rule, AppLanguage language)
    {
        Rule = rule;
        save.IsEnabled = false;
        ShowLast(language);
    }

    private void Changed() => save.IsEnabled = true;

    private void ShowLast(AppLanguage language)
    {
        last.Text = Rule.LastRunOn is { } day ? BidiText.FixNumbers(MessagesText.LastRun.Format(language, DateText.ShortDate(day, language)), language) : "";
    }
}
