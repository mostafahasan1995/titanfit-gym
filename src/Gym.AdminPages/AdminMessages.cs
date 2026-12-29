using Gym.Admin.Pages;
using Gym.Client.Sample;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Shell;

namespace Gym.Admin;

/// <summary>
/// Messages (v0.9, docs/PLAN.md "Messages"): the sidebar group (send, templates, automatic, log, settings; permissions
/// <c>messages.send</c> and <c>messages.manage</c>) and its smoke screenshot states. Spread into <see cref="AdminPages"/>.
/// </summary>
internal static class AdminMessages
{
    public const string SendId = "messages-send";
    public const string TemplatesId = "messages-templates";
    public const string AutomaticId = "messages-automatic";
    public const string LogId = "messages-log";
    public const string SettingsId = "messages-settings";

    public static IReadOnlyList<ShellPage> Pages { get; } =
    [
        new(SendId, MessageIcons.Plane, MessagesText.Send, context => new SendMessagePage(context)),
        new(TemplatesId, MessageIcons.Bubble, MessagesText.Templates, context => new MessageTemplatesPage(context)),
        new(AutomaticId, MessageIcons.Bell, MessagesText.Automatic, context => new AutomaticMessagesPage(context)),
        new(LogId, MessageIcons.Lines, MessagesText.Log, context => new MessageLogPage(context)),
        new(SettingsId, UiIcons.Settings, MessagesText.Settings, context => new MessageSettingsPage(context)),
    ];

    /// <summary>The group's pages in the sidebar order.</summary>
    public static IReadOnlyList<string> Order { get; } = [SendId, TemplatesId, AutomaticId, LogId, SettingsId];

    /// <summary>The Messages pages' states and dialogs. The last ones change the sample to the state after the installation.</summary>
    public static IReadOnlyList<SmokeState> SmokeStates { get; } =
    [
        new("messages-send-ending", SendId, view => ((SendMessagePage)view).ShowForSmokeAsync(SmsAudience.EndingSoon, 1)),
        new("messages-send-typed", SendId, view => ((SendMessagePage)view).ShowForSmokeAsync(
            SmsAudience.All, 5, typed: new Dictionary<int, string> { [1] = "الجمعة 1/1", [2] = "رأس السنة" }, later: true)),
        new("messages-send-no-code", SendId, view => ((SendMessagePage)view).ShowForSmokeAsync(SmsAudience.Ended, 2)),
        new("messages-send-text", SendId, view => ((SendMessagePage)view).ShowForSmokeAsync(SmsAudience.Plan, null, "النادي مغلق غدًا للصيانة. نراكم بعد غد بخير.")),
        new("messages-send-picked", SendId, view => ((SendMessagePage)view).ShowForSmokeAsync(SmsAudience.Picked, 3)),
        new("messages-send-pick", SendId, view => ((SendMessagePage)view).PickForSmokeAsync()),
        new("messages-send-confirm", SendId, view => ((SendMessagePage)view).ConfirmForSmokeAsync()),
        new("messages-send-without", SendId, view => ((SendMessagePage)view).WithoutForSmokeAsync()),

        new("messages-templates-draft", TemplatesId, view => ((MessageTemplatesPage)view).ShowForSmokeAsync(4)),
        new("messages-templates-edit", TemplatesId, view => ((MessageTemplatesPage)view).EditForSmokeAsync(5)),
        new("messages-templates-new", TemplatesId, view => ((MessageTemplatesPage)view).EditForSmokeAsync(0)),
        new("messages-templates-letter", TemplatesId, view => ((MessageTemplatesPage)view).LetterForSmokeAsync()),
        new("messages-templates-print", TemplatesId, view => ((MessageTemplatesPage)view).PrintForSmokeAsync()),

        new("messages-automatic-attending", AutomaticId, view => ((AutomaticMessagesPage)view).ShowForSmokeAsync(SmsRuleKind.Welcome)),
        new("messages-automatic-today", AutomaticId, view => ((AutomaticMessagesPage)view).TodayForSmokeAsync(SmsRuleKind.StillAttending)),

        new("messages-log-failed", LogId, view => ((MessageLogPage)view).ShowForSmokeAsync(SmsState.Failed)),
        new("messages-log-details", LogId, view => ((MessageLogPage)view).DetailsForSmokeAsync(SmsState.Failed)),
        new("messages-log-resend", LogId, view => ((MessageLogPage)view).ResendForSmokeAsync()),
        new("messages-log-totals", LogId, view => ((MessageLogPage)view).TotalsForSmokeAsync()),

        new("messages-settings-check", SettingsId, view => ((MessageSettingsPage)view).CheckForSmokeAsync()),
        new("messages-settings-blocked", SettingsId, view => ((MessageSettingsPage)view).BlockedForSmokeAsync()),
        new("messages-settings-certificate", SettingsId, view => ((MessageSettingsPage)view).CertificateForSmokeAsync()),
        new("messages-settings-trial", SettingsId, view => ((MessageSettingsPage)view).TrialForSmokeAsync()),
        new("messages-settings-advanced", SettingsId, view => ((MessageSettingsPage)view).AdvancedForSmokeAsync()),

        // The state after the installation: off, in test mode, nothing filled in.
        new("messages-fresh-settings", SettingsId, view => FreshAsync(view, page => ((MessageSettingsPage)page).FreshForSmokeAsync())),
        new("messages-fresh-send", SendId, view => FreshAsync(view, page => page.OnShownAsync(CancellationToken.None))),
        new("messages-fresh-log", LogId, view => FreshAsync(view, page => ((MessageLogPage)page).ShowForSmokeAsync(null))),
    ];

    private static Task FreshAsync(System.Windows.FrameworkElement view, Func<PageView, Task> show)
    {
        var page = (PageView)view;
        (page.Context.Api as SampleGymApi)?.UseFreshMessages();
        return show(page);
    }
}
