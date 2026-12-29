using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

/// <summary>What the print preview asks for: the document's language and the logo in the header.</summary>
internal readonly record struct PrintChoice(DocumentLanguage Language, bool Logo);

/// <summary>
/// The print preview of a document (H3): the real A4 pages (header with the logo, numbered sections, the signature
/// boxes, the footer with "Page 1 of 3"), the language (Arabic right to left, English left to right), the logo on or off,
/// and the page's own choices (<see cref="Extra"/>, e.g. whom a template is filled for). Print (the printer the admin
/// picks), Save as PDF (Windows' "Microsoft Print to PDF") and Save as HTML (the archive copy).
/// </summary>
internal sealed class DocumentPrintPreview
{
    private readonly FrameworkElement owner;
    private readonly PageContext context;
    private readonly Func<PrintChoice, Task<DocumentPrintDto>> load;
    private readonly Func<PrintChoice, Task<byte[]>> exportHtml;
    private readonly StackPanel pages = new();
    private readonly TextBlock countText;
    private readonly IReadOnlyList<RadioButton> languageButtons;
    private readonly Border languageSegment;
    private readonly CheckBox logo;
    private DocumentPrintDto? current;
    private int version;

    public DocumentPrintPreview(
        FrameworkElement owner,
        PageContext context,
        DocumentLanguage language,
        Func<PrintChoice, Task<DocumentPrintDto>> load,
        Func<PrintChoice, Task<byte[]>> exportHtml)
    {
        this.owner = owner;
        this.context = context;
        this.load = load;
        this.exportHtml = exportHtml;
        (languageSegment, languageButtons) = DocumentsUi.Segment(
            "PrintLanguage-" + Guid.NewGuid().ToString("N"), language == DocumentLanguage.Ar ? 0 : 1, PrintText.InArabic, PrintText.InEnglish);
        foreach (var button in languageButtons)
        {
            button.Checked += async (_, _) => await RefreshAsync().ConfigureAwait(true);
        }

        logo = Forms.Check(PrintText.WithLogo, true);
        logo.VerticalAlignment = VerticalAlignment.Center;
        logo.Checked += async (_, _) => await RefreshAsync().ConfigureAwait(true);
        logo.Unchecked += async (_, _) => await RefreshAsync().ConfigureAwait(true);
        countText = DocumentsUi.Caption("");
    }

    /// <summary>The page's own choices, shown in the options row (call <see cref="RefreshAsync"/> when they change).</summary>
    public UIElement? Extra { get; init; }

    /// <summary>False: the document has one language only, there is nothing to choose.</summary>
    public bool HasLanguages { get; init; } = true;

    /// <summary>A note above the pages (e.g. "Prints the saved version 3").</summary>
    public string? Note { get; init; }

    public DocumentLanguage Language => languageButtons[0].IsChecked == true ? DocumentLanguage.Ar : DocumentLanguage.En;

    private PrintChoice Choice => new(Language, logo.IsChecked == true);

    /// <summary>Loads the print model again and draws the pages.</summary>
    public async Task RefreshAsync()
    {
        var mine = ++version;
        DocumentPrintDto print;
        try
        {
            print = await load(Choice).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Any failure is shown as a toast; the preview stays.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            context.Ui.Toast(DocumentErrors.Describe(ex, context.Language), ToastKind.Error);
            return;
        }

        if (mine != version)
        {
            return;
        }

        current = print;
        Draw();
    }

