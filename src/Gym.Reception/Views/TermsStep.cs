using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.Reception.Logic;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;

namespace Gym.Reception.Views;

/// <summary>
/// The membership terms step (H3, docs/PLAN.md "Documents and contracts (H3)"): after a new member is saved, after a
/// renewal when he has not accepted the current version, and from the Members page. The terms of the current version
/// filled in for the member (Arabic or English), an "accepted" tick and an optional signature on the screen; recorded with
/// <see cref="IGymApi.RecordAcceptanceAsync"/> (a Reception PC queues it in its outbox, also offline). Never required:
/// Skip closes it, the member is already saved.
/// </summary>
internal static class TermsDialogs
{
    /// <summary>Shows the step; true when an acceptance was recorded.</summary>
    /// <param name="status">The member's status with the terms when the caller has it (else it is read here).</param>
    /// <param name="sample">Smoke screenshots: ticked and signed with a made-up signature.</param>
    public static async Task<bool> AcceptAsync(
        PageContext context, MemberDto member, AcceptanceContext acceptance, AcceptanceStatusDto? status = null, bool sample = false)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(member);
        IReadOnlyList<DocumentTemplateDto> templates;
        try
        {
            templates = await context.Api.GetDocumentTemplatesAsync().ConfigureAwait(true);
            status ??= TermsStatus.Terms(await context.Api.GetAcceptanceStatusAsync(memberId: member.Id).ConfigureAwait(true));
        }
        catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            ReceptionErrors.Show(context, ex);
            return false;
        }

        if (templates.FirstOrDefault(t => t.Code == DocumentCodes.MemberTerms && t.IsActive) is not { } terms)
        {
            context.Ui.Toast(ReceptionStationText.TermsUnavailable, ToastKind.Warning);
            return false;
        }

        var privacy = templates.FirstOrDefault(t => t.Code == DocumentCodes.PrivacyPolicy && t.IsActive);
        var view = new TermsStepView(context, member, terms, status);
        await view.LoadAsync().ConfigureAwait(true);
        if (sample)
        {
            view.FillSample();
        }

        var recorded = false;
        await context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = ReceptionStationText.TermsTitle,
            Message = acceptance switch
            {
                AcceptanceContext.Registration => ReceptionStationText.TermsStepText,
                AcceptanceContext.Renewal => ReceptionStationText.TermsRenewText,
                _ => ReceptionStationText.TermsOtherText,
            },
            Content = view,
            PrimaryText = ReceptionStationText.RecordAcceptance,
            SecondaryText = acceptance == AcceptanceContext.Other ? CommonText.Close : ReceptionStationText.Skip,
            Width = 760,
            OnPrimary = async () =>
            {
                if (!view.Accepted)
                {
                    view.ShowTickFirst();
                    return false;
                }

                try
                {
                    var language = view.DocumentLanguage;
                    await context.Api.RecordAcceptanceAsync(new AcceptDocumentRequest(
                        terms.Id, MemberId: member.Id, VersionId: terms.CurrentVersionId, Language: language, Context: acceptance,
                        Signature: view.SignaturePng(), Station: context.StationName, Id: Guid.CreateVersion7())).ConfigureAwait(true);
                    if (privacy is not null)
                    {
                        // The privacy policy is accepted with the terms (the tick says both).
                        await context.Api.RecordAcceptanceAsync(new AcceptDocumentRequest(
                            privacy.Id, MemberId: member.Id, VersionId: privacy.CurrentVersionId, Language: language, Context: acceptance,
                            Station: context.StationName, Id: Guid.CreateVersion7())).ConfigureAwait(true);
                    }

                    recorded = true;
                    return true;
                }
                catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
                {
                    ReceptionErrors.Show(context, ex);
                    return false;
                }
            },
        }).ConfigureAwait(true);

        if (recorded)
        {
            context.Ui.Toast(ReceptionStationText.AcceptanceRecorded);
        }

        return recorded;
    }
}

/// <summary>
/// The body of the terms step: the template's name and version with the member's status, Arabic / English and "Print to
/// sign", the filled text on white paper, the "accepted" tick and the signature pad (drawing on it ticks the box).
/// </summary>
internal sealed class TermsStepView : UserControl
{
    private static readonly SolidColorBrush Ink = FrozenInk();

    private readonly PageContext context;
    private readonly MemberDto member;
    private readonly DocumentTemplateDto terms;
    private readonly RadioButton arabic;
    private readonly RadioButton english;
    private readonly StackPanel paperBody;
    private readonly CheckBox accepted;
    private readonly SignaturePad pad;
    private readonly TextBlock hint;
    private DocumentPrintDto? print;
    private bool switching;

