using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace Gym.UI.Attendance;

/// <summary>
/// A window with the staff attendance kiosk, in the app's theme and language, drawn larger on big screens like the app
/// windows (<see cref="UiScaleHost"/>). Full screen hides the title bar and the taskbar; Esc leaves it.
/// <list type="bullet">
/// <item>The Reception page's full screen (<c>closesOnLeave</c>): the page's kiosk moves into this window, full screen at
/// once; leaving full screen closes it and the kiosk goes back to the page (<see cref="Release"/>).</item>
/// <item><c>Gym.Admin.exe --attendance-kiosk</c>: the kiosk's own window, maximized; full screen on and off.</item>
/// </list>
/// </summary>
public sealed class KioskWindow : Window
{
    private readonly Border holder;
    private readonly bool closesOnLeave;
    private StaffKioskView? view;
    private bool closed;

    public KioskWindow(StaffKioskView view, Size scaleReference, bool closesOnLeave)
    {
        ArgumentNullException.ThrowIfNull(view);
        this.view = view;
        this.closesOnLeave = closesOnLeave;
        SetResourceReference(StyleProperty, "Window.TitanFit");
        SetResourceReference(IconProperty, "Image.AppIcon");
        var work = SystemParameters.WorkArea;
        Width = Math.Max(900, Math.Round(work.Width * 0.9));
        Height = Math.Max(520, Math.Round(work.Height * 0.9));
        MinWidth = Math.Min(900, work.Width);
        MinHeight = Math.Min(520, work.Height);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowState = WindowState.Maximized;

        holder = new Border { Child = view };
        Root = ComposeRoot(holder);
        Content = new UiScaleHost(Root) { Reference = scaleReference };
        view.FullScreenToggleRequested += OnToggleRequested;
        PreviewKeyDown += OnPreviewKeyDown;
        UiLanguage.Changed += OnLanguageChanged;
        Closed += (_, _) =>
        {
            closed = true;
            UiLanguage.Changed -= OnLanguageChanged;
            Release();
        };
        ApplyLanguage();
        TitleBarColors.Apply(this);
    }

    /// <summary>Everything inside the window at design scale (themed, in the UI language).</summary>
    public Grid Root { get; }

    public bool IsFullScreen { get; private set; }

    /// <summary>
    /// The themed root of a kiosk screen: background, text colour, fonts, Western digits, the theme overlay, padding.
    /// Also used to draw the server PC kiosk in the smoke screenshots.
    /// </summary>
    public static Grid ComposeRoot(UIElement content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var root = new Grid { UseLayoutRounding = true, SnapsToDevicePixels = true };
        root.SetResourceReference(Panel.BackgroundProperty, "Brush.Background");
        root.SetResourceReference(TextElement.ForegroundProperty, "Brush.Text");
        root.SetResourceReference(TextElement.FontFamilyProperty, "Font.Body");
        TextElement.SetFontSize(root, 14);
        TextOptions.SetTextFormattingMode(root, TextFormattingMode.Ideal);
        NumberSubstitution.SetSubstitution(root, NumberSubstitutionMethod.European);
        root.Children.Add(new Border { Padding = new Thickness(24, 18, 24, 20), Child = content });
        root.FlowDirection = UiLanguage.Current.ToFlowDirection();
        root.Language = UiLanguage.Current.ToXmlLanguage();
        UiTheme.Attach(root);
        return root;
    }

    /// <summary>Takes the kiosk out of the window (the Reception page shows it again). Null when already taken.</summary>
    public StaffKioskView? Release()
    {
        var released = view;
        if (released is not null)
        {
            released.FullScreenToggleRequested -= OnToggleRequested;
            released.IsFullScreen = false;
            holder.Child = null;
            view = null;
        }

        return released;
    }

    public void EnterFullScreen()
    {
        if (closed)
        {
            return;
        }

        IsFullScreen = true;

        // Borderless and maximized again, so the window covers the taskbar too.
        WindowState = WindowState.Normal;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowState = WindowState.Maximized;
        if (view is not null)
        {
            view.IsFullScreen = true;
        }
    }

    public void LeaveFullScreen()
    {
        if (closed)
        {
            return;
        }

        if (closesOnLeave)
        {
            Close();
            return;
        }

        IsFullScreen = false;
        WindowState = WindowState.Normal;
        WindowStyle = WindowStyle.SingleBorderWindow;
        ResizeMode = ResizeMode.CanResize;
        WindowState = WindowState.Maximized;
        if (view is not null)
        {
            view.IsFullScreen = false;
        }
    }

    private void OnToggleRequested(object? sender, EventArgs e)
    {
        if (IsFullScreen)
        {
            LeaveFullScreen();
        }
        else
        {
            EnterFullScreen();
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && IsFullScreen)
        {
            e.Handled = true;
            LeaveFullScreen();
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => ApplyLanguage();

    private void ApplyLanguage()
    {
        var language = UiLanguage.Current;
        Root.FlowDirection = language.ToFlowDirection();
        Root.Language = language.ToXmlLanguage();
        Title = "TITANFIT · " + KioskText.Title.For(language);
    }
}
