using System.Net;
using System.Net.Http;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Gym.Admin.Logic;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;

namespace Gym.Admin.Reminder;

public static class RateReminderText
{
    public static LocalText Title { get; } = new("Today's exchange rate", "سعر صرف اليوم");

    public static LocalText Subtitle { get; } = new("Daily reminder at 11:00", "تذكير يومي الساعة 11:00");

    public static LocalText Missing { get; } = new("Today's rate has not been entered yet.", "لم يُدخَل سعر صرف اليوم بعد.");

    public static LocalText InUse { get; } = new("Rate in use", "السعر المستخدم");

    /// <summary>{0} = the day, {1} = who.</summary>
    public static LocalText EnteredOn { get; } = new("Entered on {0} by {1}", "أُدخل في {0} بواسطة {1}");

    public static LocalText NoRate { get; } = new("No rate has been entered yet.", "لم يُدخَل أي سعر بعد.");

    public static LocalText Update { get; } = new("Update rate", "تحديث السعر");

    public static LocalText Keep { get; } = new("Keep same rate", "إبقاء السعر نفسه");

    public static LocalText AdminOnly { get; } = new(
        "An admin login is needed to change the rate.", "يلزم تسجيل دخول مدير لتغيير السعر.");

    public static LocalText Username { get; } = new("Admin username", "اسم مستخدم المدير");

    public static LocalText Password { get; } = new("Password", "كلمة المرور");

    public static LocalText NewRate { get; } = new("Syrian pounds for $1", "عدد الليرات السورية لكل 1 دولار");

    public static LocalText SaveRate { get; } = new("Save the rate", "حفظ السعر");

    public static LocalText KeepRate { get; } = new("Keep this rate for today", "إبقاء هذا السعر لليوم");

    public static LocalText Back { get; } = new("Back", "رجوع");

    public static LocalText Close { get; } = new("Remind me later", "ذكّرني لاحقًا");

    public static LocalText NotAdmin { get; } = new("Only an admin can change the exchange rate.", "تغيير سعر الصرف للمدير فقط.");

    public static LocalText WrongLogin { get; } = new("Wrong username or password.", "اسم المستخدم أو كلمة المرور غير صحيحة.");

    public static LocalText FillLogin { get; } = new("Enter the admin username and password.", "أدخل اسم مستخدم المدير وكلمة المرور.");

    /// <summary>{0} = the pounds for 1 dollar.</summary>
    public static LocalText Saved { get; } = new("Saved: $1 = {0}. Thank you.", "تم الحفظ: 1 دولار = {0}. شكرًا.");

    /// <summary>{0} = the pounds for 1 dollar.</summary>
    public static LocalText Kept { get; } = new("Kept for today: $1 = {0}. Thank you.", "تم الإبقاء عليه لليوم: 1 دولار = {0}. شكرًا.");

    /// <summary>{0} = who is signed in.</summary>
    public static LocalText SignedInAs { get; } = new("Signed in as {0}", "تم الدخول باسم {0}");
}

/// <summary>
/// The content of the daily exchange rate reminder (Gym.Admin.exe --rate-reminder): the rate in use and the day it was
/// entered, and two admin actions, Update rate and Keep same rate. The first action asks for the admin username and
/// password in the window; the login is reused while the window stays open. Built in code; it carries its own theme
/// (font, colours, direction) so it can stand alone in its window or in the smoke screenshots.
/// </summary>
internal sealed class RateReminderView : UserControl
{
    private readonly IGymApi api;
    private readonly AppLanguage language;
    private readonly TextBlock rateText = new();
    private readonly TextBlock dateText = new();
    private readonly TextBlock missingText = new();
    private readonly TextBlock messageText = new();
    private readonly TextBlock signedInText = new();
    private readonly WrapPanel choosePanel = new();
    private readonly StackPanel actionPanel = new();
    private readonly Grid loginRow = new();
    private readonly FormField userField = new();
    private readonly FormField passwordField = new();
    private readonly FormField rateField = new();
    private readonly TextBox userBox = new();
    private readonly PasswordBox passwordBox = new();
    private readonly TextBox rateBox = new();
    private readonly Button updateButton;
    private readonly Button keepButton;
    private readonly Button confirmButton;
    private readonly Button backButton;
    private ExchangeRateStatusDto status;
    private bool updating;
    private string? adminName;

