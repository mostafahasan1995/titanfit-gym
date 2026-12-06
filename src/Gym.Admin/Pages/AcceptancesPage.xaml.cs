using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

/// <summary>
/// Documents &amp; contracts > Acceptances (H3, docs/PLAN.md "Documents and contracts (H3)"): who accepted which version
/// of which template (members and staff), the filters, the selected one with its signature and its print, and a staff
/// acknowledgement recorded from Admin. Recorded, never required.
/// </summary>
public partial class AcceptancesPage : PageView
{
    private IReadOnlyList<DocumentAcceptanceDto> acceptances = [];
    private IReadOnlyList<DocumentTemplateDto> templates = [];
    private Guid? selectedId;
    private int? templateFilter;
    private bool ready;

    public AcceptancesPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
        ready = true;
    }

    private DocumentAcceptanceDto? Selected => acceptances.FirstOrDefault(a => a.Id == selectedId);

    private AcceptanceAudience Who => MembersTab.IsChecked == true ? AcceptanceAudience.Members : StaffTab.IsChecked == true ? AcceptanceAudience.Staff : AcceptanceAudience.All;

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        templates = await Context.Api.GetDocumentTemplatesAsync(cancellationToken).ConfigureAwait(true);
        acceptances = await Context.Api.GetAcceptancesAsync(ct: cancellationToken).ConfigureAwait(true);
        Render();
        await ShowSignatureAsync().ConfigureAwait(true);
    }

    public override void OnLanguageChanged() => Render();

    // Smoke screenshots

    /// <summary>Smoke screenshots: the list for members / staff, optionally older versions only, the first selected.</summary>
    internal async Task ShowForSmokeAsync(AcceptanceAudience who, bool olderOnly)
    {
        ready = false;
        AllTab.IsChecked = who == AcceptanceAudience.All;
        MembersTab.IsChecked = who == AcceptanceAudience.Members;
        StaffTab.IsChecked = who == AcceptanceAudience.Staff;
        OlderOnly.IsChecked = olderOnly;
        templateFilter = null;
        selectedId = null;
        ready = true;
        await OnShownAsync(CancellationToken.None).ConfigureAwait(true);
    }

    /// <summary>Smoke screenshots: recording a staff acknowledgement, with a signature drawn.</summary>
    internal async Task RecordForSmokeAsync()
    {
        await ShowForSmokeAsync(AcceptanceAudience.Staff, olderOnly: false).ConfigureAwait(true);
        _ = AcceptanceDialogs.RecordStaffAsync(this, Context, null, drawForSmoke: true);
    }

    /// <summary>Smoke screenshots: the A4 preview of a member's acceptance with his signature.</summary>
    internal async Task PrintForSmokeAsync()
    {
        await ShowForSmokeAsync(AcceptanceAudience.Members, olderOnly: false).ConfigureAwait(true);
        if (acceptances.FirstOrDefault(a => a.HasSignature && a.MemberId is not null) is { } signed)
        {
            selectedId = signed.Id;
            Render();
        }

        _ = PrintAsync();
    }

    // Drawing

    private void Render()
    {
        var language = Context.Language;
        ready = false;
        var choices = new List<Choice> { new(null, AcceptancesText.AllDocuments.For(language)) };
        choices.AddRange(templates.Where(t => !t.IsContract).OrderBy(t => t.SortOrder).Select(t => new Choice(t.Id, DocumentPreview.Name(t, language))));
        TemplateFilter.ItemsSource = choices;
        TemplateFilter.SelectedItem = choices.FirstOrDefault(c => Equals(c.Value, templateFilter)) ?? choices[0];
        ready = true;

        var list = AcceptanceList.Filter(acceptances, Who, templateFilter, OlderOnly.IsChecked == true, Search.Text);
        var rows = list.Select(a => Row(a, language)).ToList();
        AcceptanceGrid.ItemsSource = rows;
        if (selectedId is null || rows.All(r => r.Acceptance.Id != selectedId))
        {
            selectedId = rows.FirstOrDefault()?.Acceptance.Id;
        }

        AcceptanceGrid.SelectedItem = rows.FirstOrDefault(r => r.Acceptance.Id == selectedId);
        SummaryText.Text = AcceptanceList.Summary(list, language) + " · " + AcceptancesText.NeverRequired.For(language);
        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Title = AcceptancesText.EmptyTitle.For(language);
        EmptyText.Text = AcceptancesText.EmptyText.For(language);
        RecordButton.IsEnabled = DocumentsUi.CanEditDocuments(Context);
        RenderDetail();
    }

    private static AcceptanceRow Row(DocumentAcceptanceDto a, AppLanguage language) => new(
        a,
        AcceptanceList.Person(a) ?? "",
        AcceptanceList.Kind(a).For(language),
        AcceptanceList.Document(a, language),
        AcceptanceList.Version(a.Version, language),
        a.IsCurrentVersion ? "" : AcceptancesText.OlderVersion.For(language),
        DateText.DateAndTime(a.AcceptedAt, language),
        AcceptanceList.ContextName(a.Context).For(language) + (string.IsNullOrWhiteSpace(a.Station) ? "" : " · " + a.Station),
        a.HasSignature ? Visibility.Visible : Visibility.Collapsed);

    private void RenderDetail()
    {
        var language = Context.Language;
        DetailPanel.Children.Clear();
        if (Selected is not { } a)
        {
            DetailView.Visibility = Visibility.Collapsed;
            NoSelection.Visibility = Visibility.Visible;
            NoSelection.Title = AcceptancesText.PickTitle.For(language);
            NoSelection.Text = AcceptancesText.PickText.For(language);
            return;
        }

        DetailView.Visibility = Visibility.Visible;
        NoSelection.Visibility = Visibility.Collapsed;
        var name = DocumentsUi.Strong(AcceptanceList.Person(a) ?? "", 18);
        DetailPanel.Children.Add(name);
        DetailPanel.Children.Add(DocumentsUi.Caption(AcceptanceList.Kind(a).For(language)));

        var document = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        var title = DocumentsUi.Strong(AcceptanceList.Document(a, language), 15);
        title.Margin = new Thickness(0, 0, 8, 4);
        document.Children.Add(title);
        document.Children.Add(new StatusPill
        {
            Tone = a.IsCurrentVersion ? PillTone.Good : PillTone.Warning,
            Text = (a.IsCurrentVersion ? AcceptancesText.CurrentVersion : AcceptancesText.OlderVersion).For(language) + " · " + AcceptanceList.Version(a.Version, language),
            Margin = new Thickness(0, 0, 0, 4),
        });
        DetailPanel.Children.Add(document);
        if (!a.IsCurrentVersion)
        {
            var hint = DocumentsUi.Caption(AcceptancesText.OlderHint.For(language), "Brush.Warning");
            hint.Margin = new Thickness(0, 4, 0, 0);
            DetailPanel.Children.Add(hint);
        }

        var facts = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
        void Fact(LocalText label, string value)
        {
            var line = DocumentsUi.Caption(label.For(language) + ": " + value);
            line.FontSize = 13.5;
            line.Margin = new Thickness(0, 3, 0, 3);
            facts.Children.Add(line);
        }

        Fact(AcceptancesText.FactWhen, DateText.DateAndTime(a.AcceptedAt, language));
        Fact(AcceptancesText.FactHow, AcceptanceList.ContextName(a.Context).For(language));
        Fact(AcceptancesText.FactLanguage, (a.Language == DocumentLanguage.Ar ? ContractsText.InArabic : ContractsText.InEnglish).For(language));
        if (!string.IsNullOrWhiteSpace(a.Station))
        {
            Fact(AcceptancesText.FactStation, a.Station);
        }

        if (!string.IsNullOrWhiteSpace(a.RecordedBy))
        {
            Fact(AcceptancesText.FactBy, a.RecordedBy);
        }

        if (!string.IsNullOrWhiteSpace(a.Note))
        {
            Fact(ContractsText.FactNote, a.Note);
        }

        DetailPanel.Children.Add(facts);
        var signature = DocumentsUi.Strong(AcceptancesText.Signature.For(language));
        signature.Margin = new Thickness(0, 12, 0, 6);
        DetailPanel.Children.Add(signature);
        if (!a.HasSignature)
        {
            DetailPanel.Children.Add(DocumentsUi.Caption(AcceptancesText.NoSignature.For(language)));
        }
        else
        {
            var paper = new Border { Width = 220, Height = 90, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(8), Tag = "signature", HorizontalAlignment = HorizontalAlignment.Left };
            paper.SetResourceReference(Border.BackgroundProperty, "Brush.Paper");
            paper.SetResourceReference(Border.BorderBrushProperty, "Brush.Border");
            DetailPanel.Children.Add(paper);
        }
    }

    private async Task ShowSignatureAsync()
    {
        if (Selected is not { HasSignature: true } a || DetailPanel.Children.OfType<Border>().FirstOrDefault(b => Equals(b.Tag, "signature")) is not { } paper)
        {
            return;
        }

        try
        {
            var png = await Context.Api.GetAcceptanceSignatureAsync(a.Id).ConfigureAwait(true);
            if (Selected?.Id == a.Id && Images.FromBytes(png) is { } image)
            {
                paper.Child = new Image { Source = image, Stretch = Stretch.Uniform };
            }
        }
        catch (GymApiException)
        {
            // The image stays empty; the list says there is one.
        }
    }

    // Actions

    private async Task PrintAsync()
    {
        if (Selected is not { } a)
        {
            return;
        }

        var preview = new DocumentPrintPreview(
            this,
            Context,
            a.Language,
            choice => Context.Api.PrintDocumentAsync(a.TemplateId, new DocumentPrintOptions(choice.Language, AcceptanceId: a.Id, Logo: choice.Logo)),
            choice => Context.Api.ExportDocumentAsync(a.TemplateId, DocumentExportFormat.Html, new DocumentPrintOptions(choice.Language, AcceptanceId: a.Id, Logo: choice.Logo)));
        await preview.ShowAsync(FinanceUi.Both(l => PrintText.PrintTitle.Format(l, AcceptanceList.Document(a, l) + " · " + (AcceptanceList.Person(a) ?? "")))).ConfigureAwait(true);
    }

    // Events

    private async void OnFilterChanged(object sender, RoutedEventArgs e)
    {
        if (!ready)
        {
            return;
        }

        selectedId = null;
        Render();
        await ShowSignatureAsync().ConfigureAwait(true);
    }

    private async void OnTemplateFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ready)
        {
            return;
        }

        templateFilter = TemplateFilter.SelectedItem is Choice { Value: int id } ? id : null;
        selectedId = null;
        Render();
        await ShowSignatureAsync().ConfigureAwait(true);
    }

    private async void OnSearchChanged(object? sender, EventArgs e)
    {
        if (!ready)
        {
            return;
        }

        Render();
        await ShowSignatureAsync().ConfigureAwait(true);
    }

    private async void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ready || AcceptanceGrid.SelectedItem is not AcceptanceRow row || row.Acceptance.Id == selectedId)
        {
            return;
        }

        selectedId = row.Acceptance.Id;
        RenderDetail();
        await ShowSignatureAsync().ConfigureAwait(true);
    }

    private async void OnRecordClick(object sender, RoutedEventArgs e)
    {
        if (await AcceptanceDialogs.RecordStaffAsync(this, Context, null, drawForSmoke: false).ConfigureAwait(true))
        {
            await OnShownAsync(CancellationToken.None).ConfigureAwait(true);
        }
    }

    private async void OnPrintClick(object sender, RoutedEventArgs e) => await PrintAsync().ConfigureAwait(true);

    /// <summary>An acceptance in the list.</summary>
    public sealed record AcceptanceRow(
        DocumentAcceptanceDto Acceptance,
        string Person,
        string Kind,
        string Document,
        string Version,
        string Older,
        string When,
        string Context,
        Visibility SignatureVisibility);
}

