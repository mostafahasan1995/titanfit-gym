using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Gym.UI;
using Gym.UI.Controls;
using Microsoft.Win32;

namespace Gym.Camera;

/// <summary>
/// The photo dialog's content: the webcam preview with Take photo / Retake (the photo is cut to a square JPEG) and, with
/// <c>allowFile</c> (v0.8, the staff photo in the Admin app), Choose a file (JPEG or PNG up to 5 MB, made the same
/// square JPEG: <see cref="PhotoImage"/>). Moved from the Reception app (member photos), which uses it without the file.
/// </summary>
public sealed class PhotoCaptureView : UserControl
{
    private readonly bool sample;
    private readonly bool allowFile;
    private readonly CameraView camera;
    private readonly Image still;
    private readonly Button takeButton;
    private readonly Button? fileButton;
    private readonly TextBlock errorText;
    private readonly TextBlock sourceText;
    private bool attached;

    /// <param name="cameraName">The camera chosen on this PC (station.json), or null for the first one.</param>
    /// <param name="sample">Smoke screenshots: no camera and no file dialog.</param>
    /// <param name="allowFile">Also offer a photo from a file.</param>
    public PhotoCaptureView(string? cameraName, bool sample, bool allowFile = false)
    {
        this.sample = sample;
        this.allowFile = allowFile;
        CameraName = cameraName;
        var language = UiLanguage.Current;
        var root = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        var box = new Grid { Width = 340, Height = 340 };
        camera = new CameraView { Mode = CameraMode.Photo };
        box.Children.Add(camera);
        still = new Image { Stretch = Stretch.UniformToFill, Visibility = Visibility.Collapsed, FlowDirection = FlowDirection.LeftToRight };
        box.Children.Add(still);
        root.Children.Add(box);

        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 0) };
        takeButton = new Button { Margin = new Thickness(4, 0, 4, 0), MinWidth = 200 };
        ThemeAssist.SetIcon(takeButton, UiIcons.Camera);
        takeButton.Click += (_, _) => TakeOrRetake();
        buttons.Children.Add(takeButton);
        if (allowFile)
        {
            fileButton = new Button { Margin = new Thickness(4, 0, 4, 0), Content = CameraText.ChooseFile.For(language) };
            fileButton.SetResourceReference(StyleProperty, "Button.Secondary");
            ThemeAssist.SetIcon(fileButton, UiIcons.Upload);
            fileButton.Click += (_, _) => ChooseFile();
            buttons.Children.Add(fileButton);
        }

        root.Children.Add(buttons);
        sourceText = new TextBlock { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 340 };
        sourceText.SetResourceReference(StyleProperty, "Text.Caption");
        root.Children.Add(sourceText);
        errorText = new TextBlock { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 10, 0, 0), TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 340 };
        errorText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Bad");
        root.Children.Add(errorText);
        Content = root;
        ShowButton(language);
        Loaded += (_, _) => Start();
        Unloaded += (_, _) => Stop();
    }

    public string? CameraName { get; }

    /// <summary>The JPEG taken or made from the chosen file, or null.</summary>
    public byte[]? Photo { get; private set; }

    public bool Validate()
    {
        if (Photo is not null)
        {
            return true;
        }

        ShowError((allowFile ? CameraText.TakeOrChooseFirst : CameraText.TakePhotoFirst).For(UiLanguage.Current));
        return false;
    }

    /// <summary>Uses a chosen file's bytes as the photo (the file dialog's path, and the smoke screenshots). False when it cannot be used.</summary>
    public bool UseFile(byte[] file, string fileName)
    {
        ArgumentNullException.ThrowIfNull(file);
        var language = UiLanguage.Current;
        var problem = PhotoImage.Check(file);
        var jpeg = problem == PhotoFileProblem.None ? PhotoImage.ToSquareJpeg(file) : null;
        if (jpeg is null)
        {
            ShowError((problem == PhotoFileProblem.TooLarge ? CameraText.FileTooLarge : CameraText.FileNotPhoto).For(language));
            return false;
        }

        SetPhoto(jpeg, language);
        sourceText.Text = CameraText.FromFile.Format(language, Path.GetFileName(fileName));
        sourceText.Visibility = Visibility.Visible;
        return true;
    }

    private void Start()
    {
        if (sample)
        {
            camera.ShowSample();
            return;
        }

        CameraFeed.Shared.Acquire(this, CameraName, decodeQr: false);
        camera.Attach(CameraFeed.Shared);
        attached = true;
    }

    private void Stop()
    {
        if (attached)
        {
            camera.Detach();
            CameraFeed.Shared.Release(this);
            attached = false;
        }
    }

    private void TakeOrRetake()
    {
        var language = UiLanguage.Current;
        errorText.Visibility = Visibility.Collapsed;
        if (Photo is not null)
        {
            Photo = null;
            still.Visibility = Visibility.Collapsed;
            sourceText.Visibility = Visibility.Collapsed;
            ShowButton(language);
            return;
        }

        var jpeg = sample ? null : CameraFeed.Shared.CaptureSquareJpeg();
        if (jpeg is null)
        {
            ShowError(CameraText.NoCameraPicture.For(language));
            return;
        }

        SetPhoto(jpeg, language);
    }

    private void ChooseFile()
    {
        if (sample)
        {
            return;
        }

        var language = UiLanguage.Current;
        var dialog = new OpenFileDialog { Filter = CameraText.FileFilter.For(language), Multiselect = false };
        var owner = Window.GetWindow(this);
        if ((owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner)) != true)
        {
            return;
        }

        try
        {
            var info = new FileInfo(dialog.FileName);
            if (info.Length > PhotoImage.MaxFileBytes)
            {
                ShowError(CameraText.FileTooLarge.For(language));
                return;
            }

            UseFile(File.ReadAllBytes(dialog.FileName), dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowError(CameraText.FileNotRead.Format(language, ex.Message));
        }
    }

    private void SetPhoto(byte[] jpeg, AppLanguage language)
    {
        errorText.Visibility = Visibility.Collapsed;
        sourceText.Visibility = Visibility.Collapsed;
        Photo = jpeg;
        still.Source = Images.FromBytes(jpeg);
        still.Visibility = Visibility.Visible;
        ShowButton(language);
    }

    private void ShowError(string text)
    {
        errorText.Text = text;
        errorText.Visibility = Visibility.Visible;
    }

    private void ShowButton(AppLanguage language)
    {
        takeButton.Content = (Photo is null ? CameraText.TakePhoto : CameraText.Retake).For(language);
        takeButton.SetResourceReference(StyleProperty, Photo is null ? "Button.Primary" : "Button.Secondary");
    }
}
