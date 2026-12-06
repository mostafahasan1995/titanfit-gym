using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Gym.Admin.Logic;
using Gym.Admin.Pages;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;

namespace Gym.Admin.Controls;

/// <summary>
/// The section editor of a document (H3), made simple for the owner: the text is a list of sections, each a title and a
/// body (one paragraph per line, a line starting with "- " is a bullet, <c>**words**</c> are bold). Each section can move
/// up or down or be removed; "Add section" adds one at the end. The toolbar makes the selection bold or a bullet list,
/// and "Insert a value" opens chips with plain names ("Employee's full name") that put the placeholder
/// (<c>{{staff.name}}</c>) at the caret. Keys the system does not know are listed in an amber note. Both languages are
/// kept; <see cref="TextLanguage"/> shows one (right to left for Arabic).
/// </summary>
public sealed class DocumentTextEditor : UserControl
{
    private readonly Dictionary<DocumentLanguage, SectionList> lists = new();
    private readonly StackPanel listsHost = new();
    private readonly Border chipsBox;
    private readonly StackPanel chipsPanel = new();
    private readonly Button insertButton;
    private readonly Border unknownBox;
    private readonly TextBlock unknownText;
    private readonly Button addButton;
    private DocumentLanguage language = DocumentLanguage.Ar;
    private TextBox? lastBox;
    private bool readOnly;
    private bool loading;

    public DocumentTextEditor()
    {
        lists[DocumentLanguage.Ar] = new SectionList(this, FlowDirection.RightToLeft);
        lists[DocumentLanguage.En] = new SectionList(this, FlowDirection.LeftToRight);
        listsHost.Children.Add(lists[DocumentLanguage.Ar].Panel);
        listsHost.Children.Add(lists[DocumentLanguage.En].Panel);

        // Toolbar: bold, bullet, insert a value; the buttons keep the focus in the text being edited.
        var bold = ToolButton(TemplatesText.Bold, null, (_, _) => Apply(TemplateEditing.Bold));
        bold.FontWeight = FontWeights.ExtraBold;
        bold.ToolTip = TemplatesText.BoldHint.Current;
        var bullet = ToolButton(TemplatesText.Bullet, null, (_, _) => Apply(TemplateEditing.Bullet));
        bullet.ToolTip = TemplatesText.BulletHint.Current;
        insertButton = ToolButton(TemplatesText.InsertValue, DocumentIcons.Braces, (_, _) => PlaceholdersOpen = !PlaceholdersOpen);
        var toolbar = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        toolbar.Children.Add(bold);
        toolbar.Children.Add(bullet);
        toolbar.Children.Add(insertButton);
        var tip = new TextBlock { Text = TemplatesText.ToolbarHint.Current, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 360 };
        tip.SetResourceReference(StyleProperty, "Text.Caption");
        toolbar.Children.Add(tip);

        chipsBox = new Border { Child = chipsPanel, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 0, 12), Padding = new Thickness(14, 10, 14, 6) };
        chipsBox.SetResourceReference(StyleProperty, "Card.Inset");

