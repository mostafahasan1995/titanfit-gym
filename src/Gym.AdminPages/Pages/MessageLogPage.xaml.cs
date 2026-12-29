using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

/// <summary>Message log (v0.9, docs/PLAN.md "Messages"): every message and what became of it; send again, cancel, totals.</summary>
public partial class MessageLogPage : PageView
{
    private const int PageSize = 50;

    private SmsLogDto? log;
    private int page = 1;
    private int version;
    private bool filling = true;

    public MessageLogPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
        FillBoxes();
        filling = false;
    }

    /// <summary>Resending and cancelling need the right to send; the log alone may also be read with the right to manage.</summary>
    private bool CanSend => Context.Session.Access.Allows(PermissionNames.MessagesSend);

    private List<SmsMessageDto> Chosen => LogGrid.SelectedItems.OfType<MessageLogRow>().Select(r => r.Message).ToList();

    public override Task OnShownAsync(CancellationToken cancellationToken) => LoadAsync(cancellationToken);

    public override void OnLanguageChanged()
    {
        filling = true;
        FillBoxes();
        filling = false;
        Render();
    }

    internal async Task ShowForSmokeAsync(SmsState? state)
    {
        filling = true;
        MessagesUi.Fill(StateBox, StateChoices(), state);
        filling = false;
        page = 1;
        await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        LogGrid.SelectedIndex = 0;
    }

    internal async Task DetailsForSmokeAsync(SmsState state)
    {
        await ShowForSmokeAsync(state).ConfigureAwait(true);
        _ = DetailsAsync();
    }

    internal async Task ResendForSmokeAsync()
    {
        await ShowForSmokeAsync(SmsState.Unknown).ConfigureAwait(true);
        _ = ResendAsync();
    }

    internal Task TotalsForSmokeAsync()
    {
        _ = TotalsAsync();
        return Task.CompletedTask;
    }

    // The list.

    private IEnumerable<Choice> StateChoices() => Enum.GetValues<SmsState>().Where(s => s != SmsState.Sending)
        .Select(s => new Choice(s, MessagesUi.Name(s).For(Context.Language))).Prepend(new Choice(null, MessagesText.AllStates.For(Context.Language)));

    private void FillBoxes()
    {
        MessagesUi.Fill(StateBox, StateChoices(), (StateBox.SelectedItem as Choice)?.Value);
        MessagesUi.Fill(
            KindBox,
            Enum.GetValues<SmsKind>().Select(k => new Choice(k, MessagesUi.Name(k).For(Context.Language))).Prepend(new Choice(null, MessagesText.AllKinds.For(Context.Language))),
            (KindBox.SelectedItem as Choice)?.Value);
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var mine = ++version;
        var found = await Context.Api.GetSmsLogAsync(
            Period.From, Period.To, Forms.Selected<SmsState?>(StateBox), Forms.Selected<SmsKind?>(KindBox), FormChecks.Optional(Search.Text), page, PageSize, cancellationToken).ConfigureAwait(true);
        if (mine == version)
        {
            log = found;
            Render();
        }
    }

    private void Render()
    {
        var language = Context.Language;
        var chosen = Chosen.Select(m => m.Id).ToHashSet();
        var rows = (log?.Items ?? []).Select(m => new MessageLogRow(
            m,
            DateText.ShortDate(DateOnly.FromDateTime(m.CreatedAt.ToLocalTime()), language),
            DateText.Time(m.CreatedAt),
            string.IsNullOrWhiteSpace(m.MemberName) ? "—" : m.MemberName,
            Direction(m.MemberName),
            PhoneText.Format(m.Number),
            m.Text.ReplaceLineEndings(" "),
            m.Text,
            Direction(m.Text),
            MessagesUi.Name(m.Kind).For(language) + (m.TemplateName is null || m.Kind != SmsKind.Manual ? "" : " · " + m.TemplateName),
            NumberText.Format(m.Parts),
            MessagesUi.Name(m.State).For(language),
            m.Error is { } error ? MessageErrors.Of(error).For(language) : null,
            MessagesUi.Tone(m.State))).ToList();
        LogGrid.ItemsSource = rows;
        foreach (var row in rows.Where(r => chosen.Contains(r.Message.Id)))
        {
            LogGrid.SelectedItems.Add(row);
        }

        LogGrid.Visibility = rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        LogEmpty.Visibility = log is not null && rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        var total = log?.Total ?? 0;
        var first = total == 0 ? 0 : ((page - 1) * PageSize) + 1;
        var last = Math.Min(page * PageSize, total);
        PageText.Text = BidiText.FixNumbers(MembersText.PageOf.Format(language, NumberText.Format(first), NumberText.Format(last), NumberText.Format(total)), language);
        PreviousButton.IsEnabled = page > 1;
        NextButton.IsEnabled = last < total;

        // How many of each state in these days, whatever state is chosen.
        SummaryText.Text = BidiText.FixNumbers(
            string.Join("  ·  ", Enum.GetValues<SmsState>().Where(s => log?.States.GetValueOrDefault(s) > 0)
                .Select(s => MessagesUi.Name(s).For(language) + ": " + NumberText.Format(log!.States[s]))),
            language);
        SummaryText.Visibility = SummaryText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        CancelAllButton.Visibility = CanSend && log?.States.GetValueOrDefault(SmsState.Waiting) > 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowButtons();

        static FlowDirection Direction(string text) => BidiText.HasRtl(text) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    }

    private void ShowButtons()
    {
        var chosen = Chosen;
        DetailsButton.IsEnabled = chosen.Count == 1;
        ResendButton.Visibility = CanSend ? Visibility.Visible : Visibility.Collapsed;
        CancelButton.Visibility = ResendButton.Visibility;
        ResendButton.IsEnabled = chosen.Any(m => m.CanResend);
        CancelButton.IsEnabled = chosen.Any(m => m.CanCancel);
    }

    private async void OnFilterChanged(object? sender, EventArgs e) => await ReloadAsync().ConfigureAwait(true);

    private async void OnBoxChanged(object sender, SelectionChangedEventArgs e) => await ReloadAsync().ConfigureAwait(true);

    private Task ReloadAsync()
    {
        if (filling)
        {
            return Task.CompletedTask;
        }

        page = 1;
        return RunAsync(() => LoadAsync(CancellationToken.None));
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e) => ShowButtons();

    private async void OnPreviousClick(object sender, RoutedEventArgs e)
    {
        page = Math.Max(1, page - 1);
        await RunAsync(() => LoadAsync(CancellationToken.None)).ConfigureAwait(true);
    }

    private async void OnNextClick(object sender, RoutedEventArgs e)
    {
        page++;
        await RunAsync(() => LoadAsync(CancellationToken.None)).ConfigureAwait(true);
    }

    // Details.

    private async void OnDetailsClick(object sender, RoutedEventArgs e) => await RunAsync(DetailsAsync).ConfigureAwait(true);

    private async void OnRowDoubleClick(object sender, MouseButtonEventArgs e)
    {
        // Not on the header or the scroll bar.
        for (var at = e.OriginalSource as DependencyObject; at is Visual; at = VisualTreeHelper.GetParent(at))
        {
            if (at is DataGridRow)
            {
                await RunAsync(DetailsAsync).ConfigureAwait(true);
                return;
            }
        }
    }

    private Task DetailsAsync()
    {
        if (Chosen is not [var m])
        {
            return Task.CompletedTask;
        }

        var language = Context.Language;
        string When(DateTime utc) => BidiText.FixNumbers(DateText.DateAndTime(utc, language), language);
        var pill = new StatusPill { Tone = MessagesUi.Tone(m.State), Text = MessagesUi.Name(m.State).For(language), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 10) };
        var bubble = MessagesUi.Bubble(m.Text);
        bubble.Margin = new Thickness(0, 0, 0, 14);
        var content = new StackPanel { Children = { pill } };
        if (m.Error is { } error)
        {
            var problem = FinanceUi.Caption(MessageErrors.Of(error).For(language), "Brush.Warning");
            problem.FontSize = 14;
            problem.Margin = new Thickness(0, 0, 0, 12);
            content.Children.Add(problem);
        }

        content.Children.Add(bubble);
        content.Children.Add(MessagesUi.Line(MessagesText.ColumnMember, string.IsNullOrWhiteSpace(m.MemberName) ? "—" : m.MemberName));
        content.Children.Add(MessagesUi.Line(MessagesText.ColumnNumber, PhoneText.Format(m.Number), leftToRight: true));
        content.Children.Add(MessagesUi.Line(MessagesText.Kind, MessagesUi.Name(m.Kind).For(language)));
        if (m.TemplateName is { } template)
        {
            content.Children.Add(MessagesUi.Line(MessagesText.Template, template));
        }

        content.Children.Add(MessagesUi.Line(MessagesText.ColumnParts, NumberText.Format(m.Parts)));
        content.Children.Add(MessagesUi.Line(MessagesText.CreatedAt, When(m.CreatedAt)));
        if (m.CreatedBy is { } by)
        {
            content.Children.Add(MessagesUi.Line(MessagesText.SentBy, by));
        }

        if (m.State == SmsState.Waiting && m.NotBefore > DateTime.UtcNow)
        {
            content.Children.Add(MessagesUi.Line(MessagesText.NotBefore, When(m.NotBefore)));
        }

        if (m.SentAt is { } sent)
        {
            content.Children.Add(MessagesUi.Line(MessagesText.SentAt, When(sent)));
        }

        content.Children.Add(MessagesUi.Line(MessagesText.StateAt, When(m.StateAt)));
        if (m.JobId is { } job)
        {
            content.Children.Add(MessagesUi.Line(MessagesText.JobNumber, job, leftToRight: true));
        }

        if (!string.IsNullOrWhiteSpace(m.Answer))
        {
            content.Children.Add(FinanceUi.Labelled(MessagesText.Answer, MessagesUi.RawAnswer(m.Answer)));
        }

        return Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = MessagesText.Details,
            Content = content,
            PrimaryText = CommonText.Close,
            SecondaryText = null,
            Width = 600,
        });
    }

    // Send again and cancel.

    private async void OnResendClick(object sender, RoutedEventArgs e) => await RunAsync(ResendAsync).ConfigureAwait(true);

    private async Task ResendAsync()
    {
        var language = Context.Language;
        var chosen = Chosen.Where(m => m.CanResend).ToList();
        if (chosen.Count == 0)
        {
            Context.Ui.Toast(MessagesText.CannotResend, ToastKind.Warning);
            return;
        }

        var unknown = chosen.Count(m => m.State == SmsState.Unknown);
        var message = FinanceUi.Both(l => BidiText.FixNumbers(
            MessagesText.ResendMessage.Format(l, NumberText.Format(chosen.Count))
            + (unknown > 0 ? "\n" + MessagesText.ResendUnknown.Format(l, NumberText.Format(unknown)) : ""),
            l));
        if (await Context.Ui.ConfirmAsync(MessagesText.ResendTitle, message, MessagesText.Resend).ConfigureAwait(true))
        {
            var done = await Context.Api.ResendSmsAsync(new SmsIdsRequest(chosen.Select(m => m.Id).ToList(), MaybeSent: unknown > 0)).ConfigureAwait(true);
            Context.Ui.Toast(BidiText.FixNumbers(MessagesText.ResentDone.Format(language, NumberText.Format(done.Changed)), language));
            await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        }
    }

    private async void OnCancelClick(object sender, RoutedEventArgs e) => await RunAsync(async () =>
    {
        var ids = Chosen.Where(m => m.CanCancel).Select(m => m.Id).ToList();
        if (ids.Count == 0)
        {
            Context.Ui.Toast(MessagesText.CannotCancel, ToastKind.Warning);
            return;
        }

        await CancelAsync(ids, MessagesText.CancelOneTitle).ConfigureAwait(true);
    }).ConfigureAwait(true);

    private async void OnCancelAllClick(object sender, RoutedEventArgs e) => await RunAsync(() => CancelAsync([], MessagesText.CancelAllTitle)).ConfigureAwait(true);

    /// <summary>Cancels these, or all that wait when there are none.</summary>
    private async Task CancelAsync(IReadOnlyList<long> ids, LocalText title)
    {
        if (await Context.Ui.ConfirmAsync(title, MessagesText.CancelAllMessage, CommonText.Yes, danger: true).ConfigureAwait(true))
        {
            var done = await Context.Api.CancelSmsAsync(new SmsIdsRequest(ids)).ConfigureAwait(true);
            Context.Ui.Toast(BidiText.FixNumbers(MessagesText.CancelledDone.Format(Context.Language, NumberText.Format(done.Changed)), Context.Language));
            await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        }
    }

    // Totals.

    private async void OnTotalsClick(object sender, RoutedEventArgs e) => await RunAsync(TotalsAsync).ConfigureAwait(true);

    private async Task TotalsAsync()
    {
        var language = Context.Language;
        var (segment, buttons) = DocumentsUi.Segment("MessageTotals-" + Guid.NewGuid().ToString("N"), 0, MessagesText.ByDay, MessagesText.ByMonth);
        var table = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
        LocalText[] columns =
        [
            MessagesText.TotalPeriod, MessagesText.TotalSent, MessagesText.ColumnParts, MessagesText.StateDelivered, MessagesText.StateNotDelivered,
            MessagesText.StateFailed, MessagesText.StateUnknown, MessagesText.StateTest,
        ];

        void AddRow(IReadOnlyList<string> cells, bool head)
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            for (var i = 0; i < cells.Count; i++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(i == 0 ? 1.7 : 1, GridUnitType.Star) });
                var cell = head ? FinanceUi.Caption(cells[i]) : DocumentsUi.Strong(cells[i], 14);
                cell.FontSize = head ? 12 : 14;
                cell.Margin = new Thickness(0, 0, 8, 0);
                cell.VerticalAlignment = VerticalAlignment.Bottom;
                Grid.SetColumn(cell, i);
                grid.Children.Add(cell);
            }

            table.Children.Add(grid);
        }

        async Task LoadTotalsAsync()
        {
            var byMonth = buttons[1].IsChecked == true;
            var totals = await Context.Api.GetSmsTotalsAsync(byMonth ? new DateOnly(Period.From.Year, 1, 1) : Period.From, Period.To, byMonth).ConfigureAwait(true);
            table.Children.Clear();
            if (totals.Count == 0)
            {
                table.Children.Add(Forms.Note(MessagesText.LogEmpty.For(language)));
                return;
            }

            AddRow(columns.Select(c => c.For(language)).ToList(), head: true);
            foreach (var t in totals)
            {
                AddRow(
                    [
                        byMonth ? DateText.Month(t.Period.Year, t.Period.Month, language) : DateText.ShortDate(t.Period, language),
                        .. new[] { t.Sent, t.Parts, t.Delivered, t.NotDelivered, t.Failed, t.Unknown, t.Test }.Select(n => NumberText.Format(n)),
                    ],
                    head: false);
            }
        }

        foreach (var button in buttons)
        {
            button.Checked += async (_, _) => await RunAsync(LoadTotalsAsync).ConfigureAwait(true);
        }

        await LoadTotalsAsync().ConfigureAwait(true);
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = MessagesText.Totals,
            Content = new StackPanel { Children = { segment, table } },
            PrimaryText = CommonText.Close,
            SecondaryText = null,
            Width = 820,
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

/// <summary>One line of the log, in the current language.</summary>
internal sealed record MessageLogRow(
    SmsMessageDto Message,
    string Day,
    string Time,
    string Name,
    FlowDirection NameDirection,
    string Number,
    string Line,
    string Text,
    FlowDirection TextDirection,
    string Kind,
    string Parts,
    string State,
    string? Problem,
    PillTone Tone);
