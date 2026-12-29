using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;
using Microsoft.Win32;

namespace Gym.Admin.Pages;

/// <summary>
/// Send a message (v0.9, docs/PLAN.md "Messages"): the audience, the template or a free text, now or later. The preview comes
/// from the server a moment after each change; the server decides, this page only shows.
/// </summary>
public partial class SendMessagePage : PageView
{
    private const int DefaultDays = 7;

    private readonly TypedValues values = new();
    private readonly DispatcherTimer previewSoon;
    private readonly Dictionary<Guid, SmsMemberDto> picked = [];
    private SmsOptionsDto? options;
    private SmsPreviewDto? preview;
    private int sampleIndex;
    private int version;
    private bool filling = true;

    /// <summary>The same press of Send twice (no answer came, he presses again) is one sending; a change makes a new one.</summary>
    private Guid requestId = Guid.NewGuid();

    public SendMessagePage(PageContext context)
        : base(context)
    {
        previewSoon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        previewSoon.Tick += async (_, _) => await PreviewAsync().ConfigureAwait(true);
        InitializeComponent();
        MessagesUi.MessageInput(FreeTextBox);
        ValuesHost.Children.Add(values);
        values.Changed += (_, _) => Changed();
        FillAudience();
        DaysBox.Text = DefaultDays.ToString(System.Globalization.CultureInfo.InvariantCulture);
        DayPicker.SelectedDate = DateTime.Today.AddDays(1);
        MessagesUi.FillHours(HourBox, new TimeOnly(12, 0));
        ShowInputs();
        filling = false;
        Unloaded += (_, _) => previewSoon.Stop();
    }

    private SmsAudience Audience => Forms.Selected<SmsAudience>(AudienceBox);