    public RateReminderView(IGymApi api, ExchangeRateStatusDto status, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(status);
        this.api = api;
        this.status = status;
        this.language = language;
        Width = 440;
        FlowDirection = language.ToFlowDirection();
        Language = language.ToXmlLanguage();
        SetResourceReference(TextElement.FontFamilyProperty, "Font.Body");
        SetResourceReference(TextElement.ForegroundProperty, "Brush.Text");
        TextElement.SetFontSize(this, 14);
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        NumberSubstitution.SetSubstitution(this, NumberSubstitutionMethod.European);
        AutomationProperties.SetName(this, RateReminderText.Title.For(language));

        updateButton = NewButton(RateReminderText.Update, "Button.Primary", (_, _) => Open(updating: true));
        updateButton.Margin = new Thickness(0, 0, 10, 0);
        ThemeAssist.SetIcon(updateButton, UiIcons.Cash);
        keepButton = NewButton(RateReminderText.Keep, "Button.Secondary", (_, _) => Open(updating: false));
        confirmButton = NewButton(RateReminderText.SaveRate, "Button.Primary", async (_, _) => await ConfirmAsync().ConfigureAwait(true));
        confirmButton.Margin = new Thickness(0, 0, 10, 0);
        ThemeAssist.SetIcon(confirmButton, UiIcons.Check);
        backButton = NewButton(RateReminderText.Back, "Button.Ghost", (_, _) => ShowChoices());
        var closeButton = NewButton(null, "Button.Icon", (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty));
        ThemeAssist.SetIcon(closeButton, UiIcons.Close);
        closeButton.ToolTip = RateReminderText.Close.For(language);
        AutomationProperties.SetName(closeButton, RateReminderText.Close.For(language));
        closeButton.VerticalAlignment = VerticalAlignment.Top;

        // Header: logo, TITANFIT, the title and the close button.
        var logo = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(1) };
        logo.SetResourceReference(Border.BackgroundProperty, "Brush.LogoTile");
        logo.SetResourceReference(Border.BorderBrushProperty, "Brush.Line");
        var logoImage = new Image { Width = 36, Height = 36, Stretch = Stretch.Uniform };
        logoImage.SetResourceReference(Image.SourceProperty, "Image.Logo");
        logo.Child = logoImage;
        var titles = new StackPanel { Margin = new Thickness(12, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(Text(RateReminderText.Title.For(language), "Text.H2"));
        titles.Children.Add(Text(RateReminderText.Subtitle.For(language), "Text.Caption"));
        var header = new DockPanel();
        DockPanel.SetDock(logo, Dock.Left);
        DockPanel.SetDock(closeButton, Dock.Right);
        header.Children.Add(logo);
        header.Children.Add(closeButton);
        header.Children.Add(titles);

        // The rate in use.
        missingText.SetResourceReference(StyleProperty, "Text.Strong");
        missingText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Warning");
        missingText.TextWrapping = TextWrapping.Wrap;
        missingText.Margin = new Thickness(0, 14, 0, 0);
        var inUse = Text(RateReminderText.InUse.For(language), "Text.Overline");
        inUse.Margin = new Thickness(0, 12, 0, 0);
        rateText.SetResourceReference(StyleProperty, "Text.Number");
        rateText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Gold");
        rateText.FontSize = 26;
        rateText.FontWeight = FontWeights.ExtraBold;
        rateText.Margin = new Thickness(0, 2, 0, 0);
        dateText.SetResourceReference(StyleProperty, "Text.Caption");
        dateText.TextWrapping = TextWrapping.Wrap;

        // The two actions.
        choosePanel.Margin = new Thickness(0, 16, 0, 0);
        choosePanel.Children.Add(updateButton);
        choosePanel.Children.Add(keepButton);

        // The admin login and the new rate, shown after a choice.
        Field(userField, RateReminderText.Username, userBox);
        Field(passwordField, RateReminderText.Password, passwordBox);
        userBox.FlowDirection = FlowDirection.LeftToRight;
        passwordBox.FlowDirection = FlowDirection.LeftToRight;
        loginRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        loginRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        loginRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(passwordField, 2);
        loginRow.Children.Add(userField);
        loginRow.Children.Add(passwordField);
        Field(rateField, RateReminderText.NewRate, rateBox);
        rateBox.FlowDirection = FlowDirection.LeftToRight;
        rateBox.MaxLength = 12;
        rateBox.Width = 200;
        rateBox.HorizontalAlignment = HorizontalAlignment.Left;
        rateField.Margin = new Thickness(0, 12, 0, 0);
        var note = Text(RateReminderText.AdminOnly.For(language), "Text.Caption");
        note.Margin = new Thickness(0, 0, 0, 10);
        signedInText.SetResourceReference(StyleProperty, "Text.Caption");
        signedInText.Margin = new Thickness(0, 0, 0, 4);
        var actionButtons = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
        actionButtons.Children.Add(confirmButton);
        actionButtons.Children.Add(backButton);
        actionPanel.Margin = new Thickness(0, 14, 0, 0);
        actionPanel.Children.Add(note);
        actionPanel.Children.Add(signedInText);
        actionPanel.Children.Add(loginRow);
        actionPanel.Children.Add(rateField);
        actionPanel.Children.Add(actionButtons);
        foreach (var box in new Control[] { userBox, passwordBox, rateBox })
        {
            box.KeyDown += async (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    await ConfirmAsync().ConfigureAwait(true);
                }
            };
        }

        messageText.TextWrapping = TextWrapping.Wrap;
        messageText.Margin = new Thickness(0, 12, 0, 0);
        messageText.SetResourceReference(StyleProperty, "Text.Strong");

        var body = new StackPanel();
        body.Children.Add(header);
        body.Children.Add(missingText);
        body.Children.Add(inUse);
        body.Children.Add(rateText);
        body.Children.Add(dateText);
        body.Children.Add(choosePanel);
        body.Children.Add(actionPanel);
        body.Children.Add(messageText);

        var card = new Border { Child = body, Padding = new Thickness(20, 18, 20, 20) };
        card.SetResourceReference(StyleProperty, "Card");
        card.Effect = new System.Windows.Media.Effects.DropShadowEffect
        {
            BlurRadius = 24,
            ShadowDepth = 4,
            Opacity = 0.45,
            Color = TryFindResource("Color.Shadow") as Color? ?? Colors.Black,
        };
        Content = card;
        ShowStatus(status);
        ShowChoices();
    }