        unknownText = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(10, 0, 0, 0) };
        unknownText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Warning");
        var unknownIcon = new Icon { Data = UiIcons.Alert, Size = 18, VerticalAlignment = VerticalAlignment.Top };
        unknownIcon.SetResourceReference(Icon.ForegroundProperty, "Brush.Warning");
        DockPanel.SetDock(unknownIcon, Dock.Left);
        var unknownLine = new DockPanel();
        unknownLine.Children.Add(unknownIcon);
        unknownLine.Children.Add(unknownText);
        unknownBox = new Border
        {
            Child = unknownLine,
            Visibility = Visibility.Collapsed,
            CornerRadius = new CornerRadius(14),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 8, 12, 8),
            Margin = new Thickness(0, 0, 0, 12),
        };
        unknownBox.SetResourceReference(Border.BackgroundProperty, "Brush.WarningSoft");
        unknownBox.SetResourceReference(Border.BorderBrushProperty, "Brush.WarningLine");

        addButton = new Button { Content = TemplatesText.AddSection.Current, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 4) };
        addButton.SetResourceReference(StyleProperty, "Button.Secondary");
        ThemeAssist.SetIcon(addButton, UiIcons.Plus);
        addButton.Click += (_, _) => AddSection();

        var root = new StackPanel();
        root.Children.Add(toolbar);
        root.Children.Add(chipsBox);
        root.Children.Add(unknownBox);
        root.Children.Add(listsHost);
        root.Children.Add(addButton);
        Content = root;
        ShowLanguage();
    }

    /// <summary>Raised after any change of the text (typing, a tool, a section added, moved or removed).</summary>
    public event EventHandler? TextEdited;

    public IReadOnlyList<DocumentSection> SectionsAr => lists[DocumentLanguage.Ar].Sections;

    public IReadOnlyList<DocumentSection> SectionsEn => lists[DocumentLanguage.En].Sections;

    public IReadOnlyList<DocumentSection> Sections(DocumentLanguage of) => lists[of].Sections;

    /// <summary>The language on screen.</summary>
    public DocumentLanguage TextLanguage
    {
        get => language;
        set
        {
            language = value;
            lastBox = null;
            ShowLanguage();
        }
    }

    /// <summary>The chips of "Insert a value" are shown.</summary>
    public bool PlaceholdersOpen
    {
        get => chipsBox.Visibility == Visibility.Visible;
        set
        {
            chipsBox.Visibility = value && !readOnly ? Visibility.Visible : Visibility.Collapsed;
            insertButton.Content = (value ? TemplatesText.HideValues : TemplatesText.InsertValue).Current;
        }
    }

    /// <summary>Read only (no permission to edit): the text shows, nothing changes it.</summary>
    public bool IsReadOnly
    {
        get => readOnly;
        set
        {
            readOnly = value;
            foreach (var list in lists.Values)
            {
                list.SetReadOnly(value);
            }

            addButton.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
            ((FrameworkElement)((StackPanel)Content).Children[0]).Visibility = value ? Visibility.Collapsed : Visibility.Visible;
            PlaceholdersOpen = PlaceholdersOpen && !value;
        }
    }

    /// <summary>Puts the text of both languages in and the placeholder chips of <paramref name="groups"/>.</summary>
    public void Load(IReadOnlyList<DocumentSection> ar, IReadOnlyList<DocumentSection> en, IEnumerable<PlaceholderInfo> placeholders, IReadOnlyList<string> groups)
    {
        ArgumentNullException.ThrowIfNull(ar);
        ArgumentNullException.ThrowIfNull(en);
        loading = true;
        lists[DocumentLanguage.Ar].Load(ar);
        lists[DocumentLanguage.En].Load(en);
        loading = false;
        lastBox = null;
        BuildChips(placeholders, groups);
        ShowUnknown();
    }

    /// <summary>Puts <c>{{key}}</c> where the caret is (the last text box used; else the end of the last section).</summary>
    public void InsertPlaceholder(string key) =>
        Apply((text, start, length) => TemplateEditing.Insert(text, start, length, TemplateEditing.Placeholder(key)));

    public void AddSection()
    {
        var box = lists[language].Add(new DocumentSection("", ""));
        box.Focus();
        Edited();
    }

    /// <summary>Smoke screenshots and tests: selects <paramref name="text"/> in the body of section <paramref name="index"/>.</summary>
    public void SelectInBody(int index, string text)
    {
        var box = lists[language].Body(index);
        if (box is null)
        {
            return;
        }

        var at = box.Text.IndexOf(text, StringComparison.Ordinal);
        box.Select(Math.Max(0, at), at < 0 ? 0 : text.Length);
        lastBox = box;
    }

    /// <summary>Smoke screenshots: changes the body of section <paramref name="index"/> like typing would.</summary>
    public void SetBodyForSmoke(int index, string body)
    {
        if (lists[language].Body(index) is { } box)
        {
            box.Text = body;
            box.Select(body.Length, 0);
            lastBox = box;
        }
    }

    /// <summary>Smoke screenshots: makes the selection bold / a bullet list.</summary>
    public void BoldForSmoke() => Apply(TemplateEditing.Bold);

    public void BulletForSmoke() => Apply(TemplateEditing.Bullet);

    private void Apply(Func<string?, int, int, TextEdit> edit)
    {
        if (readOnly)
        {
            return;
        }

        var box = lastBox ?? lists[language].LastBody() ?? lists[language].Add(new DocumentSection("", ""));
        var result = edit(box.Text, box.SelectionStart, box.SelectionLength);
        box.Text = result.Text;
        box.Select(result.SelectionStart, result.SelectionLength);
        box.Focus();
        lastBox = box;
        Edited();
    }

    private void Edited()
    {
        if (loading)
        {
            return;
        }

        ShowUnknown();
        TextEdited?.Invoke(this, EventArgs.Empty);
    }

    private void ShowLanguage()
    {
        lists[DocumentLanguage.Ar].Panel.Visibility = language == DocumentLanguage.Ar ? Visibility.Visible : Visibility.Collapsed;
        lists[DocumentLanguage.En].Panel.Visibility = language == DocumentLanguage.En ? Visibility.Visible : Visibility.Collapsed;
        ShowUnknown();
    }

    private void ShowUnknown()
    {
        var unknown = TemplateEditing.Unknown(SectionsAr.Concat(SectionsEn));
        unknownBox.Visibility = unknown.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        unknownText.Text = TemplatesText.UnknownValues.Format(UiLanguage.Current, string.Join("  ", unknown.Select(TemplateEditing.Placeholder)));
    }

    private void BuildChips(IEnumerable<PlaceholderInfo> placeholders, IReadOnlyList<string> groups)
    {
        chipsPanel.Children.Clear();
        var current = UiLanguage.Current;
        var intro = new TextBlock { Text = TemplatesText.ChipsIntro.For(current), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
        intro.SetResourceReference(StyleProperty, "Text.Caption");
        chipsPanel.Children.Add(intro);
        foreach (var (group, items) in DocumentPreview.Chips(placeholders, groups))
        {
            var heading = new TextBlock { Text = DocumentPreview.GroupName(group).For(current), Margin = new Thickness(0, 6, 0, 4) };
            heading.SetResourceReference(StyleProperty, "Text.Label");
            chipsPanel.Children.Add(heading);
            var wrap = new WrapPanel();
            foreach (var item in items)
            {
                var chip = new Button
                {
                    Content = DocumentPreview.Label(item, current),
                    Focusable = false,
                    MinHeight = 36,
                    Height = 36,
                    Padding = new Thickness(12, 0, 12, 0),
                    FontSize = 13,
                    Margin = new Thickness(0, 0, 8, 8),
                    ToolTip = TemplatesText.ChipTip.Format(
                        current, TemplateEditing.Placeholder(item.Key), current == AppLanguage.Arabic ? item.ExampleAr : item.ExampleEn),
                };
                chip.SetResourceReference(StyleProperty, "Button.Tinted");
                ThemeAssist.SetCornerRadius(chip, new CornerRadius(18));
                var key = item.Key;
                chip.Click += (_, _) => InsertPlaceholder(key);
                wrap.Children.Add(chip);
            }

            chipsPanel.Children.Add(wrap);
        }
    }

    private static Button ToolButton(LocalText text, Geometry? icon, RoutedEventHandler click)
    {
        var button = new Button
        {
            Content = text.Current,
            Focusable = false,
            MinHeight = 40,
            Height = 40,
            Padding = new Thickness(14, 0, 14, 0),
            FontSize = 14,
            Margin = new Thickness(0, 0, 8, 6),
        };
        button.SetResourceReference(StyleProperty, "Button.Secondary");
        if (icon is not null)
        {
            ThemeAssist.SetIcon(button, icon);
        }

        button.Click += click;
        return button;
    }

    /// <summary>The sections of one language: a card per section (number, title, body, move up / down, remove).</summary>
    private sealed class SectionList(DocumentTextEditor owner, FlowDirection direction)
    {
        private readonly List<(Border Card, TextBox Title, TextBox Body)> cards = [];

        public StackPanel Panel { get; } = new() { FlowDirection = direction };

        public IReadOnlyList<DocumentSection> Sections => cards.Select(c => new DocumentSection(c.Title.Text, c.Body.Text)).ToList();

        public void Load(IReadOnlyList<DocumentSection> sections)
        {
            cards.Clear();
            Panel.Children.Clear();
            foreach (var section in sections)
            {
                Add(section);
            }
        }

        public TextBox Add(DocumentSection section)
        {
            var title = new TextBox { Text = section.Title, MaxLength = DocumentText.MaxTitleLength, FontWeight = FontWeights.SemiBold };
            ThemeAssist.SetPlaceholder(title, TemplatesText.SectionTitleHint.Current);
            var body = new TextBox
            {
                Text = section.Body,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                MinHeight = 96,
                MaxLength = DocumentText.MaxBodyLength,
                VerticalContentAlignment = VerticalAlignment.Top,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Margin = new Thickness(0, 8, 0, 0),
            };
            ThemeAssist.SetPlaceholder(body, TemplatesText.SectionBodyHint.Current);
            foreach (var box in new[] { title, body })
            {
                box.GotKeyboardFocus += (_, _) => owner.lastBox = box;
                box.TextChanged += (_, _) => owner.Edited();
                box.PreviewMouseWheel += PassWheel;
            }

            var number = new TextBlock { FontWeight = FontWeights.Bold, FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            number.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Accent");
            var badge = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Child = number, Margin = new Thickness(0, 0, 10, 0), BorderThickness = new Thickness(1) };
            badge.SetResourceReference(Border.BackgroundProperty, "Brush.AccentSoft");
            badge.SetResourceReference(Border.BorderBrushProperty, "Brush.AccentLine");
            DockPanel.SetDock(badge, Dock.Left);

            var tools = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) };
            DockPanel.SetDock(tools, Dock.Right);
            var head = new DockPanel();
            head.Children.Add(badge);
            head.Children.Add(tools);
            head.Children.Add(title);

            var content = new StackPanel();
            content.Children.Add(head);
            content.Children.Add(body);
            var card = new Border { Child = content, Margin = new Thickness(0, 0, 0, 10), Padding = new Thickness(12, 10, 12, 12) };
            card.SetResourceReference(FrameworkElement.StyleProperty, "Card.Inset");

            tools.Children.Add(Tool(UiIcons.ChevronUp, TemplatesText.MoveUp, () => Move(card, -1)));
            tools.Children.Add(Tool(UiIcons.ChevronDown, TemplatesText.MoveDown, () => Move(card, 1)));
            tools.Children.Add(Tool(UiIcons.Trash, TemplatesText.RemoveSection, () => Remove(card)));

            cards.Add((card, title, body));
            Panel.Children.Add(card);
            Renumber();
            return body;
        }

        public TextBox? Body(int index) => index >= 0 && index < cards.Count ? cards[index].Body : null;

        public TextBox? LastBody() => cards.Count > 0 ? cards[^1].Body : null;

        public void SetReadOnly(bool value)
        {
            foreach (var (card, title, body) in cards)
            {
                title.IsReadOnly = value;
                body.IsReadOnly = value;
                if (((StackPanel)card.Child).Children[0] is DockPanel head && head.Children[1] is StackPanel tools)
                {
                    tools.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
                }
            }
        }

        private Button Tool(Geometry icon, LocalText tip, Action click)
        {
            var button = new Button { ToolTip = tip.Current, Margin = new Thickness(4, 0, 0, 0), Width = 40, Height = 40, MinHeight = 40, MinWidth = 40 };
            button.SetResourceReference(FrameworkElement.StyleProperty, "Button.Icon");
            ThemeAssist.SetIcon(button, icon);
            button.Click += (_, _) => click();
            return button;
        }

        private void Move(Border card, int delta)
        {
            var index = cards.FindIndex(c => ReferenceEquals(c.Card, card));
            var moved = TemplateEditing.Move(cards, index, delta);
            cards.Clear();
            cards.AddRange(moved);
            Panel.Children.Clear();
            foreach (var c in cards)
            {
                Panel.Children.Add(c.Card);
            }

            Renumber();
            owner.Edited();
        }

        private void Remove(Border card)
        {
            var index = cards.FindIndex(c => ReferenceEquals(c.Card, card));
            if (index < 0)
            {
                return;
            }

            if (ReferenceEquals(owner.lastBox, cards[index].Title) || ReferenceEquals(owner.lastBox, cards[index].Body))
            {
                owner.lastBox = null;
            }

            cards.RemoveAt(index);
            Panel.Children.Remove(card);
            Renumber();
            owner.Edited();
        }

        private void Renumber()
        {
            for (var i = 0; i < cards.Count; i++)
            {
                if (((StackPanel)cards[i].Card.Child).Children[0] is DockPanel head && head.Children[0] is Border { Child: TextBlock number })
                {
                    number.Text = (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
            }
        }

        /// <summary>The page scrolls over a text box (a body grows with its text and never scrolls by itself).</summary>
        private static void PassWheel(object sender, MouseWheelEventArgs e)
        {
            if (e.Handled || sender is not UIElement box || VisualTreeHelper.GetParent(box) is not UIElement parent)
            {
                return;
            }

            e.Handled = true;
            parent.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = UIElement.MouseWheelEvent, Source = sender });
        }
    }
}
