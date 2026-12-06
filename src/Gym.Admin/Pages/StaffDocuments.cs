using System.Windows;
using System.Windows.Controls;
using Gym.Admin.Logic;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

/// <summary>
/// A staff member's documents (H3), opened from the Staff page: his contracts with their states (each opens the
/// contracts page on it), where he stands with the company policy and the privacy policy, "Record acknowledgement" and
/// "New contract". Everything is a notice: nothing is required.
/// </summary>
internal static class StaffDocuments
{
    public static async Task ShowAsync(FrameworkElement owner, PageContext context, StaffDto person)
    {
        ArgumentNullException.ThrowIfNull(person);
        var language = context.Language;
        IReadOnlyList<StaffContractDto> contracts = [];
        IReadOnlyList<AcceptanceStatusDto> standing = [];
        try
        {
            if (DocumentsUi.CanManageContracts(context))
            {
                contracts = await context.Api.GetStaffContractsAsync(person.Id).ConfigureAwait(true);
            }

            standing = await context.Api.GetAcceptanceStatusAsync(staffId: person.Id).ConfigureAwait(true);
        }
        catch (GymApiException ex)
        {
            context.Ui.Toast(DocumentErrors.Describe(ex, language), ToastKind.Error);
            return;
        }

        var today = FinanceUi.Today;
        var content = new StackPanel();
        var contractsTitle = DocumentsUi.Strong(ContractsText.HisContracts.Format(language, person.FullName), 16);
        content.Children.Add(contractsTitle);
        if (contracts.Count == 0)
        {
            var none = DocumentsUi.Caption(ContractsText.NoContracts.For(language));
            none.Margin = new Thickness(0, 4, 0, 0);
            content.Children.Add(none);
        }

        foreach (var c in contracts.OrderByDescending(c => c.StartDate))
        {
            var line = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            var pill = new StatusPill { Tone = ContractView.Tone(c.Status), Text = ContractView.Name(c.Status).For(language), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(pill, Dock.Right);
            line.Children.Add(pill);
            var open = new Button
            {
                Content = ContractView.NumberText(c.Number, language) + " · " + ContractView.Period(c, language) + " · " + ContractView.Days(c, today, language),
                HorizontalAlignment = HorizontalAlignment.Left,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 0, 8, 0),
            };
            open.SetResourceReference(FrameworkElement.StyleProperty, "Button.Ghost");
            var id = c.Id;
            open.Click += (_, _) => DocumentsUi.OpenContracts(owner, context, person.Id, id);
            line.Children.Add(open);
            content.Children.Add(line);
        }

        var actions = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        if (DocumentsUi.CanManageContracts(context))
        {
            var all = new Button { Content = ContractsText.OpenContracts.For(language), Margin = new Thickness(0, 0, 10, 8), Padding = new Thickness(14, 0, 14, 0) };
            all.SetResourceReference(FrameworkElement.StyleProperty, "Button.Secondary");
            ThemeAssist.SetIcon(all, DocumentIcons.Contract);
            all.Click += (_, _) => DocumentsUi.OpenContracts(owner, context, person.Id, null);
            actions.Children.Add(all);
        }

        content.Children.Add(actions);

        var policies = DocumentsUi.Strong(AcceptancesText.Acknowledgements.For(language), 16);
        policies.Margin = new Thickness(0, 14, 0, 4);
        content.Children.Add(policies);
        foreach (var status in standing)
        {
            var line = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
            var pill = new StatusPill
            {
                Tone = status.AcceptedCurrent ? PillTone.Good : status.Latest is null ? PillTone.Neutral : PillTone.Warning,
                Text = AcceptanceList.Standing(status, language),
                VerticalAlignment = VerticalAlignment.Center,
            };
            DockPanel.SetDock(pill, Dock.Right);
            line.Children.Add(pill);
            var name = new TextBlock { Text = language == AppLanguage.Arabic ? status.NameAr : status.NameEn, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 10, 0) };
            name.SetResourceReference(FrameworkElement.StyleProperty, "Text.Body");
            line.Children.Add(name);
            content.Children.Add(line);
        }

        var note = DocumentsUi.Caption(AcceptancesText.NeverRequired.For(language));
        note.Margin = new Thickness(0, 8, 0, 0);
        content.Children.Add(note);