    /// <summary>The window may close (the X): it comes back an hour after it showed.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>The rate was updated or kept: today's reminder is done.</summary>
    public event EventHandler? Completed;

    /// <summary>Shows the server's latest status (another PC may have changed the rate meanwhile).</summary>
    public void ShowStatus(ExchangeRateStatusDto value)
    {
        ArgumentNullException.ThrowIfNull(value);
        status = value;
        missingText.Text = RateReminderText.Missing.For(language);
        if (value.Rate is { } rate)
        {
            rateText.Text = BidiText.FixNumbers(CommonText.RateChip.Format(language, Money.FormatSyp(rate.SypPerUsd, language)), language);
            dateText.Text = RateReminderText.EnteredOn.Format(language, DateText.ShortDate(rate.Date, language), rate.EnteredBy);
            rateText.Visibility = Visibility.Visible;
            keepButton.Visibility = Visibility.Visible;
        }
        else
        {
            rateText.Visibility = Visibility.Collapsed;
            dateText.Text = RateReminderText.NoRate.For(language);
            keepButton.Visibility = Visibility.Collapsed;
        }
    }

    /// <summary>Smoke screenshots: the Update form with the admin name and a new rate typed in.</summary>
    internal void FillUpdateForSmoke(string username, string rate)
    {
        Open(updating: true);
        userBox.Text = username;
        passwordBox.Password = "••••••••";
        rateBox.Text = rate;
    }

    /// <summary>Logs out of the admin login kept by this window.</summary>
    public void SignOut()
    {
        adminName = null;
        api.Logout();
    }

