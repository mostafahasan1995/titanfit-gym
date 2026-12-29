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
/// Message settings (v0.9, docs/PLAN.md "Messages"). The server never gives the password back: the field is only for writing a
/// new one. "Check the account" shows what Syriatel answered as it came, so that a photo of it can be sent.
/// </summary>
public partial class MessageSettingsPage : PageView
{
    private SmsSettingsDto? settings;
    private SmsCheckDto? check;
    private MessageGatewayForm? advanced;
    private bool filling = true;
    private bool changed;

    public MessageSettingsPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
        filling = false;
    }

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        // Coming back with changes that are not saved yet: they stay.
        if (!changed)
        {
            Take(await Context.Api.GetSmsSettingsAsync(cancellationToken).ConfigureAwait(true));
        }
    }

    public override void OnLanguageChanged()
    {
        if (settings is not null)
        {
            var before = filling;
            filling = true;
            FillWay(Forms.Selected<SmsWay>(WayBox));
            filling = before;
            if (advanced is not null)
            {
                ShowAdvanced(advanced.Read() ?? settings.Gateway);
            }

            RenderPassword();
            RenderAccount();
        }
    }

    internal Task AdvancedForSmokeAsync()
    {
        if (settings is not null && advanced is null)
        {
            ShowAdvanced(settings.Gateway);
        }

        AdvancedButton.BringIntoView();
        FormScroller.UpdateLayout();
        FormScroller.ScrollToVerticalOffset(AdvancedButton.TranslatePoint(default, (UIElement)FormScroller.Content).Y - 10);
        return Task.CompletedTask;
    }

    /// <summary>The page as it opens the first time.</summary>
    internal async Task FreshForSmokeAsync()
    {
        check = null;
        changed = false;
        AdvancedPanel.Visibility = Visibility.Collapsed;
        await OnShownAsync(CancellationToken.None).ConfigureAwait(true);
        FormScroller.ScrollToTop();
    }

    internal async Task CheckForSmokeAsync() => await CheckAsync().ConfigureAwait(true);

    internal Task CertificateForSmokeAsync()
    {
        check = new SmsCheckDto(SmsError.Certificate, null, null, string.Concat(Enumerable.Repeat("5A3C9E1F", 8)), "CN=bms.syriatel.sy");
        RenderAccount();
        _ = AcceptCertificateAsync(check);
        return Task.CompletedTask;
    }

    internal Task BlockedForSmokeAsync()
    {
        check = new SmsCheckDto(SmsError.Blocked, null, "HTTP 403 Forbidden");
        RenderAccount();
        return Task.CompletedTask;
    }

    internal Task TrialForSmokeAsync()
    {
        _ = TrialAsync("0900 000 000");
        return Task.CompletedTask;
    }

    // The form.

    private void Take(SmsSettingsDto dto)
    {
        settings = dto;
        filling = true;
        EnabledBox.IsChecked = dto.Enabled;
        TestBox.IsChecked = dto.TestMode;
        UserBox.Text = dto.UserName ?? "";
        PasswordInput.Clear();
        SenderBox.Text = dto.Sender ?? "";
        FillWay(dto.Way);
        MessagesUi.FillHours(FromBox, dto.AllowedFrom);
        MessagesUi.FillHours(ToBox, dto.AllowedTo);
        WarningBox.Text = NumberText.Format(dto.BalanceWarning);
        filling = false;
        changed = false;
        if (AdvancedPanel.Visibility == Visibility.Visible)
        {
            ShowAdvanced(dto.Gateway);
        }
        else
        {
            advanced = null;
            RenderAdvancedButton();
        }

        RenderPassword();
        RenderAccount();
    }

    private void FillWay(SmsWay way) => MessagesUi.Fill(
        WayBox,
        [new Choice(SmsWay.Template, MessagesText.WayTemplate.For(Context.Language)), new Choice(SmsWay.FreeText, MessagesText.WayFreeText.For(Context.Language))],
        way);

    private void RenderPassword()
    {
        var lost = settings?.PasswordLost == true;
        PasswordField.Hint = lost ? null : (settings?.PasswordSet == true ? MessagesText.PasswordSet : MessagesText.PasswordNotSet).For(Context.Language);
        PasswordField.Error = lost ? MessagesText.PasswordLost.For(Context.Language) : null;
    }

    private void RenderAdvancedButton() =>
        AdvancedButton.Content = (advanced is null ? MessagesText.ShowAdvanced : MessagesText.HideAdvanced).For(Context.Language);

    private void ShowAdvanced(SmsGateway gateway)
    {
        advanced = new MessageGatewayForm(gateway, Context.Language);
        advanced.Changed += (_, _) => Mark();
        advanced.ResetClicked += (_, _) =>
        {
            ShowAdvanced(new SmsGateway());
            Mark();
        };
        AdvancedPanel.Children.Clear();
        AdvancedPanel.Children.Add(advanced.View);
        AdvancedPanel.Visibility = Visibility.Visible;
        RenderAdvancedButton();
    }

    private void OnAdvancedClick(object sender, RoutedEventArgs e)
    {
        if (settings is null)
        {
            return;
        }

        if (advanced is null)
        {
            ShowAdvanced(settings.Gateway);
            return;
        }

        // Hidden, but what was changed in it is still saved.
        AdvancedPanel.Visibility = AdvancedPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        AdvancedButton.Content = (AdvancedPanel.Visibility == Visibility.Visible ? MessagesText.HideAdvanced : MessagesText.ShowAdvanced).For(Context.Language);
    }

    private void Mark()
    {
        if (!filling)
        {
            changed = true;
        }
    }

    private void OnChanged(object sender, RoutedEventArgs e) => Mark();

    private void OnTextChanged(object sender, TextChangedEventArgs e) => Mark();

    private void OnBoxChanged(object sender, SelectionChangedEventArgs e) => Mark();

    private async void OnSaveClick(object sender, RoutedEventArgs e) => await RunAsync(SaveAsync).ConfigureAwait(true);

    private async Task SaveAsync()
    {
        if (settings is null)
        {
            return;
        }

        var language = Context.Language;
        var (warning, error) = FormChecks.WholeNumber(WarningBox.Text, 0, 100_000_000);
        WarningField.Error = error?.For(language);
        var gateway = advanced is null ? settings.Gateway : advanced.Read();
        if (warning is null || gateway is null)
        {
            if (gateway is null)
            {
                Context.Ui.Toast(MessageErrors.BadNumberSetting, ToastKind.Warning);
            }

            return;
        }

        if (gateway.Problem() is { } problem)
        {
            Context.Ui.Toast(MessageErrors.OfCode(problem, language), ToastKind.Warning);
            return;
        }

        var saved = await Context.Api.SaveSmsSettingsAsync(new SaveSmsSettingsRequest(
            EnabledBox.IsChecked == true,
            TestBox.IsChecked == true,
            FormChecks.Optional(UserBox.Text),
            PasswordInput.Password.Length > 0 ? PasswordInput.Password : null,
            FormChecks.Optional(SenderBox.Text),
            Forms.Selected<SmsWay>(WayBox),
            Forms.Selected<TimeOnly>(FromBox),
            Forms.Selected<TimeOnly>(ToBox),
            warning.Value,
            gateway)).ConfigureAwait(true);
        check = null;
        Take(saved);
        Context.Ui.Toast(AdminText.Saved);
    }

    // The account.

    private void RenderAccount()
    {
        var language = Context.Language;
        AccountPanel.Children.Clear();
        void Add(UIElement element) => AccountPanel.Children.Add(element);
        void AddText(string text, string? brush = null)
        {
            var line = FinanceUi.Caption(BidiText.FixNumbers(text, language), brush);
            line.FontSize = 14;
            line.Margin = new Thickness(0, 0, 0, 10);
            Add(line);
        }

        if (check is { } result)
        {
            Add(new StatusPill
            {
                Tone = result.Error is null ? PillTone.Good : PillTone.Bad,
                Text = (result.Error is null ? MessagesText.CheckOk : MessagesText.CheckFailed).For(language),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 0, 0, 10),
            });
            if (result.Error is { } error)
            {
                AddText((error == SmsError.Certificate ? MessagesText.CertificateLook : MessageErrors.Of(error)).For(language), "Brush.Text");
            }
        }

        var account = check?.Account ?? (check?.Error is null ? settings?.Account : null);
        if (account is not null)
        {
            string YesNo(bool? value) => value is null ? "—" : (value.Value ? CommonText.Yes : CommonText.No).For(language);
            Add(MessagesUi.Line(MessagesText.AccountBalance, account.Balance is { } balance ? MessageStatusBar.Balance(balance) : "—"));
            Add(MessagesUi.Line(MessagesText.AccountExpiry, account.ExpiryDate ?? "—", leftToRight: true));
            Add(MessagesUi.Line(
                MessagesText.AccountHours,
                account.AccessFrom is { } from && account.AccessTo is { } to ? BackupTimes.Format(from) + " - " + BackupTimes.Format(to) : "—",
                leftToRight: true));
            Add(MessagesUi.Line(MessagesText.AccountApi, YesNo(account.UsingApi)));
            Add(MessagesUi.Line(MessagesText.AccountActive, YesNo(account.Active)));
        }
        else if (check is null)
        {
            AddText(MessagesText.NeverChecked.For(language));
        }

        if (check is null && settings?.AccountCheckedAt is { } at && account is not null)
        {
            AddText(MessagesText.CheckedAt.Format(language, DateText.DateAndTime(at, language)));
        }

        if (!string.IsNullOrWhiteSpace(check?.Answer))
        {
            Add(FinanceUi.Labelled(MessagesText.Answer, MessagesUi.RawAnswer(check.Answer)));
        }

        if (check?.Error == SmsError.Certificate && check.Certificate is not null)
        {
            var open = new Button { Content = MessagesText.CertificateShow.For(language), HorizontalAlignment = HorizontalAlignment.Left };
            open.SetResourceReference(StyleProperty, "Button.Secondary");
            ThemeAssist.SetIcon(open, UiIcons.Lock);
            var shown = check;
            open.Click += async (_, _) => await RunAsync(() => AcceptCertificateAsync(shown)).ConfigureAwait(true);
            Add(open);
        }
        else if (settings?.CertificateAcceptedAt is { } accepted)
        {
            AddText(MessagesText.CertificateSince.Format(language, DateText.DateAndTime(accepted, language)));
        }
    }

    private async void OnCheckClick(object sender, RoutedEventArgs e) => await RunAsync(CheckAsync).ConfigureAwait(true);

    private async Task CheckAsync()
    {
        if (changed)
        {
            Context.Ui.Toast(MessagesText.SaveFirst, ToastKind.Warning);
            return;
        }

        var result = await Context.Ui.RunBusyAsync(() => Context.Api.CheckSmsAccountAsync(), MessagesText.Checking).ConfigureAwait(true);
        settings = await Context.Api.GetSmsSettingsAsync().ConfigureAwait(true);
        check = result;
        RenderAccount();
        if (result is { Error: SmsError.Certificate, Certificate: not null })
        {
            await AcceptCertificateAsync(result).ConfigureAwait(true);
        }
    }

    /// <summary>Shows the certificate that Windows does not know; the manager accepts exactly this one, once.</summary>
    private async Task AcceptCertificateAsync(SmsCheckDto found)
    {
        if (found.Certificate is not { } fingerprint)
        {
            return;
        }

        var parts = new List<UIElement>();
        if (!string.IsNullOrWhiteSpace(found.CertificateSubject))
        {
            var subject = DocumentsUi.Strong(found.CertificateSubject, 14);
            subject.FlowDirection = FlowDirection.LeftToRight;
            subject.TextWrapping = TextWrapping.Wrap;
            parts.Add(subject);
        }

        var groups = string.Join(' ', fingerprint.Chunk(4).Select(c => new string(c)));
        parts.Add(FinanceUi.Labelled(MessagesText.CertificateFingerprint, MessagesUi.RawAnswer(groups)));
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = MessagesText.CertificateTitle,
            Message = found.CertificateChanged ? MessagesText.CertificateChanged : MessagesText.CertificateNew,
            Content = Forms.Stack([.. parts]),
            PrimaryText = MessagesText.CertificateAccept,
            Tone = found.CertificateChanged ? DialogTone.Danger : DialogTone.Normal,
            Width = 600,
            OnPrimary = async () =>
            {
                try
                {
                    settings = await Context.Api.AcceptSmsCertificateAsync(new AcceptSmsCertificateRequest(fingerprint)).ConfigureAwait(true);
                }
#pragma warning disable CA1031 // Any failure is shown as a toast; the dialog stays.
                catch (Exception ex)
#pragma warning restore CA1031
                {
                    Context.Ui.Toast(MessageErrors.Describe(ex, Context.Language), ToastKind.Error);
                    return false;
                }

                check = null;
                RenderAccount();
                Context.Ui.Toast(MessagesText.CertificateAccepted);
                return true;
            },
        }).ConfigureAwait(true);
    }

    // The trial message.

    private async void OnTrialClick(object sender, RoutedEventArgs e) => await RunAsync(() => TrialAsync(null)).ConfigureAwait(true);

    private async Task TrialAsync(string? firstNumber)
    {
        if (changed)
        {
            Context.Ui.Toast(MessagesText.SaveFirst, ToastKind.Warning);
            return;
        }

        if (settings?.Enabled != true)
        {
            Context.Ui.Toast(MessagesText.TrialNeedsOn, ToastKind.Warning);
            return;
        }

        var language = Context.Language;
        var templates = (await Context.Api.GetSmsTemplatesAsync().ConfigureAwait(true)).Where(t => t.State != SmsTemplateState.Stopped).ToList();
        var number = Forms.Text(MessagesText.TrialNumber, firstNumber, leftToRight: true, placeholder: "09XXXXXXXX", maxLength: 20);
        var free = settings.Way == SmsWay.FreeText;
        var template = Forms.Pick(MessagesText.Template, templates.Select(t => new Choice(t.Id, t.Name)), templates.FirstOrDefault(t => t.Code is not null)?.Id);
        var text = Forms.MultiLine(MessagesText.FreeText, "", SmsText.MaxLength);
        MessagesUi.MessageInput(text.Box);
        var values = new TypedValues();
        SmsTemplateDto? Chosen() => FinanceUi.SelectedId(template.Box) is { } id ? templates.FirstOrDefault(t => t.Id == id) : null;
        values.Show(Chosen(), language);
        template.Box.SelectionChanged += (_, _) => values.Show(Chosen(), language);
        var result = new StackPanel();
        var parts = new List<UIElement> { number.Field };
        parts.AddRange(free ? [text.Field] : [template.Field, values]);
        if (settings.TestMode)
        {
            parts.Add(FinanceUi.Caption(MessagesText.StatusTest.For(language), "Brush.Gold"));
        }

        parts.Add(result);
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = MessagesText.Trial,
            Message = MessagesText.TrialMessage,
            Content = Forms.Stack([.. parts]),
            PrimaryText = MessagesText.SendButton,
            SecondaryText = CommonText.Close,
            Width = 600,
            OnPrimary = async () =>
            {
                result.Children.Clear();
                number.Field.Error = SmsNumber.Normalize(number.Box.Text) is null ? MessagesText.TrialNumberInvalid.For(language) : null;
                if (number.Field.Error is not null)
                {
                    return false;
                }

                try
                {
                    var sent = await Context.Api.SendTrialSmsAsync(new SmsTrialRequest(
                        number.Box.Text.Trim(), free ? null : Chosen()?.Id, free ? FormChecks.Optional(text.Box.Text) : null, free ? null : values.Values)).ConfigureAwait(true);
                    ShowTrial(result, sent, language);
                }
#pragma warning disable CA1031 // Any failure is shown as a toast; the dialog stays.
                catch (Exception ex)
#pragma warning restore CA1031
                {
                    Context.Ui.Toast(MessageErrors.Describe(ex, language), ToastKind.Error);
                }

                // The dialog stays open with the answer.
                return false;
            },
        }).ConfigureAwait(true);
    }

    private static void ShowTrial(StackPanel panel, SmsTrialDto sent, AppLanguage language)
    {
        panel.Children.Add(new StatusPill
        {
            Tone = MessagesUi.Tone(sent.State),
            Text = MessagesUi.Name(sent.State).For(language),
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 0, 0, 8),
        });
        if (sent.Error is { } error)
        {
            var line = FinanceUi.Caption(MessageErrors.Of(error).For(language), "Brush.Warning");
            line.Margin = new Thickness(0, 0, 0, 8);
            panel.Children.Add(line);
        }

        if (sent.JobId is { } job)
        {
            panel.Children.Add(MessagesUi.Line(MessagesText.JobNumber, job, leftToRight: true));
        }

        if (!string.IsNullOrWhiteSpace(sent.Answer))
        {
            panel.Children.Add(FinanceUi.Labelled(MessagesText.Answer, MessagesUi.RawAnswer(sent.Answer)));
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

/// <summary>The advanced part of the message settings: everything about Syriatel's pages that may turn out different.</summary>
internal sealed class MessageGatewayForm
{
    private readonly SmsGateway start;
    private readonly List<(TextBox Box, Func<SmsGateway, string, SmsGateway> Set)> texts = [];
    private readonly List<(FormField Field, TextBox Box, int Min, int Max, Func<SmsGateway, int, SmsGateway> Set)> numbers = [];
    private readonly ComboBox templateNumbers;
    private readonly ComboBox textNumbers;

    public MessageGatewayForm(SmsGateway gateway, AppLanguage language)
    {
        start = gateway;
        var panel = new StackPanel();
        void Head(LocalText text)
        {
            var head = new TextBlock { Text = text.For(language), Margin = new Thickness(0, 16, 0, 8) };
            head.SetResourceReference(FrameworkElement.StyleProperty, "Text.Overline");
            panel.Children.Add(head);
        }

        void Row(params UIElement[] fields)
        {
            var row = new ResponsiveColumns { Columns = 2, MinColumnWidth = 190, Gap = 14, RowGap = 12 };
            foreach (var field in fields)
            {
                row.Children.Add(field);
            }

            panel.Children.Add(row);
        }

        panel.Children.Add(Forms.Note(MessagesText.AdvancedHint.For(language)));
        var address = Text(MessagesText.BaseAddress, gateway.BaseAddress, (g, v) => g with { BaseAddress = v.Trim() });
        address.Hint = MessagesText.BaseAddressHint.For(language);
        address.Margin = new Thickness(0, 12, 0, 0);
        panel.Children.Add(address);

        Head(MessagesText.Pages);
        Row(
            Text(MessagesText.PageSend, gateway.SendPage, (g, v) => g with { SendPage = v.Trim() }),
            Text(MessagesText.PageTemplate, gateway.TemplatePage, (g, v) => g with { TemplatePage = v.Trim() }),
            Text(MessagesText.PageAccount, gateway.AccountPage, (g, v) => g with { AccountPage = v.Trim() }),
            Text(MessagesText.PageJob, gateway.JobPage, (g, v) => g with { JobPage = v.Trim() }));

        Head(MessagesText.Parameters);
        Row(
            Text(MessagesText.ParameterUser, gateway.UserParameter, (g, v) => g with { UserParameter = v.Trim() }),
            Text(MessagesText.ParameterPassword, gateway.PasswordParameter, (g, v) => g with { PasswordParameter = v.Trim() }),
            Text(MessagesText.ParameterSender, gateway.SenderParameter, (g, v) => g with { SenderParameter = v.Trim() }),
            Text(MessagesText.ParameterTo, gateway.ToParameter, (g, v) => g with { ToParameter = v.Trim() }),
            Text(MessagesText.ParameterText, gateway.TextParameter, (g, v) => g with { TextParameter = v.Trim() }),
            Text(MessagesText.ParameterJobName, gateway.JobNameParameter, (g, v) => g with { JobNameParameter = v.Trim() }),
            Text(MessagesText.ParameterCode, gateway.TemplateCodeParameter, (g, v) => g with { TemplateCodeParameter = v.Trim() }),
            Text(MessagesText.ParameterValues, gateway.ValuesParameter, (g, v) => g with { ValuesParameter = v.Trim() }),
            Text(MessagesText.ParameterAccount, gateway.AccountParameter, (g, v) => g with { AccountParameter = v.Trim() }),
            Text(MessagesText.ParameterJob, gateway.JobIdParameter, (g, v) => g with { JobIdParameter = v.Trim() }));
        var extra = Text(MessagesText.ExtraParameters, gateway.ExtraParameters, (g, v) => g with { ExtraParameters = v.Trim() });
        extra.Margin = new Thickness(0, 12, 0, 0);
        panel.Children.Add(extra);

        Head(MessagesText.Formats);
        Choice[] formats = [new(SmsNumberFormat.Local, "09XXXXXXXX"), new(SmsNumberFormat.International, "9639XXXXXXXX")];
        var (templateField, templateBox) = Forms.Pick(MessagesText.TemplateNumbers, formats, gateway.TemplateNumbers);
        var (textField, textBox) = Forms.Pick(MessagesText.TextNumbers, formats, gateway.TextNumbers);
        templateNumbers = templateBox;
        textNumbers = textBox;
        templateBox.SelectionChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
        textBox.SelectionChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
        Row(
            templateField,
            textField,
            Text(MessagesText.ValueSeparator, gateway.ValueSeparator, (g, v) => g with { ValueSeparator = v }),
            Text(MessagesText.NumberSeparator, gateway.NumberSeparator, (g, v) => g with { NumberSeparator = v }),
            Text(MessagesText.GoodAnswer, gateway.GoodAnswer, (g, v) => g with { GoodAnswer = v }),
            Number(MessagesText.NumbersPerCall, gateway.NumbersPerCall, 1, 500, (g, v) => g with { NumbersPerCall = v }),
            Number(MessagesText.TimeoutSeconds, gateway.TimeoutSeconds, 5, 300, (g, v) => g with { TimeoutSeconds = v }),
            Number(MessagesText.PauseMilliseconds, gateway.PauseMilliseconds, 0, 60_000, (g, v) => g with { PauseMilliseconds = v }),
            Number(MessagesText.AddressLength, gateway.AddressLength, 200, 100_000, (g, v) => g with { AddressLength = v }));

        var reset = new Button { Content = MessagesText.ResetAdvanced.For(language), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 14, 0, 0) };
        reset.SetResourceReference(FrameworkElement.StyleProperty, "Button.Ghost");
        reset.Click += (_, _) => ResetClicked?.Invoke(this, EventArgs.Empty);
        panel.Children.Add(reset);
        View = panel;

        FormField Text(LocalText label, string value, Func<SmsGateway, string, SmsGateway> set)
        {
            var (field, box) = Forms.Text(label, value, leftToRight: true, maxLength: 300);
            box.TextChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
            texts.Add((box, set));
            return field;
        }

        FormField Number(LocalText label, int value, int min, int max, Func<SmsGateway, int, SmsGateway> set)
        {
            var (field, box) = Forms.Text(label, value.ToString(CultureInfo.InvariantCulture), leftToRight: true, maxLength: 7);
            box.TextChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
            numbers.Add((field, box, min, max, set));
            return field;
        }
    }

    public event EventHandler? Changed;

    public event EventHandler? ResetClicked;

    public FrameworkElement View { get; }

    /// <summary>The settings as typed, or null when a number is not valid (with the message at the field).</summary>
    public SmsGateway? Read()
    {
        var gateway = start with
        {
            TemplateNumbers = Forms.Selected<SmsNumberFormat>(templateNumbers),
            TextNumbers = Forms.Selected<SmsNumberFormat>(textNumbers),
        };
        foreach (var (box, set) in texts)
        {
            gateway = set(gateway, box.Text);
        }

        var good = true;
        foreach (var (field, box, min, max, set) in numbers)
        {
            var (value, error) = FormChecks.WholeNumber(box.Text, min, max);
            field.Error = error?.Current;
            good &= value is not null;
            gateway = value is { } number ? set(gateway, number) : gateway;
        }

        return good ? gateway : null;
    }
}
