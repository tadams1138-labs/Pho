using Markdig;

namespace Pho.Web.Help;

/// <summary>
/// The built-in help (SPEC.md F15): one Markdown text, embedded in the app, served raw to agents as
/// /llms.txt and rendered to HTML for the Help page, so the two can never drift apart. The text's
/// only variable part is the admin interface's absolute base address, which lets it state the
/// agent interface's full URL (F15.4) as well as its address relative to the base.
/// </summary>
public static class HelpDocument
{
    private const string BaseUrlToken = "{{BASE_URL}}";

    private static readonly Lazy<string> Source = new(() =>
    {
        using var stream = typeof(HelpDocument).Assembly.GetManifestResourceStream("Pho.Web.Help.help.md")
                           ?? throw new InvalidOperationException("The embedded help text is missing.");
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    });

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().Build();

    /// <summary>The help as Markdown, for an admin interface whose base address is <paramref name="baseUrl"/> (slash-terminated).</summary>
    public static string Markdown(string baseUrl) => Source.Value.Replace(BaseUrlToken, baseUrl);

    /// <summary>The same help rendered to HTML. Its links are relative, so they resolve against the page's base href.</summary>
    public static string Html(string baseUrl) => Markdig.Markdown.ToHtml(Markdown(baseUrl), Pipeline);

    /// <summary>The absolute, slash-terminated base address of the admin interface for <paramref name="request"/>, sub-path included.</summary>
    public static string BaseUrl(HttpRequest request) => $"{request.Scheme}://{request.Host}{request.PathBase}/";
}