    /// <summary>Opens the preview (the pages are drawn first). Returns when it is closed.</summary>
    public async Task ShowAsync(LocalText title)
    {
        await RefreshAsync().ConfigureAwait(true);
        var language = context.Language;

        var pdf = new Button { Content = PrintText.SavePdf.For(language), Margin = new Thickness(0, 0, 10, 8) };
        pdf.SetResourceReference(FrameworkElement.StyleProperty, "Button.Secondary");
        ThemeAssist.SetIcon(pdf, DocumentIcons.Pdf);
        pdf.Click += (_, _) =>
        {
            if (current is { } print)
            {
                DocumentPaper.Print(owner, context, print, asPdf: true);
            }
        };
        var html = new Button { Content = PrintText.SaveHtml.For(language), Margin = new Thickness(0, 0, 0, 8) };
        html.SetResourceReference(FrameworkElement.StyleProperty, "Button.Ghost");
        html.Click += async (_, _) =>
        {
            if (current is { } print)
            {
                var choice = Choice;
                await DocumentPaper.SaveHtmlAsync(owner, context, print, () => exportHtml(choice)).ConfigureAwait(true);
            }
        };

        var options = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
        if (HasLanguages)
        {
            languageSegment.Margin = new Thickness(0, 0, 14, 8);
            options.Children.Add(languageSegment);
        }

        logo.Margin = new Thickness(0, 0, 14, 8);
        options.Children.Add(logo);
        if (Extra is FrameworkElement extra)
        {
            extra.Margin = new Thickness(0, 0, 14, 8);
            options.Children.Add(extra);
        }

        var actions = new WrapPanel();
        actions.Children.Add(pdf);
        actions.Children.Add(html);

        var content = new StackPanel();
        content.Children.Add(options);
        content.Children.Add(actions);
        if (!string.IsNullOrWhiteSpace(Note))
        {
            var note = DocumentsUi.Caption(Note, "Brush.Warning");
            note.Margin = new Thickness(0, 0, 0, 8);
            content.Children.Add(note);
        }

        content.Children.Add(countText);
        pages.Margin = new Thickness(0, 10, 0, 0);
        content.Children.Add(pages);

        await context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = title,
            Message = PrintText.PreviewMessage,
            Content = content,
            PrimaryText = PrintText.Print,
            SecondaryText = CommonText.Close,
            Width = 900,
            OnPrimary = () => Task.FromResult(current is { } print && DocumentPaper.Print(owner, context, print, asPdf: false)),
        }).ConfigureAwait(true);
    }

    private void Draw()
    {
        pages.Children.Clear();
        if (current is not { } print)
        {
            return;
        }

        var (images, count) = DocumentPaper.RenderPages(print, PaperStyle.From(owner));
        countText.Text = PrintText.PageCount.Format(context.Language, AdminText.Counted(count, PrintText.PageOne, PrintText.PageTwo, PrintText.PagesFew, PrintText.PagesMany, context.Language));
        foreach (var image in images)
        {
            var frame = new Border
            {
                Child = new Image { Source = image, Stretch = Stretch.Uniform },
                MaxWidth = DocumentPaper.A4.Width + 2,
                HorizontalAlignment = HorizontalAlignment.Center,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 14),
                Background = Brushes.White,
            };
            frame.SetResourceReference(Border.BorderBrushProperty, "Brush.Border");
            pages.Children.Add(frame);
        }
    }
}

/// <summary>The document settings (H3): the gym's details for the documents' header and placeholders, and the contracts' notice days.</summary>
internal static class DocumentSettingsDialog
{
    /// <summary>Opens the form; true when saved.</summary>
    public static async Task<bool> ShowAsync(FrameworkElement owner, PageContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        DocumentSettingsDto settings;
        try
        {
            settings = await context.Api.GetDocumentSettingsAsync().ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Shown as a toast.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            context.Ui.Toast(DocumentErrors.Describe(ex, context.Language), ToastKind.Error);
            return false;
        }

        var language = context.Language;
        var gym = Forms.Text(TemplatesText.SettingGymName, settings.GymName, maxLength: GymSettings.GymNameMaxLength);
        var legal = Forms.Text(TemplatesText.SettingLegalName, settings.LegalName, hint: TemplatesText.SettingLegalNameHint, maxLength: GymSettings.LegalNameMaxLength);
        var address = Forms.Text(TemplatesText.SettingAddress, settings.Address, maxLength: GymSettings.AddressMaxLength);
        var phone = Forms.Text(TemplatesText.SettingPhone, settings.Phone, leftToRight: true, maxLength: GymSettings.PhoneMaxLength);
        var manager = Forms.Text(TemplatesText.SettingManager, settings.ManagerName, hint: TemplatesText.SettingManagerHint, maxLength: GymSettings.ManagerNameMaxLength);
        var registration = Forms.Text(TemplatesText.SettingRegistration, settings.RegistrationNo, leftToRight: true, hint: TemplatesText.Optional, maxLength: GymSettings.RegistrationNoMaxLength);
        var notice = Forms.Text(
            TemplatesText.SettingNoticeDays,
            (settings.ContractNoticeDays ?? ContractRules.DefaultNoticeDays).ToString(System.Globalization.CultureInfo.InvariantCulture),
            leftToRight: true,
            hint: TemplatesText.SettingNoticeDaysHint,
            maxLength: 3);
        var content = Forms.Stack(
            Forms.Columns(gym.Field, legal.Field),
            address.Field,
            Forms.Columns(phone.Field, registration.Field),
            Forms.Columns(manager.Field, notice.Field));

        return await context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = TemplatesText.SettingsTitle,
            Message = TemplatesText.SettingsMessage,
            Content = content,
            PrimaryText = CommonText.Save,
            Width = 700,
            OnPrimary = async () =>
            {
                var (days, error) = DocumentSettingsForm.NoticeDays(notice.Box.Text);
                notice.Field.Error = error?.For(language);
                gym.Field.Error = string.IsNullOrWhiteSpace(gym.Box.Text) ? AdminText.Required.For(language) : null;
                if (days is not { } noticeDays || gym.Field.Error is not null)
                {
                    return false;
                }

                try
                {
                    await context.Api.UpdateDocumentSettingsAsync(DocumentSettingsForm.Build(
                        gym.Box.Text, legal.Box.Text, address.Box.Text, phone.Box.Text, manager.Box.Text, registration.Box.Text, noticeDays)).ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    context.Ui.Toast(DocumentErrors.Describe(ex, language), ToastKind.Error);
                    return false;
                }

                context.Ui.Toast(TemplatesText.SettingsSaved);
                return true;
            },
        }).ConfigureAwait(true);
    }
}