    private SmsTemplateDto? Template => TemplateButton.IsChecked == true && Forms.Selected<int>(TemplateBox) is var id and > 0
        ? options?.Templates.FirstOrDefault(t => t.Id == id)
        : null;

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        options = await Context.Api.GetSmsOptionsAsync(cancellationToken).ConfigureAwait(true);
        FillLists();
        await PreviewAsync().ConfigureAwait(true);
    }

    public override void OnLanguageChanged()
    {
        FillAudience();
        FillLists();
        ShowInputs();
        Render();
    }

    /// <summary>Smoke screenshots: an audience and a template with its typed blanks.</summary>
    internal async Task ShowForSmokeAsync(SmsAudience audience, int? templateId, string? text = null, IReadOnlyDictionary<int, string>? typed = null, bool later = false)
    {
        filling = true;
        MessagesUi.Fill(AudienceBox, AudienceChoices(), audience);
        if (audience == SmsAudience.Picked)
        {
            foreach (var member in await Context.Api.SearchSmsMembersAsync("ا").ConfigureAwait(true))
            {
                if (picked.Count < 3)
                {
                    picked[member.Id] = member;
                }
            }
        }

        TextButton.IsChecked = text is not null;
        TemplateButton.IsChecked = text is null;
        FreeTextBox.Text = text ?? "";
        MessagesUi.Fill(TemplateBox, TemplateChoices(), templateId);
        LaterButton.IsChecked = later;
        NowButton.IsChecked = !later;
        values.Show(Template, Context.Language, typed);
        if (audience == SmsAudience.Plan && options?.Plans.FirstOrDefault(p => p.Days == 30) is { } month)
        {
            PlanBox.SelectedItem = PlanBox.Items.OfType<Choice>().FirstOrDefault(c => Equals(c.Value, month.Id));
        }

        ShowInputs();
        filling = false;
        await PreviewAsync().ConfigureAwait(true);
    }

    internal async Task PickForSmokeAsync()
    {
        await ShowForSmokeAsync(SmsAudience.Picked, 1).ConfigureAwait(true);
        _ = PickAsync("ا");
    }

    internal async Task ConfirmForSmokeAsync()
    {
        await ShowForSmokeAsync(SmsAudience.Active, 5, typed: new Dictionary<int, string> { [1] = "الجمعة", [2] = "العيد" }).ConfigureAwait(true);
        _ = SendAsync();
    }

    internal async Task WithoutForSmokeAsync()
    {
        (Context.Api as SampleGymApi)?.UseOddPhones();
        await ShowForSmokeAsync(SmsAudience.All, 1).ConfigureAwait(true);
        _ = ShowWithoutAsync();
    }

    // The form.

    private IEnumerable<Choice> AudienceChoices() => Enum.GetValues<SmsAudience>().Select(a => new Choice(a, MessagesUi.Name(a).For(Context.Language)));

    private IEnumerable<Choice> TemplateChoices() => options?.Templates.Select(t => new Choice(t.Id, t.Name)) ?? [];

    private void FillAudience()
    {
        var before = filling;
        filling = true;
        MessagesUi.Fill(AudienceBox, AudienceChoices(), AudienceBox.SelectedItem is Choice ? Audience : SmsAudience.Active);
        filling = before;
    }

    private void FillLists()
    {
        if (options is null)
        {
            return;
        }

        var language = Context.Language;
        var before = filling;
        filling = true;
        MessagesUi.Fill(TemplateBox, TemplateChoices(), (TemplateBox.SelectedItem as Choice)?.Value);
        MessagesUi.Fill(PlanBox, options.Plans.Select(p => new Choice(p.Id, AdminText.Days(p.Days, language))), (PlanBox.SelectedItem as Choice)?.Value);
        TemplateBox.Visibility = options.Templates.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        NoTemplatesText.Visibility = options.Templates.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
        values.Show(Template, language);
        filling = before;
        StatusBar.Show(options.Status, language);
    }

    private void ShowInputs()
    {
        var language = Context.Language;
        var audience = Audience;
        static Visibility When(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
        DaysField.Visibility = When(audience is SmsAudience.EndingSoon or SmsAudience.Ended);
        DaysField.Label = (audience == SmsAudience.Ended ? MessagesText.EndedWithin : MessagesText.WithinDays).For(language);
        DaysField.Hint = audience == SmsAudience.Ended ? MessagesText.EndedWithinHint.For(language) : null;
        PlanField.Visibility = When(audience == SmsAudience.Plan);
        PickedPanel.Visibility = When(audience == SmsAudience.Picked);
        PickedText.Text = BidiText.FixNumbers(
            MessagesText.ChosenMembers.Format(language, NumberText.Format(picked.Count))
            + (picked.Count > 0 ? "\n" + string.Join(language == AppLanguage.Arabic ? "، " : ", ", picked.Values.Take(6).Select(m => m.FullName)) + (picked.Count > 6 ? "…" : "") : ""),
            language);
        TemplatePanel.Visibility = When(TemplateButton.IsChecked == true);
        TextPanel.Visibility = When(TextButton.IsChecked == true);
        LaterField.Visibility = When(LaterButton.IsChecked == true);
    }

    /// <summary>The form as a request, or null when it is not filled in (with the message at the field).</summary>
    private SmsSendRequest? Read()
    {
        var language = Context.Language;
        int? value = null;
        DaysField.Error = null;
        LaterField.Error = null;
        if (Audience is SmsAudience.EndingSoon || (Audience is SmsAudience.Ended && !string.IsNullOrWhiteSpace(DaysBox.Text)))
        {
            var (days, error) = FormChecks.WholeNumber(DaysBox.Text, Audience == SmsAudience.EndingSoon ? 0 : 1, 3650);
            if (error is { } text)
            {
                DaysField.Error = text.For(language);
                return null;
            }

            value = days;
        }
        else if (Audience is SmsAudience.Plan)
        {
            value = FinanceUi.SelectedId(PlanBox);
            if (value is null)
            {
                return null;
            }
        }

        DateTime? at = null;
        if (LaterButton.IsChecked == true)
        {
            at = DayPicker.SelectedDate?.Date + Forms.Selected<TimeOnly>(HourBox).ToTimeSpan();
            if (at is null || at <= DateTime.Now)
            {
                LaterField.Error = MessagesText.DayInvalid.For(language);
                return null;
            }
        }

        var template = Template;
        var free = TextButton.IsChecked == true && !string.IsNullOrWhiteSpace(FreeTextBox.Text) ? FreeTextBox.Text.Trim() : null;
        return (template is null && free is null) || (Audience == SmsAudience.Picked && picked.Count == 0)
            ? null
            : new SmsSendRequest(Audience, value, Audience == SmsAudience.Picked ? [.. picked.Keys] : null, template?.Id, free, template is null ? null : values.Values, at, requestId);
    }

    private void Changed()
    {
        if (filling)
        {
            return;
        }

        requestId = Guid.NewGuid();
        SendButton.IsEnabled = false;
        previewSoon.Stop();
        previewSoon.Start();
    }

    private void OnAudienceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (filling)
        {
            return;
        }

        filling = true;
        DaysBox.Text = Audience == SmsAudience.Ended ? "" : DefaultDays.ToString(System.Globalization.CultureInfo.InvariantCulture);
        filling = false;
        ShowInputs();
        Changed();
    }

    private void OnTemplateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!filling)
        {
            values.Show(Template, Context.Language);
            Changed();
        }
    }

    private void OnWayChecked(object sender, RoutedEventArgs e)
    {
        if (!filling)
        {
            values.Show(Template, Context.Language);
            ShowInputs();
            Changed();
        }
    }

    private void OnTimeChecked(object sender, RoutedEventArgs e)
    {
        if (!filling)
        {
            ShowInputs();
            Changed();
        }
    }

    private void OnTextChanged(object sender, TextChangedEventArgs e) => Changed();

    private void OnChoiceChanged(object? sender, SelectionChangedEventArgs e) => Changed();

    // The preview.

    private async Task PreviewAsync()
    {
        previewSoon.Stop();
        var mine = ++version;
        SmsPreviewDto? found = null;
        if (Read() is { } request)
        {
            try
            {
                found = await Context.Api.PreviewSmsAsync(request).ConfigureAwait(true);
            }
#pragma warning disable CA1031 // Any failure is shown as a toast; the form stays.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                Context.Ui.Toast(MessageErrors.Describe(ex, Context.Language), ToastKind.Error);
            }
        }

        if (mine != version)
        {
            return;
        }

        preview = found;
        sampleIndex = 0;
        Render();
    }

    private void Render()
    {
        var language = Context.Language;
        PreviewEmpty.Visibility = preview is null ? Visibility.Visible : Visibility.Collapsed;
        PreviewScroller.Visibility = preview is null ? Visibility.Collapsed : Visibility.Visible;
        SendButton.IsEnabled = preview is { Problem: null, Messages: > 0 };
        if (preview is not { } p)
        {
            return;
        }

        CountText.Text = NumberText.Format(p.Messages);
        PartsText.Text = NumberText.Format(p.Parts);
        BalanceText.Text = p.Balance is { } balance ? MessageStatusBar.Balance(balance) : "—";
        Set(ProblemText, p.Problem is { } problem ? MessageErrors.OfCode(problem, language) : null);

        var sample = p.Samples.Count > 0 ? p.Samples[Math.Min(sampleIndex, p.Samples.Count - 1)] : null;
        SampleHeader.Visibility = sample is null ? Visibility.Collapsed : Visibility.Visible;
        LengthText.Visibility = SampleHeader.Visibility;
        BubbleHost.Children.Clear();
        if (sample is not null)
        {
            SampleText.Text = MessagesText.SampleOf.Format(language, sample.MemberName, MessagesUi.Phone(sample.Number));
            BubbleHost.Children.Add(MessagesUi.Bubble(sample.Text));
            LengthText.Text = BidiText.FixNumbers(MessagesUi.Length(sample.Text, language), language);
            var many = p.Samples.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
            NextSampleButton.Visibility = many;
            PreviousSampleButton.Visibility = many;
            PreviousSampleButton.IsEnabled = sampleIndex > 0;
            NextSampleButton.IsEnabled = sampleIndex < p.Samples.Count - 1;
        }

        Set(StartsText, p.StartsAt > DateTime.UtcNow.AddMinutes(2) ? MessagesText.StartsLater.Format(language, DateText.DateAndTime(p.StartsAt, language)) : null);
        WithoutPanel.Visibility = p.WithoutNumber.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Set(WithoutText, MessagesText.WithoutNumber.Format(language, NumberText.Format(p.WithoutNumber.Count)));
        Set(LeftOutText, string.Join("\n", new[]
        {
            p.NoMessages > 0 ? MessagesText.NoMessagesCount.Format(language, NumberText.Format(p.NoMessages)) : null,
            p.SameNumber > 0 ? MessagesText.SameNumberCount.Format(language, NumberText.Format(p.SameNumber)) : null,
        }.Where(t => t is not null)));

        void Set(TextBlock block, string? text)
        {
            block.Text = BidiText.FixNumbers(text ?? "", language);
            block.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    private void OnNextSample(object sender, RoutedEventArgs e)
    {
        sampleIndex++;
        Render();
    }

    private void OnPreviousSample(object sender, RoutedEventArgs e)
    {
        sampleIndex = Math.Max(0, sampleIndex - 1);
        Render();
    }

    private async void OnWithoutClick(object sender, RoutedEventArgs e) => await ShowWithoutAsync().ConfigureAwait(true);

    private Task ShowWithoutAsync() => preview is null
        ? Task.CompletedTask
        : Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = MessagesText.WithoutNumberTitle,
            Message = MessagesText.WithoutNumberMessage,
            Content = MessagesUi.MemberList(preview.WithoutNumber),
            PrimaryText = CommonText.Close,
            SecondaryText = null,
            Width = 560,
        });

    // Choosing members.

    private async void OnPickClick(object sender, RoutedEventArgs e) => await PickAsync(null).ConfigureAwait(true);

    private async Task PickAsync(string? firstSearch)
    {
        var language = Context.Language;
        var chosen = new Dictionary<Guid, SmsMemberDto>(picked);
        var search = new SearchBox { MaxLength = 60 };
        ThemeAssist.SetPlaceholder(search, MessagesText.PickHint.For(language));
        var count = FinanceUi.Caption("");
        count.Margin = new Thickness(0, 8, 0, 6);
        var list = new StackPanel();
        var searching = 0;

        void ShowCount() => count.Text = BidiText.FixNumbers(MessagesText.ChosenMembers.Format(language, NumberText.Format(chosen.Count)), language);

        void Draw(IEnumerable<SmsMemberDto> members)
        {
            list.Children.Clear();
            foreach (var member in members)
            {
                var number = member.Number is null ? MessageErrors.BadMobile.For(language) : PhoneText.Format(member.Number);
                var details = FinanceUi.Caption(member.MemberNoText + "  ·  " + number, member.Number is null ? "Brush.Warning" : null);
                details.FlowDirection = member.Number is null && language == AppLanguage.Arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
                details.HorizontalAlignment = HorizontalAlignment.Left;
                var name = DocumentsUi.Strong(member.FullName, 14);
                name.HorizontalAlignment = HorizontalAlignment.Left;
                var check = new CheckBox { Content = new StackPanel { Children = { name, details } }, IsChecked = chosen.ContainsKey(member.Id), MinHeight = 50 };
                check.Checked += (_, _) =>
                {
                    chosen[member.Id] = member;
                    ShowCount();
                };
                check.Unchecked += (_, _) =>
                {
                    chosen.Remove(member.Id);
                    ShowCount();
                };
                list.Children.Add(check);
            }
        }

        async Task FindAsync()
        {
            var mine = ++searching;
            if (string.IsNullOrWhiteSpace(search.Text))
            {
                Draw([.. chosen.Values]);
                return;
            }

            try
            {
                var found = await Context.Api.SearchSmsMembersAsync(search.Text.Trim()).ConfigureAwait(true);
                if (mine == searching)
                {
                    Draw(found);
                }
            }
#pragma warning disable CA1031 // Any failure is shown as a toast; the dialog stays.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                Context.Ui.Toast(MessageErrors.Describe(ex, language), ToastKind.Error);
            }
        }

        search.SearchChanged += async (_, _) => await FindAsync().ConfigureAwait(true);
        search.Text = firstSearch ?? "";
        ShowCount();
        await FindAsync().ConfigureAwait(true);
        var scroller = new ScrollViewer { Content = list, Height = 250, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
        var content = new StackPanel { Children = { search, count, scroller } };
        var done = await Context.Ui.ShowDialogAsync(new DialogRequest { Title = MessagesText.ChooseMembers, Content = content, PrimaryText = CommonText.Ok, Width = 560 }).ConfigureAwait(true);
        if (done)
        {
            picked.Clear();
            foreach (var member in chosen.Values)
            {
                picked[member.Id] = member;
            }

            ShowInputs();
            Changed();
        }
    }

    // Send and the file of numbers.

    private async void OnSendClick(object sender, RoutedEventArgs e) => await SendAsync().ConfigureAwait(true);

    private async Task SendAsync()
    {
        if (preview is not { Problem: null } p || Read() is not { } request)
        {
            return;
        }

        var test = options?.Status.TestMode == true;
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = MessagesText.ConfirmTitle,
            Message = FinanceUi.Both(language => BidiText.FixNumbers(
                test
                    ? MessagesText.ConfirmTest.Format(language, MessagesUi.Count(p.Messages, language))
                    : MessagesText.ConfirmMessage.Format(language, MessagesUi.Count(p.Messages, language), NumberText.Format(p.Parts))
                      + (p.Balance is { } balance && balance < p.Parts ? "\n" + MessagesText.ConfirmLow.Format(language, MessageStatusBar.Balance(balance)) : ""),
                language)),
            Content = p.Samples.Count > 0 ? MessagesUi.Bubble(p.Samples[0].Text) : null,
            PrimaryText = MessagesText.SendButton,
            Width = 540,
            OnPrimary = async () =>
            {
                try
                {
                    var batch = await Context.Api.SendSmsAsync(request).ConfigureAwait(true);
                    requestId = Guid.NewGuid();
                    var language = Context.Language;
                    Context.Ui.Toast(BidiText.FixNumbers(
                        (batch.IsTest ? MessagesText.QueuedTest : MessagesText.Queued).Format(language, MessagesUi.Count(batch.Total, language)), language));
                }
#pragma warning disable CA1031 // Any failure is shown as a toast; the dialog stays, and pressing Send again is the same sending.
                catch (Exception ex)
#pragma warning restore CA1031
                {
                    Context.Ui.Toast(MessageErrors.Describe(ex, Context.Language), ToastKind.Error);
                    return false;
                }

                await RunAsync(() => OnShownAsync(CancellationToken.None)).ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    private async void OnNumbersClick(object sender, RoutedEventArgs e) => await RunAsync(SaveNumbersAsync).ConfigureAwait(true);

    private async Task SaveNumbersAsync()
    {
        if (Context.IsSample)
        {
            return; // no file dialogs in the smoke screenshots
        }

        // The text plays no part here: the audience is enough.
        var language = Context.Language;
        int? value = Audience switch
        {
            SmsAudience.EndingSoon => FormChecks.WholeNumber(DaysBox.Text, 0, 3650).Value ?? DefaultDays,
            SmsAudience.Ended => FormChecks.WholeNumber(DaysBox.Text, 1, 3650).Value,
            SmsAudience.Plan => FinanceUi.SelectedId(PlanBox),
            _ => null,
        };
        var numbers = await Context.Api.GetSmsNumbersAsync(new SmsSendRequest(Audience, value, Audience == SmsAudience.Picked ? [.. picked.Keys] : null)).ConfigureAwait(true);
        if (numbers.Rows.Count == 0)
        {
            Context.Ui.Toast(MessageErrors.NoRecipients, ToastKind.Warning);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Filter = ReportsText.CsvFilter.For(language) + "|*.csv",
            FileName = "numbers-" + FinanceUi.Today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + ".csv",
            DefaultExt = ".csv",
            AddExtension = true,
            OverwritePrompt = true,
        };
        var window = Window.GetWindow(this);
        if ((window is null ? dialog.ShowDialog() : dialog.ShowDialog(window)) != true)
        {
            return;
        }

        var lines = numbers.Rows.Select(r => CsvExport.Line([r.Number, r.Name]))
            .Prepend(CsvExport.Line([MessagesText.ColumnNumber.For(language), MessagesText.ColumnName.For(language)]));
        try
        {
            await File.WriteAllBytesAsync(dialog.FileName, CsvExport.ToBytes(string.Join("\r\n", lines) + "\r\n")).ConfigureAwait(true);
            Context.Ui.Toast(MessagesText.NumbersSaved.Format(language, NumberText.Format(numbers.Rows.Count)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Context.Ui.Toast(ReportsText.ExportFailed.Format(language, ex.Message), ToastKind.Error);
        }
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
