using System.Windows;
using System.Windows.Controls;
using Gym.Admin.Logic;
using Gym.Admin.Pages;
using Gym.Contracts;
using Gym.UI;
using Gym.UI.Controls;

namespace Gym.Admin.Controls;

/// <summary>
/// Where the messages stand, in one line at the top of the Messages pages: off, test mode, something missing, waiting after a
/// problem, a low balance, or on with the balance; and how many wait to be sent.
/// </summary>
public sealed class MessageStatusBar : Border
{
    private readonly Icon icon = new() { Size = 18, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
    private readonly TextBlock text = new() { TextWrapping = TextWrapping.Wrap, FontSize = 14, VerticalAlignment = VerticalAlignment.Center };

    public MessageStatusBar()
    {
        CornerRadius = new CornerRadius(14);
        BorderThickness = new Thickness(1);
        Padding = new Thickness(14, 9, 14, 9);
        Visibility = Visibility.Collapsed;
        text.SetResourceReference(TextBlock.FontFamilyProperty, "Font.Body");
        text.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text");
        var panel = new DockPanel();
        DockPanel.SetDock(icon, Dock.Left);
        panel.Children.Add(icon);
        panel.Children.Add(text);
        Child = panel;
    }

    public void Show(SmsStatusDto? status, AppLanguage language)
    {
        Visibility = status is null ? Visibility.Collapsed : Visibility.Visible;
        if (status is null)
        {
            return;
        }

        var (tone, line) = Describe(status, language);
        if (status.Enabled && status.Waiting > 0)
        {
            line += " · " + MessagesText.StatusWaiting.Format(language, NumberText.Format(status.Waiting));
        }

        text.Text = BidiText.FixNumbers(line, language);
        icon.Data = tone switch { "Good" => UiIcons.Check, "Gold" => UiIcons.Info, _ => UiIcons.Alert };
        icon.SetResourceReference(Icon.ForegroundProperty, "Brush." + tone);
        SetResourceReference(BackgroundProperty, $"Brush.{tone}Soft");
        SetResourceReference(BorderBrushProperty, $"Brush.{tone}Line");
    }

    internal static (string Tone, string Text) Describe(SmsStatusDto status, AppLanguage language) => status switch
    {
        { Enabled: false } => ("Warning", MessagesText.StatusOff.For(language)),
        { TestMode: true } => ("Gold", MessagesText.StatusTest.For(language)),
        { IsSetUp: false } => ("Warning", MessagesText.StatusNotSetUp.For(language)),
        { PausedUntil: { } until, PauseError: { } error } when until > DateTime.UtcNow =>
            ("Bad", MessagesText.StatusPaused.Format(language, DateText.Time(until), MessageErrors.Of(error).For(language))),
        { IsLow: true, Balance: { } left } => ("Warning", MessagesText.StatusLow.Format(language, Balance(left))),
        { Balance: { } balance } => ("Good", MessagesText.StatusReady.Format(language, Balance(balance))),
        _ => ("Good", MessagesText.StatusReadyNoBalance.For(language)),
    };

    internal static string Balance(decimal balance) => NumberText.Format((long)Math.Floor(balance));
}