    private static TextBlock Text(string text, string style)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.None };
        block.SetResourceReference(StyleProperty, style);
        return block;
    }

    private Button NewButton(LocalText? text, string style, RoutedEventHandler click)
    {
        var button = new Button();
        if (text is { } label)
        {
            button.Content = label.For(language);
        }

        button.SetResourceReference(StyleProperty, style);
        button.Click += click;
        return button;
    }

    private void Field(FormField field, LocalText label, Control input)
    {
        field.Label = label.For(language);
        field.Content = input;
    }

    private void ShowChoices()
    {
        choosePanel.Visibility = Visibility.Visible;
        actionPanel.Visibility = Visibility.Collapsed;
        messageText.Visibility = Visibility.Collapsed;
    }

    private void Open(bool updating)
    {
        this.updating = updating;
        choosePanel.Visibility = Visibility.Collapsed;
        actionPanel.Visibility = Visibility.Visible;
        messageText.Visibility = Visibility.Collapsed;
        rateField.Visibility = updating ? Visibility.Visible : Visibility.Collapsed;
        rateField.Error = null;
        userField.Error = null;
        loginRow.Visibility = adminName is null ? Visibility.Visible : Visibility.Collapsed;
        signedInText.Visibility = adminName is null ? Visibility.Collapsed : Visibility.Visible;
        signedInText.Text = adminName is null ? "" : RateReminderText.SignedInAs.Format(language, adminName);
        confirmButton.Content = (updating ? RateReminderText.SaveRate : RateReminderText.KeepRate).For(language);
        Control first = adminName is null ? userBox : updating ? rateBox : confirmButton;
        _ = Dispatcher.InvokeAsync(() => first.Focus());
    }

    private void ShowError(string text)
    {
        messageText.Text = text;
        messageText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Bad");
        messageText.Visibility = Visibility.Visible;
    }

    private async Task ConfirmAsync()
    {
        if (actionPanel.Visibility != Visibility.Visible || !confirmButton.IsEnabled)
        {
            return;
        }

        decimal? rate = null;
        if (updating)
        {
            var (value, error) = FormChecks.Rate(rateBox.Text);
            rateField.Error = error?.For(language);
            if (value is null)
            {
                return;
            }

            rate = value;
        }

        confirmButton.IsEnabled = false;
        messageText.Visibility = Visibility.Collapsed;
        try
        {
            if (adminName is null && !await LogInAsync().ConfigureAwait(true))
            {
                return;
            }

            var saved = rate is { } typed
                ? await api.SetExchangeRateAsync(new SetExchangeRateRequest(typed)).ConfigureAwait(true)
                : await api.KeepExchangeRateAsync().ConfigureAwait(true);
            choosePanel.Visibility = Visibility.Collapsed;
            actionPanel.Visibility = Visibility.Collapsed;
            missingText.Visibility = Visibility.Collapsed;
            rateText.Text = BidiText.FixNumbers(CommonText.RateChip.Format(language, Money.FormatSyp(saved.SypPerUsd, language)), language);
            dateText.Text = RateReminderText.EnteredOn.Format(language, DateText.ShortDate(saved.Date, language), saved.EnteredBy);
            messageText.Text = BidiText.FixNumbers(
                (rate is null ? RateReminderText.Kept : RateReminderText.Saved).Format(language, Money.FormatSyp(saved.SypPerUsd, language)), language);
            messageText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Good");
            messageText.Visibility = Visibility.Visible;
            Completed?.Invoke(this, EventArgs.Empty);
        }
        catch (GymApiException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            SignOut();
            Open(updating);
            ShowError(RateReminderText.WrongLogin.For(language));
        }
        catch (Exception ex) when (ex is GymApiException or HttpRequestException or TaskCanceledException)
        {
            ShowError(AdminErrors.Describe(ex, language));
        }
        finally
        {
            confirmButton.IsEnabled = true;
        }
    }

    /// <summary>The admin login typed in the window. False (and a message) when it is missing, wrong or not an admin.</summary>
    private async Task<bool> LogInAsync()
    {
        var username = userBox.Text.Trim();
        if (username.Length == 0 || passwordBox.Password.Length == 0)
        {
            ShowError(RateReminderText.FillLogin.For(language));
            return false;
        }

        LoginResponse login;
        try
        {
            login = await api.LoginAsync(username, passwordBox.Password).ConfigureAwait(true);
        }
        catch (GymApiException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            ShowError(RateReminderText.WrongLogin.For(language));
            return false;
        }

        // H2: whoever may enter the rate (permission exchange-rate; a full administrator has it).
        if (!(login.Access ?? (login.Staff.Role == StaffRole.Admin ? AccessDto.Administrator : AccessDto.None)).Allows(PermissionNames.ExchangeRate))
        {
            api.Logout();
            ShowError(RateReminderText.NotAdmin.For(language));
            return false;
        }

        adminName = login.Staff.FullName;
        passwordBox.Password = "";
        return true;
    }
}
