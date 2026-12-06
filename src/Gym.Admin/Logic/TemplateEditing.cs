using Gym.Admin.Pages;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;

namespace Gym.Admin.Logic;

/// <summary>A text box's text with its selection after an edit.</summary>
public readonly record struct TextEdit(string Text, int SelectionStart, int SelectionLength);

/// <summary>
/// The document editor's text tools (H3, docs/PLAN.md "Documents and contracts (H3)"): insert a placeholder at the caret,
/// make the selection bold (<c>**text**</c>), make the selected lines bullets ("- "), and the checks the editor shows
/// (unknown placeholders, unsaved changes, the size limits). No WPF: the editor control calls these.
/// </summary>
public static class TemplateEditing
{
    public const string BulletPrefix = "- ";

    private const string BoldMarker = "**";

    /// <summary>The text written for a placeholder: <c>{{staff.name}}</c>.</summary>
    public static string Placeholder(string key) => "{{" + key + "}}";

    /// <summary>Puts <paramref name="insert"/> in place of the selection; the caret goes after it.</summary>
    public static TextEdit Insert(string? text, int start, int length, string insert)
    {
        ArgumentNullException.ThrowIfNull(insert);
        text ??= "";
        (start, length) = Clamp(text, start, length);
        return new TextEdit(text[..start] + insert + text[(start + length)..], start + insert.Length, 0);
    }

    /// <summary>
    /// Bold: wraps the selected words in <c>**</c> (each line on its own: bold never crosses a line), or takes the markers
    /// away when the selection is bold already. Without a selection it puts <c>****</c> with the caret in the middle.
    /// </summary>
    public static TextEdit Bold(string? text, int start, int length)
    {
        text ??= "";
        (start, length) = Clamp(text, start, length);
        var selected = text.Substring(start, length);

        // Already bold: the markers are inside the selection or just outside it.
        if (selected.Length >= 4 && selected.StartsWith(BoldMarker, StringComparison.Ordinal) && selected.EndsWith(BoldMarker, StringComparison.Ordinal)
            && !selected.Contains('\n', StringComparison.Ordinal))
        {
            var inner = selected[2..^2];
            return new TextEdit(text[..start] + inner + text[(start + length)..], start, inner.Length);
        }

        if (length > 0 && start >= 2 && start + length + 2 <= text.Length
            && string.CompareOrdinal(text, start - 2, BoldMarker, 0, 2) == 0 && string.CompareOrdinal(text, start + length, BoldMarker, 0, 2) == 0)
        {
            return new TextEdit(text[..(start - 2)] + selected + text[(start + length + 2)..], start - 2, length);
        }

        if (selected.Trim().Length == 0)
        {
            var empty = Insert(text, start, length, BoldMarker + BoldMarker);
            return empty with { SelectionStart = start + 2 };
        }

        // Each line of the selection: the words (not the spaces around them, nor a bullet) between markers.
        var lines = selected.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var body = line.Trim();
            if (body.Length == 0)
            {
                continue;
            }

            var lead = line.Length - line.TrimStart().Length;
            var prefix = "";
            if (body.StartsWith(BulletPrefix, StringComparison.Ordinal) || body.StartsWith("• ", StringComparison.Ordinal))
            {
                prefix = body[..2];
                body = body[2..].TrimStart();
                if (body.Length == 0)
                {
                    continue;
                }
            }

            var trail = line.Length - line.TrimEnd().Length;
            lines[i] = line[..lead] + prefix + BoldMarker + body + BoldMarker + line[(line.Length - trail)..];
        }

