using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Pho.Test.Acceptance.Support;
using Reqnroll;

namespace Pho.Test.Acceptance.Steps;

/// <summary>Built-in help (F15): the help page, its copy for agents, and its pointer to the agent interface.</summary>
[Binding]
public sealed class HelpSteps(PhoApp app, MockSteps mock)
{
    /// <summary>Where agents look for a site's Markdown help, by the llms.txt convention.</summary>
    private const string AgentHelpPath = "llms.txt";

    private IDocument? _page;
    private HttpResponseMessage? _agentResponse;
    private string _agentHelp = "";

    [Then("every served page links to the help")]
    public async Task EveryPageLinksToHelp()
    {
        foreach (var (path, document) in await AccessibilitySteps.ServedPages(app))
            document.QuerySelectorAll("nav a").Select(a => (Screens.Text(a), a.GetAttribute("href")))
                .Should().Contain(("Help", "help"), "on {0}", path);
    }

    [When("I open the help page")]
    public async Task OpenHelp() => _page = new HtmlParser().ParseDocument(await app.Admin.GetStringAsync("help"));

    private IDocument Page => _page ?? throw new InvalidOperationException("The help page has not been opened.");

    private IReadOnlyList<string> PageHeadings
        => Page.QuerySelectorAll(".help h1, .help h2, .help h3").Select(Screens.Text).ToList();

    [Then("the help covers:")]
    public void Covers(DataTable table)
        => PageHeadings.Should().Contain(table.Rows.Select(r => r["topic"]));

    [Then("""^the help page shows the agent interface at "([^"]*)"$""")]
    public void PageShowsAgentInterface(string url)
        => Screens.Text(Page.QuerySelector(".help")!).Should().Contain(url);

    // ---- the copy for agents -----------------------------------------------------------------

    private async Task ReadAgentHelp(HttpRequestMessage request)
    {
        _agentResponse = await app.Admin.SendAsync(request);
        _agentResponse.EnsureSuccessStatusCode();
        _agentHelp = await _agentResponse.Content.ReadAsStringAsync();
    }

    [When("an agent reads the help published for agents")]
    public Task ReadForAgents() => ReadAgentHelp(new HttpRequestMessage(HttpMethod.Get, "/" + AgentHelpPath));

    [When("""^an agent reads the help published for agents through a proxy that serves Pho under "([^"]*)"$""")]
    public Task ReadThroughProxy(string prefix)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/" + AgentHelpPath);
        request.Headers.Add("X-Forwarded-Prefix", prefix);

        return ReadAgentHelp(request);
    }

    [When("""^an agent reads the help published for agents at "([^"]*)"$""")]
    public Task ReadAt(string prefix)
        => ReadAgentHelp(new HttpRequestMessage(HttpMethod.Get, prefix.TrimEnd('/') + "/" + AgentHelpPath));

    [Then("the help for agents is plain Markdown text")]
    public void IsMarkdown()
    {
        var type = _agentResponse!.Content.Headers.ContentType!;
        type.MediaType.Should().Be("text/markdown");
        type.CharSet.Should().Be("utf-8");
        _agentHelp.Should().StartWith("# ").And.NotContain("<html");
    }

    [Then("agents are told not to keep a stale copy")]
    public void NotCached() => _agentResponse!.Headers.CacheControl!.NoStore.Should().BeTrue();

    [Then("it has the same content as the help page")]
    public async Task SameAsPage()
    {
        await OpenHelp();
        var markdownHeadings = Regex.Matches(_agentHelp, @"^#{1,3} (.+)$", RegexOptions.Multiline)
            .Select(m => m.Groups[1].Value.Trim().Replace("`", ""))
            .ToList();

        markdownHeadings.Should().NotBeEmpty();
        PageHeadings.Should().Equal(markdownHeadings);

        // Every link in the Markdown is a link on the page, and vice versa.
        var markdownLinks = Regex.Matches(_agentHelp, @"\]\(([^)]+)\)").Select(m => m.Groups[1].Value).ToList();
        Page.QuerySelectorAll(".help a").Select(a => a.GetAttribute("href")).Should().Equal(markdownLinks);
    }

    [Then("""^the help names the agent interface at "([^"]*)"$""")]
    public void NamesAgentInterface(string url) => _agentHelp.Should().Contain(url);

    [Then("it says the agent interface is relative to the admin interface's address")]
    public void SaysRelative() => _agentHelp.Should().MatchRegex(@"`mcp`[^\n]*relative to");

    [When("a client asks the mock surface for the help published for agents")]
    public Task AskMock() => mock.Send("GET", "/" + AgentHelpPath);
}
