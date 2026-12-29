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

/// <summary>
/// Message templates (v0.9, docs/PLAN.md "Messages"): the place that takes a new text once Syriatel approved it. Each blank of
/// the text, (1), (2)…, gets what fills it.
/// </summary>
public partial class MessageTemplatesPage : PageView
{
    private IReadOnlyList<SmsTemplateDto> templates = [];
    private int? selectedId;
    private bool rendering;

    public MessageTemplatesPage(PageContext context)
        : base(context) => InitializeComponent();

    private SmsTemplateDto? Selected => templates.FirstOrDefault(t => t.Id == selectedId);

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        templates = await Context.Api.GetSmsTemplatesAsync(cancellationToken).ConfigureAwait(true);
        Render();
    }

    public override void OnLanguageChanged() => Render();

    internal Task ShowForSmokeAsync(int id)
    {
        selectedId = id;
        Render();
        return Task.CompletedTask;
    }

    internal async Task EditForSmokeAsync(int id)
    {
        if (id > 0)
        {
            await ShowForSmokeAsync(id).ConfigureAwait(true);
        }

        _ = EditAsync(id > 0 ? Selected : null);
    }

    internal Task LetterForSmokeAsync()
    {
        _ = LetterAsync();
        return Task.CompletedTask;
    }

    internal Task PrintForSmokeAsync()
    {
        _ = PrintAsync(templates.Where(t => t.State != SmsTemplateState.Stopped).Select(t => t.Id).ToList());
        return Task.CompletedTask;
    }

    private void Render()
    {
        var language = Context.Language;
        rendering = true;
        var rows = templates.Select(t => new MessageTemplateRow(
            t.Id,
            t.Name,
            BidiText.HasRtl(t.Name) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            t.Code ?? MessagesText.NoCode.For(language),
            t.Code is null && language == AppLanguage.Arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            MessagesUi.Name(t.State).For(language),
            MessagesUi.Tone(t.State))).ToList();
        TemplateGrid.ItemsSource = rows;
        selectedId = Selected?.Id ?? (templates.Count > 0 ? templates[0].Id : null);
        TemplateGrid.SelectedItem = rows.FirstOrDefault(r => r.Id == selectedId);
        TemplateGrid.Visibility = rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ListEmpty.Visibility = rows.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
        LetterButton.IsEnabled = rows.Count > 0;
        rendering = false;
        RenderDetail();
    }

    private void RenderDetail()
    {
        var language = Context.Language;
        var template = Selected;
        DetailPanel.Visibility = template is null ? Visibility.Collapsed : Visibility.Visible;
        ActionsPanel.Visibility = DetailPanel.Visibility;
        if (template is null)
        {
            return;
        }

        DetailName.Text = template.Name;
        DetailUsed.Visibility = template.IsUsedByRule ? Visibility.Visible : Visibility.Collapsed;
        MessagesUi.ShowMessage(DetailText, template.Text);
        var example = MessagesUi.Example(template.Text, template.Blanks, language);
        ExampleHost.Children.Clear();
        ExampleHost.Children.Add(MessagesUi.Bubble(example));
        ExampleLength.Text = BidiText.FixNumbers(MessagesUi.Length(example, language), language);
        BlankLines.Children.Clear();
        foreach (var number in SmsText.Blanks(template.Text))
        {
            BlankLines.Children.Add(MessagesUi.Line(
                new LocalText(BlankNumber(number, AppLanguage.English), BlankNumber(number, AppLanguage.Arabic)),
                MessagesUi.BlankName(template.Blanks.FirstOrDefault(b => b.Number == number), number, language)));
        }

        BlankLines.Children.Add(MessagesUi.Line(MessagesText.TemplateCode, template.Code ?? "—", leftToRight: true));
        if (template.StateDate is { } date)
        {
            BlankLines.Children.Add(MessagesUi.Line(MessagesUi.Name(template.State), DateText.ShortDate(date, language)));
        }

        DetailNotes.Text = template.Notes ?? "";
        DetailNotes.Visibility = string.IsNullOrWhiteSpace(template.Notes) ? Visibility.Collapsed : Visibility.Visible;

        // A ready template is only stopped (the automatic messages were made for it); an own one is deleted.
        DeleteButton.Content = (template.Key is null ? CommonText.Delete : MessagesText.Stop).For(language);
        DeleteButton.Visibility = template.Key is not null && template.State == SmsTemplateState.Stopped ? Visibility.Collapsed : Visibility.Visible;
    }

    private static string BlankNumber(int number, AppLanguage language) => BidiText.FixNumbers(MessagesText.BlankNumber.Format(language, number), language);

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!rendering && TemplateGrid.SelectedItem is MessageTemplateRow row)
        {
            selectedId = row.Id;
            RenderDetail();
        }
    }

    private async void OnNewClick(object sender, RoutedEventArgs e) => await EditAsync(null).ConfigureAwait(true);

    private async void OnEditClick(object sender, RoutedEventArgs e) => await EditAsync(Selected).ConfigureAwait(true);

    private async Task EditAsync(SmsTemplateDto? template)
    {
        var language = Context.Language;
        var name = Forms.Text(MessagesText.TemplateName, template?.Name, maxLength: SmsTemplate.NameMaxLength);
        var code = Forms.Text(MessagesText.TemplateCode, template?.Code, leftToRight: true, hint: MessagesText.TemplateCodeHint, maxLength: SmsTemplate.CodeMaxLength);
        var state = Forms.Pick(
            MessagesText.State, Enum.GetValues<SmsTemplateState>().Select(s => new Choice(s, MessagesUi.Name(s).For(language))), template?.State ?? SmsTemplateState.Draft);
        var date = Forms.Date(MessagesText.StateDate, template?.StateDate);
        var text = Forms.MultiLine(MessagesText.TemplateText, template?.Text, SmsText.MaxLength);
        MessagesUi.MessageInput(text.Box);
        text.Field.Hint = BidiText.FixNumbers(MessagesText.TemplateTextHint.For(language), language);
        var notes = Forms.Text(MessagesText.Notes, template?.Notes, maxLength: SmsTemplate.NotesMaxLength);

        var add = new Button { Content = MessagesText.AddBlank.For(language), HorizontalAlignment = HorizontalAlignment.Left };
        add.SetResourceReference(StyleProperty, "Button.Ghost");
        ThemeAssist.SetIcon(add, UiIcons.Plus);
        add.Click += (_, _) =>
        {
            var next = SmsText.Blanks(text.Box.Text).DefaultIfEmpty(0).Max() + 1;
            var at = text.Box.CaretIndex;
            var blank = "(" + next.ToString(CultureInfo.InvariantCulture) + ")";
            text.Box.Text = text.Box.Text.Insert(at, blank);
            text.Box.CaretIndex = at + blank.Length;
            text.Box.Focus();
        };

        // What fills each blank: a line per number found in the text, kept while he types.
        var defs = (template?.Blanks ?? []).ToDictionary(b => b.Number);
        var blanks = new StackPanel();
        var example = new TextBlock();
        var length = FinanceUi.Caption("");

        List<SmsBlankDef> Current() => SmsText.Blanks(text.Box.Text).Select(n => defs.GetValueOrDefault(n) ?? new SmsBlankDef(n, SmsBlank.Typed)).ToList();

        void ShowExample()
        {
            var filled = MessagesUi.Example(text.Box.Text, Current(), language);
            MessagesUi.ShowMessage(example, filled.Length > 0 ? filled : "…");
            length.Text = BidiText.FixNumbers(MessagesUi.Length(filled, language), language);
        }

        void ShowBlanks()
        {
            blanks.Children.Clear();
            var current = Current();
            if (current.Count == 0)
            {
                blanks.Children.Add(Forms.Note(MessagesText.NoBlanks.For(language)));
            }

            foreach (var blank in current)
            {
                var number = blank.Number;
                var source = new ComboBox { ItemsSource = Enum.GetValues<SmsBlank>().Select(b => new Choice(b, MessagesUi.Name(b).For(language))).ToList() };
                source.SelectedItem = source.Items.OfType<Choice>().First(c => Equals(c.Value, blank.Source));
                var label = new TextBox { Text = blank.Label ?? "", MaxLength = 60, Visibility = blank.Source == SmsBlank.Typed ? Visibility.Visible : Visibility.Hidden };
                ThemeAssist.SetPlaceholder(label, MessagesText.BlankLabel.For(language));

                void Keep()
                {
                    var chosen = Forms.Selected<SmsBlank>(source);
                    label.Visibility = chosen == SmsBlank.Typed ? Visibility.Visible : Visibility.Hidden;
                    defs[number] = new SmsBlankDef(number, chosen, chosen == SmsBlank.Typed ? FormChecks.Optional(label.Text) : null);
                    ShowExample();
                }

                source.SelectionChanged += (_, _) => Keep();
                label.TextChanged += (_, _) => Keep();
                var caption = DocumentsUi.Strong("(" + number.ToString(CultureInfo.InvariantCulture) + ")");
                caption.FlowDirection = FlowDirection.LeftToRight;
                caption.VerticalAlignment = VerticalAlignment.Center;
                caption.Width = 40;
                var row = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
                row.Children.Add(caption);
                row.Children.Add(Forms.Columns(source, label));
                blanks.Children.Add(row);
            }
        }

        var shown = SmsText.Blanks(text.Box.Text);
        text.Box.TextChanged += (_, _) =>
        {
            var now = SmsText.Blanks(text.Box.Text);
            if (!now.SequenceEqual(shown))
            {
                shown = now;
                ShowBlanks();
            }

            ShowExample();
        };
        ShowBlanks();
        ShowExample();

        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = template is null ? MessagesText.NewTemplate : MessagesText.EditTemplate,
            Content = Forms.Stack(
                Forms.Columns(name.Field, code.Field),
                text.Field,
                add,
                FinanceUi.Labelled(MessagesText.Blanks, blanks),
                FinanceUi.Labelled(MessagesText.Example, new StackPanel { Children = { MessagesUi.Bubble(example), length } }),
                Forms.Columns(state.Field, date.Field),
                notes.Field),
            PrimaryText = CommonText.Save,
            Width = 720,
            OnPrimary = async () =>
            {
                var (nameText, nameError) = FormChecks.Required(name.Box.Text);
                var (body, bodyError) = FormChecks.Required(text.Box.Text);
                name.Field.Error = nameError?.For(language);
                text.Field.Error = bodyError?.For(language);
                if (nameText is null || body is null)
                {
                    Context.Ui.Toast(MessagesText.TemplateRequired, ToastKind.Warning);
                    return false;
                }

                var request = new SaveSmsTemplateRequest(
                    nameText, FormChecks.Optional(code.Box.Text), body, Current(), Forms.Selected<SmsTemplateState>(state.Box),
                    FormChecks.Optional(notes.Box.Text), FinanceUi.SelectedDay(date.Box));
                try
                {
                    var saved = template is null
                        ? await Context.Api.CreateSmsTemplateAsync(request).ConfigureAwait(true)
                        : await Context.Api.UpdateSmsTemplateAsync(template.Id, request).ConfigureAwait(true);
                    selectedId = saved.Id;
                }
#pragma warning disable CA1031 // Any failure is shown as a toast; the dialog stays with what was typed.
                catch (Exception ex)
#pragma warning restore CA1031
                {
                    Context.Ui.Toast(MessageErrors.Describe(ex, language), ToastKind.Error);
                    return false;
                }

                Context.Ui.Toast(AdminText.Saved);
                await RunAsync(() => OnShownAsync(CancellationToken.None)).ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    private async void OnDeleteClick(object sender, RoutedEventArgs e) => await RunAsync(async () =>
    {
        if (Selected is not { } template)
        {
            return;
        }

        var own = template.Key is null;
        if (await Context.Ui.ConfirmAsync(
            own ? MessagesText.DeleteTitle : MessagesText.StopTitle, own ? MessagesText.DeleteMessage : MessagesText.StopMessage,
            own ? CommonText.Delete : MessagesText.Stop, danger: own).ConfigureAwait(true))
        {
            await Context.Api.DeleteSmsTemplateAsync(template.Id).ConfigureAwait(true);
            await OnShownAsync(CancellationToken.None).ConfigureAwait(true);
        }
    }).ConfigureAwait(true);

    // The letter.

    private async void OnLetterClick(object sender, RoutedEventArgs e) => await RunAsync(LetterAsync).ConfigureAwait(true);

    private async Task LetterAsync()
    {
        var checks = templates.Where(t => t.State != SmsTemplateState.Stopped)
            .Select(t => (t.Id, Box: new CheckBox { Content = t.Name, IsChecked = t.Code is null && t.State != SmsTemplateState.Approved }))
            .ToList();
        if (checks.Count > 0 && checks.All(c => c.Box.IsChecked != true))
        {
            checks.ForEach(c => c.Box.IsChecked = true);
        }

        var content = new StackPanel();
        checks.ForEach(c => content.Children.Add(c.Box));
        var chosen = new List<int>();
        var show = await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = MessagesText.PrintLetter,
            Message = MessagesText.LetterMessage,
            Content = content,
            PrimaryText = MessagesText.LetterShow,
            Width = 520,
            OnPrimary = () =>
            {
                chosen = checks.Where(c => c.Box.IsChecked == true).Select(c => c.Id).ToList();
                if (chosen.Count == 0)
                {
                    Context.Ui.Toast(MessageErrors.NoTemplates, ToastKind.Warning);
                }

                return Task.FromResult(chosen.Count > 0);
            },
        }).ConfigureAwait(true);
        if (show)
        {
            await PrintAsync(chosen).ConfigureAwait(true);
        }
    }

    /// <summary>The document preview of the letter; it is always in Arabic, as it goes to Syriatel.</summary>
    private Task PrintAsync(IReadOnlyList<int> ids)
    {
        async Task<DocumentPrintDto> LoadAsync(PrintChoice choice)
        {
            var letter = await Context.Api.PrintSmsLetterAsync(ids).ConfigureAwait(true);
            return letter with { Header = letter.Header with { ShowLogo = choice.Logo } };
        }

        return new DocumentPrintPreview(
            this, Context, DocumentLanguage.Ar, LoadAsync,
            async choice => DocumentRender.Export(await LoadAsync(choice).ConfigureAwait(true), DocumentExportFormat.Html))
        {
            HasLanguages = false,
        }.ShowAsync(MessagesText.PrintLetter);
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

/// <summary>One line of the list, in the current language.</summary>
internal sealed record MessageTemplateRow(
    int Id, string Name, FlowDirection NameDirection, string Code, FlowDirection CodeDirection, string State, PillTone Tone);