    public TermsStepView(PageContext context, MemberDto member, DocumentTemplateDto terms, AcceptanceStatusDto? status)
    {
        this.context = context;
        this.member = member;
        this.terms = terms;
        var language = UiLanguage.Current;
        var root = new StackPanel();

        // Header: the template, its version, the member's status; the language and Print.
        var header = new DockPanel { LastChildFill = true };
        var tools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var group = "TermsLanguage" + Guid.NewGuid().ToString("N");
        arabic = new RadioButton { Content = "عربي", GroupName = group, IsChecked = language == AppLanguage.Arabic };
        arabic.SetResourceReference(StyleProperty, "Lang.Toggle");
        english = new RadioButton { Content = "English", GroupName = group, IsChecked = language != AppLanguage.Arabic, Margin = new Thickness(4, 0, 0, 0) };
        english.SetResourceReference(StyleProperty, "Lang.Toggle");
        arabic.Checked += async (_, _) => await SwitchAsync().ConfigureAwait(true);
        english.Checked += async (_, _) => await SwitchAsync().ConfigureAwait(true);
        tools.Children.Add(arabic);
        tools.Children.Add(english);
        var printButton = new Button { Content = ReceptionStationText.PrintTerms.For(language), Margin = new Thickness(10, 0, 0, 0) };
        printButton.SetResourceReference(StyleProperty, "Button.Secondary");
        ThemeAssist.SetIcon(printButton, UiIcons.Printer);
        printButton.Click += (_, _) => Print();
        tools.Children.Add(printButton);
        DockPanel.SetDock(tools, Dock.Right);
        header.Children.Add(tools);

        var titleIcon = new Icon { Data = UiIcons.Receipt, Size = 22, StrokeThickness = 2, VerticalAlignment = VerticalAlignment.Center };
        titleIcon.SetResourceReference(Icon.ForegroundProperty, "Brush.Accent");
        DockPanel.SetDock(titleIcon, Dock.Left);
        header.Children.Add(titleIcon);
        var titles = new StackPanel { Margin = new Thickness(10, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        var name = new TextBlock { TextWrapping = TextWrapping.Wrap };
        name.SetResourceReference(StyleProperty, "Text.Strong");
        name.Text = BidiText.FixNumbers(
            (language == AppLanguage.Arabic ? terms.NameAr : terms.NameEn) + " · " + ReceptionStationText.TermsVersion.Format(language, terms.CurrentVersion), language);
        titles.Children.Add(name);
        var statusLine = new TextBlock { Text = TermsStatus.Line(status, language), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0), FontSize = 13 };
        statusLine.SetResourceReference(TextBlock.ForegroundProperty, TermsStatus.Tone(status) switch
        {
            PillTone.Good => "Brush.Good",
            PillTone.Warning => "Brush.Warning",
            _ => "Brush.TextSecondary",
        });
        titles.Children.Add(statusLine);
        header.Children.Add(titles);
        root.Children.Add(header);

        // The text on paper (always ink on white, like the printout).
        paperBody = new StackPanel();
        var paperScroll = new ScrollViewer
        {
            Content = paperBody,
            MaxHeight = 230,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
        };
        var paper = new Border
        {
            Margin = new Thickness(0, 14, 0, 0),
            Padding = new Thickness(22, 16, 22, 16),
            CornerRadius = new CornerRadius(14),
            BorderThickness = new Thickness(1),
            Child = paperScroll,
        };
        paper.SetResourceReference(Border.BackgroundProperty, "Brush.Paper");
        paper.SetResourceReference(Border.BorderBrushProperty, "Brush.GlassBorder");
        root.Children.Add(paper);

        // Accepted, and the signature (drawing on it ticks the box).
        accepted = new CheckBox
        {
            Margin = new Thickness(0, 14, 0, 0),
            Content = new TextBlock { Text = ReceptionStationText.TermsAcceptedCheck.For(language), TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold },
        };
        AutomationProperties.SetName(accepted, ReceptionStationText.TermsAcceptedCheck.For(language));
        accepted.Checked += (_, _) => hint!.Visibility = Visibility.Collapsed;
        root.Children.Add(accepted);

        var signatureRow = new DockPanel { Margin = new Thickness(0, 14, 0, 6) };
        var clear = new Button { Content = CommonText.Clear.For(language), VerticalAlignment = VerticalAlignment.Bottom };
        clear.SetResourceReference(StyleProperty, "Button.Ghost");
        ThemeAssist.SetIcon(clear, UiIcons.Close);
        DockPanel.SetDock(clear, Dock.Right);
        signatureRow.Children.Add(clear);
        var signatureTexts = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
        var signatureLabel = new TextBlock { Text = ReceptionStationText.SignatureLabel.For(language) };
        signatureLabel.SetResourceReference(StyleProperty, "Text.Label");
        signatureTexts.Children.Add(signatureLabel);
        var signatureHint = new TextBlock { Text = ReceptionStationText.SignatureHint.For(language), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
        signatureHint.SetResourceReference(StyleProperty, "Text.Caption");
        signatureTexts.Children.Add(signatureHint);
        signatureRow.Children.Add(signatureTexts);
        root.Children.Add(signatureRow);

        pad = new SignaturePad();
        AutomationProperties.SetName(pad, ReceptionStationText.SignatureLabel.For(language));
        pad.Changed += (_, _) =>
        {
            if (pad!.HasInk)
            {
                accepted!.IsChecked = true;
            }
        };
        clear.Click += (_, _) => pad.Clear();
        root.Children.Add(pad);

        hint = new TextBlock { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 10, 0, 0), TextWrapping = TextWrapping.Wrap };
        hint.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Bad");
        root.Children.Add(hint);
        Content = root;
    }

    /// <summary>The language of the text shown (recorded with the acceptance).</summary>
    public DocumentLanguage DocumentLanguage => english.IsChecked == true ? DocumentLanguage.En : DocumentLanguage.Ar;

    public bool Accepted => accepted.IsChecked == true;

    public byte[]? SignaturePng() => pad.ToPng();

    /// <summary>Reads the filled-in terms for the member in the chosen language (this PC's copy, also offline).</summary>
    public async Task LoadAsync()
    {
        try
        {
            print = await context.Api.PrintDocumentAsync(terms.Id, new DocumentPrintOptions(DocumentLanguage, MemberId: member.Id, Logo: false)).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            print = null;
            ReceptionErrors.Show(context, ex);
        }

        Render();
    }

    public void ShowTickFirst()
    {
        hint.Text = ReceptionStationText.TickFirst.For(UiLanguage.Current);
        hint.Visibility = Visibility.Visible;
    }

    /// <summary>Smoke screenshots: ticked and signed.</summary>
    public void FillSample()
    {
        pad.DrawSample();
        accepted.IsChecked = true;
    }

    private async Task SwitchAsync()
    {
        if (switching || !IsLoaded)
        {
            return;
        }

        switching = true;
        try
        {
            await LoadAsync().ConfigureAwait(true);
        }
        finally
        {
            switching = false;
        }
    }

    private void Print()
    {
        if (print is null)
        {
            return;
        }

        if (context.IsSample)
        {
            context.Ui.Toast(ReceptionStationText.TermsPrinted);
            return;
        }

        try
        {
            if (DocumentPrinter.Print(print))
            {
                context.Ui.Toast(ReceptionStationText.TermsPrinted);
            }
        }
#pragma warning disable CA1031 // A printer problem is shown; the step stays open.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            context.Ui.Toast(ReceptionStationText.PrintFailed.Format(UiLanguage.Current, ex.Message), ToastKind.Error);
        }
    }