/// <summary>Recording a staff member's acknowledgement of the company policy or the privacy policy from Admin (H3).</summary>
internal static class AcceptanceDialogs
{
    /// <summary>The form: staff member, template (its current version), language, an optional signature and a note. True when recorded.</summary>
    public static async Task<bool> RecordStaffAsync(FrameworkElement owner, PageContext context, int? staffId, bool drawForSmoke)
    {
        var language = context.Language;
        IReadOnlyList<DocumentTemplateDto> templates;
        IReadOnlyList<StaffDto> staff;
        try
        {
            templates = AcceptanceList.StaffTemplates(await context.Api.GetDocumentTemplatesAsync().ConfigureAwait(true));
            staff = await context.Api.GetStaffAsync(includeInactive: false).ConfigureAwait(true);
        }
        catch (GymApiException ex)
        {
            context.Ui.Toast(DocumentErrors.Describe(ex, language), ToastKind.Error);
            return false;
        }

        var people = staff.Where(s => !s.IsDeleted).OrderBy(s => s.FullName, StringComparer.CurrentCulture).Select(s => new Choice(s.Id, s.FullName)).ToList();
        if (people.Count == 0 || templates.Count == 0)
        {
            context.Ui.Toast(ContractsText.NoStaff, ToastKind.Warning);
            return false;
        }

        var who = Forms.Pick(AcceptancesText.FieldStaff, people, staffId ?? people[0].Value);
        var what = Forms.Pick(
            AcceptancesText.FieldDocument,
            templates.Select(t => new Choice(t.Id, DocumentPreview.Name(t, language) + " · " + AcceptanceList.Version(t.CurrentVersion, language))),
            templates[0].Id);
        var lang = Forms.Pick(
            ContractsText.FieldLanguage,
            [new Choice(DocumentLanguage.Ar, ContractsText.InArabic.For(language)), new Choice(DocumentLanguage.En, ContractsText.InEnglish.For(language))],
            DocumentPreview.LanguageOf(language));
        var pad = new SignaturePad(AcceptancesText.SignatureOptional.For(language));
        if (drawForSmoke)
        {
            pad.DrawSampleForSmoke(1);
        }

        var note = Forms.Text(ContractsText.FieldNote, hint: TemplatesText.Optional, maxLength: DocumentAcceptance.NoteMaxLength);
        var content = Forms.Stack(Forms.Columns(who.Field, what.Field), lang.Field, pad, note.Field);
        return await context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = AcceptancesText.RecordTitle,
            Message = AcceptancesText.RecordMessage,
            Content = content,
            PrimaryText = AcceptancesText.Record,
            Width = 680,
            OnPrimary = async () =>
            {
                try
                {
                    await context.Api.RecordAcceptanceAsync(new AcceptDocumentRequest(
                        Forms.Selected<int>(what.Box),
                        StaffId: Forms.Selected<int>(who.Box),
                        Language: Forms.Selected<DocumentLanguage>(lang.Box),
                        Context: AcceptanceContext.Other,
                        Signature: pad.ToPng(),
                        Note: FormChecks.Optional(note.Box.Text),
                        Station: context.StationName)).ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    context.Ui.Toast(DocumentErrors.Describe(ex, language), ToastKind.Error);
                    return false;
                }

                context.Ui.Toast(AcceptancesText.Recorded);
                return true;
            },
        }).ConfigureAwait(true);
    }
}