        var canRecord = DocumentsUi.CanEditDocuments(context);
        await context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = FinanceUi.Both(l => AcceptancesText.StaffDocumentsTitle.Format(l, person.FullName)),
            Content = content,
            PrimaryText = canRecord ? AcceptancesText.RecordAcknowledgement : CommonText.Close,
            SecondaryText = canRecord ? CommonText.Close : null,
            Width = 680,
            OnPrimary = canRecord
                ? async () =>
                {
                    await AcceptanceDialogs.RecordStaffAsync(owner, context, person.Id, drawForSmoke: false).ConfigureAwait(true);
                    return true;
                }
                : null,
        }).ConfigureAwait(true);
    }
}

/// <summary>
/// The dashboard's reminder (H3): staff contracts that are expiring or expired without a renewal (a notice, never a
/// block), the soonest end first, with "Open contracts". Hidden when there is nothing to look at or the login may not
/// see the contracts.
/// </summary>
public sealed class ContractReminderCard : Border
{
    private const int Shown = 3;
    private IReadOnlyList<ContractReminderDto> reminders = [];
    private PageContext? context;

    public ContractReminderCard()
    {
        Visibility = Visibility.Collapsed;
        CornerRadius = new CornerRadius(18);
        BorderThickness = new Thickness(1);
        Padding = new Thickness(16, 10, 16, 10);
        Margin = new Thickness(0, 0, 0, 14);
        SetResourceReference(BackgroundProperty, "Brush.WarningSoft");
        SetResourceReference(BorderBrushProperty, "Brush.WarningLine");
    }

    /// <summary>Loads the reminders (no permission or an older server: hidden).</summary>
    public async Task LoadAsync(PageContext page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        context = page;
        try
        {
            reminders = page.Session.Access.AllowsAny(PermissionNames.DocumentsContracts, PermissionNames.Dashboard)
                ? await page.Api.GetContractRemindersAsync(cancellationToken).ConfigureAwait(true)
                : [];
        }
        catch (GymApiException)
        {
            reminders = [];
        }

        Render();
    }

    /// <summary>Draws the card again in the current language.</summary>
    public void Render()
    {
        if (context is not { } page || reminders.Count == 0)
        {
            Visibility = Visibility.Collapsed;
            Child = null;
            return;
        }

        var language = page.Language;
        var expired = reminders.Count(r => r.Status == ContractStatus.Expired);
        var icon = new Icon { Data = DocumentIcons.Contract, Size = 22, VerticalAlignment = VerticalAlignment.Center };
        icon.SetResourceReference(Icon.ForegroundProperty, "Brush.Warning");
        DockPanel.SetDock(icon, Dock.Left);

        var open = new Button { Content = ContractsText.OpenContracts.For(language), Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        open.SetResourceReference(StyleProperty, "Button.Secondary");
        open.Click += (_, _) => DocumentsUi.OpenContracts(this, page, null, reminders[0].ContractId);
        DockPanel.SetDock(open, Dock.Right);

        var title = new TextBlock
        {
            Text = BidiText.FixNumbers(ContractsText.ReminderTitle.Format(language, NumberText.Format(reminders.Count)), language)
                + (expired > 0 ? " · " + ContractsText.ReminderExpired.Format(language, NumberText.Format(expired)) : ""),
            TextWrapping = TextWrapping.Wrap,
        };
        title.SetResourceReference(StyleProperty, "Text.Strong");
        var chips = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        foreach (var r in reminders.Take(Shown))
        {
            var when = r.Status == ContractStatus.Expired
                ? ContractsText.EndedAgo.Format(language, AdminText.Days(Math.Max(1, -r.DaysLeft), language))
                : r.DaysLeft <= 0 ? ContractsText.EndsToday.For(language) : ContractsText.EndsIn.Format(language, AdminText.Days(r.DaysLeft, language));
            var text = r.StaffName + " · " + ContractView.NumberText(r.Number, language) + " · " + when + (r.RenewalId is not null ? " · " + ContractsText.RenewalDraftReady.For(language) : "");
            chips.Children.Add(new StatusPill
            {
                Tone = r.Status == ContractStatus.Expired ? PillTone.Bad : PillTone.Warning,
                Text = text,
                Margin = new Thickness(0, 0, 8, 4),
            });
        }

        if (reminders.Count > Shown)
        {
            var more = new TextBlock { Text = ContractsText.ReminderMore.Format(language, NumberText.Format(reminders.Count - Shown)), VerticalAlignment = VerticalAlignment.Center };
            more.SetResourceReference(StyleProperty, "Text.Caption");
            chips.Children.Add(more);
        }

        var texts = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(title);
        texts.Children.Add(chips);
        var line = new DockPanel();
        line.Children.Add(icon);
        line.Children.Add(open);
        line.Children.Add(texts);
        Child = line;
        Visibility = Visibility.Visible;
    }
}