        var replaced = string.Join('\n', lines);
        return new TextEdit(text[..start] + replaced + text[(start + length)..], start, replaced.Length);
    }

    /// <summary>
    /// Bullets: every line the selection touches starts with "- "; when all of them are bullets already, the "- " goes
    /// away (a toggle). Empty lines stay as they are. The whole lines stay selected.
    /// </summary>
    public static TextEdit Bullet(string? text, int start, int length)
    {
        text ??= "";
        (start, length) = Clamp(text, start, length);
        var first = start == 0 ? 0 : text.LastIndexOf('\n', start - 1) + 1;
        var endAt = length > 0 && text[start + length - 1] == '\n' ? start + length - 1 : start + length;
        var last = text.IndexOf('\n', endAt);
        if (last < 0)
        {
            last = text.Length;
        }

        var lines = text[first..last].Split('\n');
        var filled = lines.Where(l => l.Trim().Length > 0).ToList();
        var allBullets = filled.Count > 0 && filled.All(IsBullet);
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.Trim().Length == 0 && lines.Length > 1)
            {
                continue;
            }

            var lead = line.Length - line.TrimStart().Length;
            var body = line.TrimStart();
            lines[i] = allBullets
                ? line[..lead] + body[2..].TrimStart()
                : IsBullet(body) ? line : line[..lead] + BulletPrefix + body;
        }

        var replaced = string.Join('\n', lines);
        var result = text[..first] + replaced + text[last..];
        return length == 0 ? new TextEdit(result, first + replaced.Length, 0) : new TextEdit(result, first, replaced.Length);
    }

    /// <summary>A line that prints as a bullet ("- " or "• ").</summary>
    public static bool IsBullet(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var body = line.TrimStart();
        return body.StartsWith(BulletPrefix, StringComparison.Ordinal) || body.StartsWith("• ", StringComparison.Ordinal);
    }

    /// <summary>The placeholder keys in the sections that the system does not know (they print as written).</summary>
    public static IReadOnlyList<string> Unknown(IEnumerable<DocumentSection> sections) =>
        DocumentText.KeysIn(sections).Where(k => !DocumentPlaceholders.Keys.Contains(k)).ToList();

    /// <summary>The sections as the server keeps them: trimmed, "\n" line ends, empty sections left out.</summary>
    public static IReadOnlyList<DocumentSection> Tidy(IEnumerable<DocumentSection> sections) =>
        sections
            .Select(s => new DocumentSection((s.Title ?? "").Trim(), (s.Body ?? "").Replace("\r\n", "\n", StringComparison.Ordinal).Trim()))
            .Where(s => s.Title.Length > 0 || s.Body.Length > 0)
            .ToList();

    /// <summary>True when the two texts save the same (no new version would be made).</summary>
    public static bool Same(IEnumerable<DocumentSection> a, IEnumerable<DocumentSection> b) => Tidy(a).SequenceEqual(Tidy(b));

    /// <summary>
    /// What stops a save, checked before sending (the server checks the same, <c>invalid_template</c>): both names, at
    /// most 100 sections per language, a title up to 200 characters and a text up to 20,000. Null when it can be saved.
    /// </summary>
    public static LocalText? Problem(string? nameEn, string? nameAr, IReadOnlyList<DocumentSection> ar, IReadOnlyList<DocumentSection> en)
    {
        ArgumentNullException.ThrowIfNull(ar);
        ArgumentNullException.ThrowIfNull(en);
        if (string.IsNullOrWhiteSpace(nameEn) || string.IsNullOrWhiteSpace(nameAr))
        {
            return TemplatesText.NamesRequired;
        }

        if (nameEn.Trim().Length > DocumentTemplate.NameMaxLength || nameAr.Trim().Length > DocumentTemplate.NameMaxLength)
        {
            return TemplatesText.NameTooLong;
        }

        if (Tidy(ar).Count == 0 || Tidy(en).Count == 0)
        {
            return TemplatesText.TextRequired;
        }

        return ar.Concat(en).Any(s => (s.Title ?? "").Trim().Length > DocumentText.MaxTitleLength || (s.Body ?? "").Trim().Length > DocumentText.MaxBodyLength)
            || Tidy(ar).Count > DocumentText.MaxSections || Tidy(en).Count > DocumentText.MaxSections
            ? TemplatesText.TooLong
            : null;
    }

    /// <summary>Moves the item at <paramref name="index"/> by <paramref name="delta"/> places (stays in the list).</summary>
    public static IReadOnlyList<T> Move<T>(IReadOnlyList<T> items, int index, int delta)
    {
        ArgumentNullException.ThrowIfNull(items);
        var list = items.ToList();
        if (index < 0 || index >= list.Count)
        {
            return list;
        }

        var target = Math.Clamp(index + delta, 0, list.Count - 1);
        var item = list[index];
        list.RemoveAt(index);
        list.Insert(target, item);
        return list;
    }

    private static (int Start, int Length) Clamp(string text, int start, int length)
    {
        start = Math.Clamp(start, 0, text.Length);
        length = Math.Clamp(length, 0, text.Length - start);
        return (start, length);
    }
}
