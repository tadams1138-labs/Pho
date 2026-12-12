using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace Pho.Test.Acceptance.Support;

/// <summary>
/// Focused accessibility checks over rendered markup — the subset of what an automated checker
/// such as axe-core would report that matters to a screen reader or a browser agent reading the
/// accessibility tree: controls without a name, and text a person cannot see.
/// </summary>
public static partial class Accessibility
{
    /// <summary>Describes every field, button and link in <paramref name="roots"/> that has no accessible name.</summary>
    public static IReadOnlyList<string> UnnamedControls(IEnumerable<INode> roots)
    {
        var elements = roots.OfType<IElement>().ToList();
        var all = elements.SelectMany(e => e.QuerySelectorAll("*").Prepend(e)).ToList();
        var problems = new List<string>();

        foreach (var field in all.Where(e => e.LocalName is "input" or "select" or "textarea"))
        {
            if (field.GetAttribute("type") == "hidden") continue;
            if (!FieldHasName(field, all)) problems.Add($"field without a label: {Describe(field)}");
        }

        foreach (var control in all.Where(e => e.LocalName == "button" || (e.LocalName == "a" && e.HasAttribute("href")) || e.GetAttribute("role") == "button"))
        {
            if (!HasOwnName(control, all) && !HasWords(control.TextContent))
                problems.Add($"{control.LocalName} without a name: {Describe(control)}");
        }

        return problems;
    }

    private static bool FieldHasName(IElement field, IReadOnlyList<IElement> all)
    {
        if (HasOwnName(field, all)) return true;
        if (field.Closest("label") is { } wrapping && HasWords(LabelText(wrapping))) return true;

        var id = field.Id;
        return !string.IsNullOrEmpty(id)
               && all.Where(e => e.LocalName == "label").Any(l => l.GetAttribute("for") == id && HasWords(LabelText(l)));
    }

    /// <summary>A label's own words — not the options of a list or the text of a box inside it.</summary>
    private static string LabelText(IElement label)
    {
        var text = label.TextContent;
        foreach (var inner in label.QuerySelectorAll("select, textarea"))
            text = text.Replace(inner.TextContent, "");

        return text;
    }

    private static bool HasOwnName(IElement element, IReadOnlyList<IElement> all)
    {
        if (HasWords(element.GetAttribute("aria-label"))) return true;

        var labelledBy = element.GetAttribute("aria-labelledby");
        return !string.IsNullOrWhiteSpace(labelledBy)
               && labelledBy.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                   .All(id => all.FirstOrDefault(e => e.Id == id) is { } label && HasWords(label.TextContent));
    }

    /// <summary>Describes every piece of text in <paramref name="document"/> that a person looking at the page cannot see.</summary>
    public static IReadOnlyList<string> HiddenText(IDocument document)
    {
        var problems = new List<string>();

        foreach (var element in document.All)
        {
            if (!HasWords(element.TextContent)) continue;

            var hidden = element.HasAttribute("hidden")
                         || element.GetAttribute("aria-hidden") == "true"
                         || HiddenStyle().IsMatch(element.GetAttribute("style") ?? "")
                         || element.ClassList.Any(c => c is "sr-only" or "visually-hidden" or "hidden");
            if (hidden) problems.Add($"hidden element: {Describe(element)}");
        }

        foreach (var comment in Comments(document))
        {
            var text = comment.TextContent.Trim();
            // Blazor's own render markers carry no prose.
            if (text.StartsWith("Blazor", StringComparison.Ordinal) || !HasWords(text)) continue;
            problems.Add($"comment: <!--{text}-->");
        }

        foreach (var meta in document.QuerySelectorAll("meta"))
        {
            if (meta.HasAttribute("charset") || meta.GetAttribute("name") == "viewport") continue;
            problems.Add($"metadata: {meta.OuterHtml}");
        }

        return problems;
    }

    private static IEnumerable<INode> Comments(INode node)
    {
        foreach (var child in node.ChildNodes)
        {
            if (child.NodeType == NodeType.Comment) yield return child;
            foreach (var nested in Comments(child)) yield return nested;
        }
    }

    private static bool HasWords(string? text) => text is not null && Words().IsMatch(text);

    private static string Describe(IElement element)
    {
        var html = element.OuterHtml;
        return html.Length > 160 ? html[..160] + "…" : html;
    }

    [GeneratedRegex(@"[\p{L}\p{N}]")]
    private static partial Regex Words();

    [GeneratedRegex(@"display\s*:\s*none|visibility\s*:\s*hidden|font-size\s*:\s*0|opacity\s*:\s*0(?![.\d])", RegexOptions.IgnoreCase)]
    private static partial Regex HiddenStyle();
}
