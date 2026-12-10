using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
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
/// Documents &amp; contracts > Templates (H3, docs/PLAN.md "Documents and contracts (H3)"): edit the four ready templates
/// per language (sections, bold, bullets, placeholders) with a live preview, save as a new version, the version
/// history (view, restore one, restore the ready text), the document settings and the A4 print / PDF.
/// </summary>
public partial class TemplatesPage : PageView
{
    private readonly DispatcherTimer previewSoon = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private IReadOnlyList<DocumentTemplateDto> templates = [];
    private IReadOnlyList<PlaceholderInfo> placeholders = DocumentPlaceholders.All;
    private IReadOnlyList<DocumentVersionDto> versions = [];
    private DocumentSettingsDto settings = new(GymSettings.DefaultGymName);
    private DocumentTemplateDetailDto? detail;
    private int? selectedId;
    private DocumentLanguage language;
    private string nameEn = "";
    private string nameAr = "";
    private bool filling;

    public TemplatesPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
        language = DocumentPreview.LanguageOf(context.Language);
        ArabicTab.IsChecked = language == DocumentLanguage.Ar;
        EnglishTab.IsChecked = language == DocumentLanguage.En;
        Editor.TextLanguage = language;
        Editor.TextEdited += (_, _) => OnEdited(soon: true);
        previewSoon.Tick += (_, _) =>
        {
            previewSoon.Stop();
            RenderPreview();
        };
        Unloaded += (_, _) => previewSoon.Stop();
    }

    private DocumentTemplateDto? Selected => templates.FirstOrDefault(t => t.Id == selectedId);

    private bool CanEdit => DocumentsUi.CanEditDocuments(Context);

    /// <summary>True when the text or the names differ from the saved version.</summary>
    private bool IsDirty =>
        detail is { } d
        && (!TemplateEditing.Same(Editor.SectionsAr, d.SectionsAr) || !TemplateEditing.Same(Editor.SectionsEn, d.SectionsEn)
            || nameEn.Trim() != d.Template.NameEn || nameAr.Trim() != d.Template.NameAr);

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        templates = await Context.Api.GetDocumentTemplatesAsync(cancellationToken).ConfigureAwait(true);
        placeholders = await Context.Api.GetDocumentPlaceholdersAsync(cancellationToken).ConfigureAwait(true);
        settings = await Context.Api.GetDocumentSettingsAsync(cancellationToken).ConfigureAwait(true);
        if (selectedId is null || templates.All(t => t.Id != selectedId))
        {
            selectedId = templates.FirstOrDefault()?.Id;
        }

        RenderStrip();
        if (!IsDirty)
        {
            await LoadTemplateAsync(cancellationToken).ConfigureAwait(true);
        }
        else
        {
            RenderAll();
        }
    }

    public override void OnLanguageChanged()
    {
        RenderStrip();
        RenderAll();
    }

    // Smoke screenshots

    /// <summary>Smoke screenshots: a template in a language, in the editor (optionally with the value chips) or its history.</summary>
    internal async Task ShowForSmokeAsync(string code, DocumentLanguage inLanguage, bool history = false, bool chips = false)
    {
        await SelectForSmokeAsync(code).ConfigureAwait(true);
        language = inLanguage;
        ArabicTab.IsChecked = inLanguage == DocumentLanguage.Ar;
        EnglishTab.IsChecked = inLanguage == DocumentLanguage.En;
        Editor.TextLanguage = inLanguage;
        (history ? HistoryTab : EditTab).IsChecked = true;
        ShowView();
        Editor.PlaceholdersOpen = chips;
        RenderAll();
    }

    /// <summary>
    /// Smoke screenshots: the membership terms being edited, not saved yet: a new bold line, a bullet and an unknown
    /// value (the amber note), the preview with the change.
    /// </summary>
    internal async Task EditForSmokeAsync()
    {
        await ShowForSmokeAsync(DocumentCodes.MemberTerms, DocumentPreview.LanguageOf(Context.Language)).ConfigureAwait(true);
        var ar = language == DocumentLanguage.Ar;
        var sections = Editor.Sections(language);
        var index = Math.Min(1, sections.Count - 1);
        var body = sections[index].Body + "\n" + (ar
            ? "يجب إحضار منشفة شخصية إلى الصالة.\n- تُقفل الخزائن عند الساعة 11 ليلًا.\nعيد ميلاد المشترك: {{member.birthday}}"
            : "Bring your own towel to the gym floor.\n- Lockers are emptied at 11 pm.\nMember's birthday: {{member.birthday}}");
        Editor.SetBodyForSmoke(index, body);
        Editor.SelectInBody(index, ar ? "يجب إحضار منشفة شخصية" : "Bring your own towel");
        Editor.BoldForSmoke();
        OnEdited(soon: false);
    }

    /// <summary>Smoke screenshots: the save dialog (version note) of the edit above.</summary>
    internal async Task SaveForSmokeAsync()
    {
        await EditForSmokeAsync().ConfigureAwait(true);
        _ = SaveAsync();
    }

    /// <summary>Smoke screenshots: an older version (the membership terms' version 2) on paper, with "Restore this version".</summary>
    internal async Task VersionForSmokeAsync()
    {
        await ShowForSmokeAsync(DocumentCodes.MemberTerms, DocumentPreview.LanguageOf(Context.Language), history: true).ConfigureAwait(true);
        if (versions.FirstOrDefault(v => v.Number == 2) is { } older)
        {
            _ = ViewVersionAsync(older);
        }
    }

    /// <summary>Smoke screenshots: the confirmation of "Restore default" (the company policy, edited once).</summary>
    internal async Task RestoreDefaultForSmokeAsync()
    {
        await ShowForSmokeAsync(DocumentCodes.CompanyPolicy, DocumentPreview.LanguageOf(Context.Language), history: true).ConfigureAwait(true);
        _ = RestoreDefaultAsync();
    }

    /// <summary>Smoke screenshots: the document settings.</summary>
    internal Task SettingsForSmokeAsync()
    {
        _ = DocumentSettingsDialog.ShowAsync(this, Context);
        return Task.CompletedTask;
    }

    /// <summary>Smoke screenshots: the A4 print preview (a template, optionally filled for a staff member, in a language).</summary>
    internal async Task PrintForSmokeAsync(string code, DocumentLanguage inLanguage, bool forStaff)
    {
        await ShowForSmokeAsync(code, inLanguage).ConfigureAwait(true);
        int? staffId = null;
        if (forStaff)
        {
            staffId = (await Context.Api.GetStaffContractsAsync().ConfigureAwait(true)).FirstOrDefault(c => c.Status == ContractStatus.Active)?.StaffId;
        }

        _ = PrintAsync(inLanguage, staffId);
    }

    private async Task SelectForSmokeAsync(string code)
    {
        await OnShownAsync(CancellationToken.None).ConfigureAwait(true);
        if (templates.FirstOrDefault(t => t.Code == code) is { } template)
        {
            selectedId = template.Id;
            RenderStrip();
        }

        await LoadTemplateAsync(CancellationToken.None).ConfigureAwait(true);
    }

    // Loading and drawing

    private async Task LoadTemplateAsync(CancellationToken cancellationToken)
    {
        if (selectedId is not { } id)
        {
            detail = null;
            versions = [];
            RenderAll();
            return;
        }

        detail = await Context.Api.GetDocumentTemplateAsync(id, null, cancellationToken).ConfigureAwait(true);
        versions = await Context.Api.GetDocumentVersionsAsync(id, cancellationToken).ConfigureAwait(true);
        nameEn = detail.Template.NameEn;
        nameAr = detail.Template.NameAr;
        Editor.Load(detail.SectionsAr, detail.SectionsEn, placeholders, DocumentPreview.Groups(detail.Template.Code));
        Editor.IsReadOnly = !CanEdit;
        RenderAll();
    }

    private async Task ReloadAsync()
    {
        try
        {
            templates = await Context.Api.GetDocumentTemplatesAsync().ConfigureAwait(true);
            RenderStrip();
            await LoadTemplateAsync(CancellationToken.None).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Any failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.Toast(DocumentErrors.Describe(ex, Context.Language), ToastKind.Error);
        }
    }

    private void RenderStrip()
    {
        var current = Context.Language;
        TemplateList.ItemsSource = templates
            .Select(t => new TemplateRow(t, DocumentPreview.Name(t, current), DocumentPreview.VersionLine(t, current), t.Id == selectedId))
            .ToList();
    }

    private void RenderAll()
    {
        var current = Context.Language;
        var canEdit = CanEdit;
        LegalNote.Text = current == AppLanguage.Arabic ? detail?.LegalNoteAr ?? DocumentDefaults.LegalNoteAr : detail?.LegalNoteEn ?? DocumentDefaults.LegalNoteEn;
        if (detail is { } d)
        {
            Description.Text = (current == AppLanguage.Arabic ? d.Template.DescriptionAr : d.Template.DescriptionEn) + " · "
                + DocumentPreview.AudienceName(d.Template.Audience).For(current);
        }

        filling = true;
        NameBox.Text = language == DocumentLanguage.En ? nameEn : nameAr;
        NameBox.FlowDirection = language == DocumentLanguage.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft;
        NameBox.IsReadOnly = !canEdit;
        filling = false;
        ReadOnlyNote.Visibility = canEdit ? Visibility.Collapsed : Visibility.Visible;
        SettingsButton.IsEnabled = canEdit;
        RestoreDefaultButton.IsEnabled = canEdit;

        RenderVersions();
        ShowView();
        RenderSaveState();
        RenderPreview();
    }

    private void ShowView()
    {
        var history = HistoryTab.IsChecked == true;
        EditView.Visibility = history ? Visibility.Collapsed : Visibility.Visible;
        HistoryView.Visibility = history ? Visibility.Visible : Visibility.Collapsed;
        SaveButton.Visibility = history || !CanEdit ? Visibility.Collapsed : Visibility.Visible;
        DiscardButton.Visibility = SaveButton.Visibility;
    }

    private void RenderSaveState()
    {
        var dirty = IsDirty;
        SaveButton.IsEnabled = dirty;
        DiscardButton.IsEnabled = dirty;
        SaveState.Visibility = dirty && HistoryTab.IsChecked != true ? Visibility.Visible : Visibility.Collapsed;
        SaveState.Text = detail is { } d
            ? TemplatesText.Unsaved.Format(Context.Language, NumberText.Format(d.Template.CurrentVersion + 1))
            : "";
    }

    private void RenderVersions()
    {
        var current = Context.Language;
        VersionList.ItemsSource = versions.Select(v => new VersionRow(
                v,
                AcceptanceList.Version(v.Number, current),
                TemplatesText.CurrentVersion.For(current),
                v.IsCurrent ? Visibility.Visible : Visibility.Collapsed,
                TemplatesText.DefaultText.For(current),
                v.IsDefault ? Visibility.Visible : Visibility.Collapsed,
                v.Note ?? "",
                string.IsNullOrWhiteSpace(v.Note) ? Visibility.Collapsed : Visibility.Visible,
                TemplatesText.VersionCaption.Format(current, v.CreatedBy ?? TemplatesText.SystemName.For(current), DateText.DateAndTime(v.CreatedAt, current)),
                !v.IsCurrent && CanEdit ? Visibility.Visible : Visibility.Collapsed))
            .ToList();
    }

    private void RenderPreview()
    {
        previewSoon.Stop();
        if (detail is not { } d)
        {
            PreviewHost.Child = null;
            return;
        }

        var dirty = IsDirty;
        var name = language == DocumentLanguage.En ? nameEn : nameAr;
        var print = DocumentPreview.Build(
            d.Template, name, Editor.Sections(language), language, settings, FinanceUi.Today, d.Template.CurrentVersion + (dirty ? 1 : 0), placeholders);
        PreviewHost.Child = DocumentsUi.PaperFrame(DocumentPaper.Paper(print, PaperStyle.From(this)));
        PreviewHint.Text = (dirty ? TemplatesText.PreviewHintUnsaved : TemplatesText.PreviewHint).For(Context.Language);
    }

    private void OnEdited(bool soon)
    {
        RenderSaveState();
        if (soon && !Context.IsSample)
        {
            previewSoon.Stop();
            previewSoon.Start();
        }
        else
        {
            RenderPreview();
        }
    }

    // Actions

    private async Task SaveAsync()
    {
        if (detail is not { } d || !IsDirty)
        {
            return;
        }

        var current = Context.Language;
        var ar = Editor.SectionsAr;
        var en = Editor.SectionsEn;
        if (TemplateEditing.Problem(nameEn, nameAr, ar, en) is { } problem)
        {
            Context.Ui.Toast(problem, ToastKind.Warning);
            return;
        }

        var note = Forms.Text(TemplatesText.VersionNote, maxLength: DocumentTemplateVersion.NoteMaxLength, hint: TemplatesText.VersionNoteHint);
        var next = d.Template.CurrentVersion + 1;
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = FinanceUi.Both(l => TemplatesText.SaveTitle.Format(l, DocumentPreview.Name(d.Template, l))),
            Message = FinanceUi.Both(l => TemplatesText.SaveMessage.Format(l, NumberText.Format(next))),
            Content = Forms.Stack(note.Field),
            PrimaryText = TemplatesText.Save,
            OnPrimary = async () =>
            {
                DocumentTemplateDetailDto saved;
                try
                {
                    saved = await Context.Api.SaveDocumentTemplateAsync(
                        d.Template.Id,
                        new SaveDocumentTemplateRequest(nameEn.Trim(), nameAr.Trim(), ar, en, FormChecks.Optional(note.Box.Text))).ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    Context.Ui.Toast(DocumentErrors.Describe(ex, current), ToastKind.Error);
                    return false;
                }

                Context.Ui.Toast(TemplatesText.Saved.Format(current, NumberText.Format(saved.Version.Number)));
                await ReloadAsync().ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    private async Task RestoreDefaultAsync()
    {
        if (detail is not { } d)
        {
            return;
        }

        var current = Context.Language;
        var ok = await Context.Ui.ConfirmAsync(
            TemplatesText.RestoreDefaultTitle,
            FinanceUi.Both(l => TemplatesText.RestoreDefaultMessage.Format(l, DocumentPreview.Name(d.Template, l))),
            TemplatesText.RestoreDefault).ConfigureAwait(true);
        if (!ok)
        {
            return;
        }

        try
        {
            var restored = await Context.Api.RestoreDefaultDocumentTemplateAsync(d.Template.Id).ConfigureAwait(true);
            Context.Ui.Toast(TemplatesText.DefaultRestored.Format(current, NumberText.Format(restored.Version.Number)));
        }
        catch (GymApiException ex)
        {
            Context.Ui.Toast(DocumentErrors.Describe(ex, current), ToastKind.Error);
        }

        await ReloadAsync().ConfigureAwait(true);
    }

    /// <summary>Saves an older version's text again as the newest version (the history keeps everything).</summary>
    private async Task<bool> RestoreVersionAsync(DocumentVersionDto version, bool confirm)
    {
        if (detail is not { } d)
        {
            return false;
        }

        var current = Context.Language;
        if (confirm && !await Context.Ui.ConfirmAsync(
                TemplatesText.RestoreTitle,
                FinanceUi.Both(l => TemplatesText.RestoreMessage.Format(l, AcceptanceList.Version(version.Number, l))),
                TemplatesText.Restore).ConfigureAwait(true))
        {
            return false;
        }

        try
        {
            var text = await Context.Api.GetDocumentVersionAsync(version.Id).ConfigureAwait(true);
            var saved = await Context.Api.SaveDocumentTemplateAsync(
                d.Template.Id,
                new SaveDocumentTemplateRequest(
                    d.Template.NameEn,
                    d.Template.NameAr,
                    text.SectionsAr,
                    text.SectionsEn,
                    TemplatesText.RestoredNote.Format(current, version.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)))).ConfigureAwait(true);
            Context.Ui.Toast(TemplatesText.Restored.Format(current, NumberText.Format(version.Number), NumberText.Format(saved.Version.Number)));
        }
        catch (GymApiException ex)
        {
            Context.Ui.Toast(DocumentErrors.Describe(ex, current), ToastKind.Error);
            return false;
        }

        await ReloadAsync().ConfigureAwait(true);
        return true;
    }

    /// <summary>An older version on paper (its own language tabs), with "Restore this version" when it is not the current one.</summary>
    private async Task ViewVersionAsync(DocumentVersionDto version)
    {
        if (detail is not { } d)
        {
            return;
        }

        DocumentVersionDetailDto text;
        try
        {
            text = await Context.Api.GetDocumentVersionAsync(version.Id).ConfigureAwait(true);
        }
        catch (GymApiException ex)
        {
            Context.Ui.Toast(DocumentErrors.Describe(ex, Context.Language), ToastKind.Error);
            return;
        }

        var (segment, buttons) = DocumentsUi.Segment("VersionLanguage", language == DocumentLanguage.Ar ? 0 : 1, PrintText.InArabic, PrintText.InEnglish);
        var host = new Border { Margin = new Thickness(0, 12, 0, 0) };
        void Show()
        {
            var lang = buttons[0].IsChecked == true ? DocumentLanguage.Ar : DocumentLanguage.En;
            var print = DocumentPreview.Build(
                d.Template, lang == DocumentLanguage.En ? d.Template.NameEn : d.Template.NameAr, lang == DocumentLanguage.En ? text.SectionsEn : text.SectionsAr,
                lang, settings, FinanceUi.Today, version.Number, placeholders);
            host.Child = DocumentsUi.PaperFrame(DocumentPaper.Paper(print, PaperStyle.From(this)));
        }

        foreach (var button in buttons)
        {
            button.Checked += (_, _) => Show();
        }

        Show();
        var content = new StackPanel();
        content.Children.Add(segment);
        content.Children.Add(host);
        var canRestore = !version.IsCurrent && CanEdit;
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = FinanceUi.Both(l => TemplatesText.VersionTitle.Format(l, DocumentPreview.Name(d.Template, l), AcceptanceList.Version(version.Number, l))),
            Message = FinanceUi.Both(l => TemplatesText.VersionCaption.Format(
                l, version.CreatedBy ?? TemplatesText.SystemName.For(l), DateText.DateAndTime(version.CreatedAt, l))),
            Content = content,
            PrimaryText = canRestore ? TemplatesText.RestoreThis : CommonText.Close,
            SecondaryText = canRestore ? CommonText.Close : null,
            Width = 760,
            OnPrimary = canRestore ? () => RestoreVersionAsync(version, confirm: false) : null,
        }).ConfigureAwait(true);
    }

    private async Task PrintAsync(DocumentLanguage inLanguage, int? staffId = null)
    {
        if (detail is not { } d)
        {
            return;
        }

        var template = d.Template;
        var current = Context.Language;
        var choices = new List<Choice> { new(null, PrintText.FillNobody.For(current)) };
        Guid? memberId = null;
        if (template.Audience is DocumentAudience.Staff or DocumentAudience.Everyone)
        {
            try
            {
                var staff = await Context.Api.GetStaffAsync(includeInactive: false).ConfigureAwait(true);
                choices.AddRange(staff.Where(s => !s.IsDeleted).OrderBy(s => s.FullName, StringComparer.CurrentCulture).Select(s => new Choice(s.Id, s.FullName)));
            }
            catch (GymApiException)
            {
                // Without the staff list the template prints with blank lines.
            }
        }

        var subject = Forms.Pick(PrintText.FillFor, choices, staffId);
        subject.Box.MinWidth = 220;
        var extra = new WrapPanel();
        extra.Children.Add(subject.Field);
        (FormField Field, TextBox Box)? member = null;
        TextBlock? found = null;
        if (template.Audience is DocumentAudience.Members or DocumentAudience.Everyone)
        {
            var search = Forms.Text(PrintText.MemberSearch, leftToRight: false, hint: PrintText.MemberSearchHint, maxLength: 64);
            search.Box.MinWidth = 200;
            search.Field.Margin = new Thickness(14, 0, 0, 0);
            member = search;
            extra.Children.Add(search.Field);
            found = DocumentsUi.Caption("");
            found.Margin = new Thickness(14, 30, 0, 0);
            extra.Children.Add(found);
        }

        var note = IsDirty ? TemplatesText.PrintsSaved.Format(current, NumberText.Format(template.CurrentVersion)) : null;
        var preview = new DocumentPrintPreview(
            this,
            Context,
            inLanguage,
            choice => Context.Api.PrintDocumentAsync(template.Id, Options(choice)),
            choice => Context.Api.ExportDocumentAsync(template.Id, DocumentExportFormat.Html, Options(choice)))
        {
            Extra = extra,
            Note = note,
        };
        subject.Box.SelectionChanged += async (_, _) =>
        {
            if (Forms.Selected<int>(subject.Box) > 0 && member is { } m)
            {
                m.Box.Text = "";
                memberId = null;
            }

            await preview.RefreshAsync().ConfigureAwait(true);
        };
        if (member is { } box)
        {
            box.Box.KeyDown += async (_, e) =>
            {
                if (e.Key != System.Windows.Input.Key.Enter)
                {
                    return;
                }

                e.Handled = true;
                memberId = await FindMemberAsync(box.Box.Text, found).ConfigureAwait(true);
                if (memberId is not null)
                {
                    subject.Box.SelectedIndex = 0;
                }

                await preview.RefreshAsync().ConfigureAwait(true);
            };
        }

        await preview.ShowAsync(FinanceUi.Both(l => PrintText.PrintTitle.Format(l, DocumentPreview.Name(template, l)))).ConfigureAwait(true);

        DocumentPrintOptions Options(PrintChoice choice)
        {
            var staff = Forms.Selected<int>(subject.Box);
            return new DocumentPrintOptions(choice.Language, memberId, staff > 0 ? staff : null, null, null, choice.Logo);
        }
    }

    private async Task<Guid?> FindMemberAsync(string text, TextBlock? found)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            if (found is not null)
            {
                found.Text = "";
            }

            return null;
        }

        try
        {
            var result = await Context.Api.SearchMembersAsync(text.Trim(), pageSize: 1).ConfigureAwait(true);
            var first = result.Items.FirstOrDefault();
            if (found is not null)
            {
                found.Text = first is null ? PrintText.MemberNotFound.For(Context.Language) : first.FullName + " · " + first.MemberNoText;
            }

            return first?.Id;
        }
        catch (GymApiException ex)
        {
            Context.Ui.Toast(DocumentErrors.Describe(ex, Context.Language), ToastKind.Error);
            return null;
        }
    }

    // Events

    private async void OnTemplateChecked(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: TemplateRow row } || row.Template.Id == selectedId)
        {
            return;
        }

        if (IsDirty && !await Context.Ui.ConfirmAsync(TemplatesText.DiscardTitle, TemplatesText.DiscardMessage, TemplatesText.Discard, danger: true).ConfigureAwait(true))
        {
            RenderStrip();
            return;
        }

        selectedId = row.Template.Id;
        try
        {
            await LoadTemplateAsync(CancellationToken.None).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Shown as a toast.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }
    }

    private void OnLanguageChecked(object sender, RoutedEventArgs e)
    {
        if (Editor is null || NameBox is null)
        {
            return; // while the XAML is loading
        }

        language = EnglishTab.IsChecked == true ? DocumentLanguage.En : DocumentLanguage.Ar;
        Editor.TextLanguage = language;
        RenderAll();
    }

    private void OnViewChecked(object sender, RoutedEventArgs e)
    {
        if (EditView is null || SaveState is null)
        {
            return; // while the XAML is loading
        }

        ShowView();
        RenderSaveState();
    }

    private void OnNameChanged(object sender, TextChangedEventArgs e)
    {
        if (filling)
        {
            return;
        }

        if (language == DocumentLanguage.En)
        {
            nameEn = NameBox.Text;
        }
        else
        {
            nameAr = NameBox.Text;
        }

        OnEdited(soon: true);
    }

    private async void OnSaveClick(object sender, RoutedEventArgs e) => await SaveAsync().ConfigureAwait(true);

    private async void OnDiscardClick(object sender, RoutedEventArgs e)
    {
        if (await Context.Ui.ConfirmAsync(TemplatesText.DiscardTitle, TemplatesText.DiscardMessage, TemplatesText.Discard, danger: true).ConfigureAwait(true))
        {
            await ReloadAsync().ConfigureAwait(true);
        }
    }

    private async void OnPrintClick(object sender, RoutedEventArgs e) => await PrintAsync(language).ConfigureAwait(true);

    private async void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        if (await DocumentSettingsDialog.ShowAsync(this, Context).ConfigureAwait(true))
        {
            settings = await Context.Api.GetDocumentSettingsAsync().ConfigureAwait(true);
            RenderPreview();
        }
    }

    private async void OnRestoreDefaultClick(object sender, RoutedEventArgs e) => await RestoreDefaultAsync().ConfigureAwait(true);

    private async void OnViewVersionClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: VersionRow row })
        {
            await ViewVersionAsync(row.Version).ConfigureAwait(true);
        }
    }

    private async void OnRestoreVersionClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: VersionRow row })
        {
            await RestoreVersionAsync(row.Version, confirm: true).ConfigureAwait(true);
        }
    }

    /// <summary>A template in the strip.</summary>
    public sealed record TemplateRow(DocumentTemplateDto Template, string Name, string Version, bool IsSelected);

    /// <summary>A version in the history.</summary>
    public sealed record VersionRow(
        DocumentVersionDto Version,
        string Title,
        string CurrentText,
        Visibility CurrentVisibility,
        string DefaultText,
        Visibility DefaultVisibility,
        string Note,
        Visibility NoteVisibility,
        string Caption,
        Visibility RestoreVisibility);
}