    /// <summary>The filled text on the paper: title, reference, numbered sections, paragraphs and bullets with bold runs.</summary>
    private void Render()
    {
        paperBody.Children.Clear();
        if (print is not { } document)
        {
            return;
        }

        paperBody.FlowDirection = document.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        paperBody.Children.Add(PaperText(document.Title, 18, FontWeights.Bold, new Thickness(0, 0, 0, 2)));
        if (document.Header.Reference is { Length: > 0 } reference)
        {
            var language = document.Language == DocumentLanguage.Ar ? AppLanguage.Arabic : AppLanguage.English;
            paperBody.Children.Add(PaperText(BidiText.FixNumbers(reference, language), 12, FontWeights.Normal, new Thickness(0, 0, 0, 6), 0.7));
        }

        foreach (var section in document.Sections)
        {
            paperBody.Children.Add(PaperText(
                section.Number.ToString(CultureInfo.InvariantCulture) + ". " + section.Title, 14.5, FontWeights.Bold, new Thickness(0, 12, 0, 4)));
            foreach (var block in section.Blocks)
            {
                var text = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13.5, Foreground = Ink, LineHeight = 21, Margin = new Thickness(0, 0, 0, 4) };
                foreach (var run in block.Runs)
                {
                    text.Inlines.Add(new Run(run.Text) { FontWeight = run.Bold ? FontWeights.Bold : FontWeights.Normal });
                }

                if (block.Kind == PrintBlockKind.Bullet)
                {
                    var row = new DockPanel { Margin = new Thickness(6, 0, 0, 0) };
                    var dot = new TextBlock { Text = "•", FontSize = 13.5, Foreground = Ink, Margin = new Thickness(0, 0, 8, 0) };
                    DockPanel.SetDock(dot, Dock.Left);
                    row.Children.Add(dot);
                    row.Children.Add(text);
                    paperBody.Children.Add(row);
                }
                else
                {
                    paperBody.Children.Add(text);
                }
            }
        }
    }

    private static TextBlock PaperText(string text, double size, FontWeight weight, Thickness margin, double opacity = 1) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = weight,
        Foreground = Ink,
        Opacity = opacity,
        TextWrapping = TextWrapping.Wrap,
        Margin = margin,
    };

    private static SolidColorBrush FrozenInk()
    {
        var brush = new SolidColorBrush(Color.FromRgb(0x1A, 0x22, 0x2C));
        brush.Freeze();
        return brush;
    }
}
