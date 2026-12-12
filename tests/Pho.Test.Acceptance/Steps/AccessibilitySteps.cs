using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Pho.Test.Acceptance.Support;
using Reqnroll;

namespace Pho.Test.Acceptance.Steps;

/// <summary>
/// Operable by assistive technology and browser agents (F14): names, tree structure,
/// announcements, page titles and the absence of hidden text.
/// </summary>
[Binding]
public sealed class AccessibilitySteps(PhoApp app, Screens ui)
{
    /// <summary>The admin pages a browser can open, by the name a scenario gives them.</summary>
    public static readonly IReadOnlyDictionary<string, string> Pages = new Dictionary<string, string>
    {
        ["stubs"] = "/",
        ["received-requests"] = "received",
        ["help"] = "help"
    };

    private string? _servedHtml;

    public static async Task<IReadOnlyList<(string Path, IDocument Document)>> ServedPages(PhoApp app)
    {
        var parser = new HtmlParser();
        var pages = new List<(string, IDocument)>();
        foreach (var path in Pages.Values)
            pages.Add((path, parser.ParseDocument(await app.Admin.GetStringAsync(path))));

        return pages;
    }

    // ---- names ---------------------------------------------------------------------------------

    [Then("every field and button on the stubs screen has a name")]
    public void StubsScreenNamed()
    {
        Accessibility.UnnamedControls(ui.Stubs.Nodes).Should().BeEmpty();
    }

    [Then("every field and button on the received-requests view has a name")]
    public void ReceivedNamed()
    {
        ui.Received.FindAll(".detail").Should().NotBeEmpty("an opened request's details should be part of the check");
        Accessibility.UnnamedControls(ui.Received.Nodes).Should().BeEmpty();
    }

    [Then("every field, button and link on every served page has a name")]
    public async Task ServedPagesNamed()
    {
        foreach (var (path, document) in await ServedPages(app))
            Accessibility.UnnamedControls([document.DocumentElement]).Should().BeEmpty("on {0}", path);
    }

    // ---- the tree ------------------------------------------------------------------------------

    [Then("the tree describes its rows as:")]
    public void TreeDescribes(DataTable table)
    {
        var tree = ui.Stubs.Find("[role=tree]");
        tree.GetAttribute("aria-label").Should().NotBeNullOrWhiteSpace("the tree needs a name");
        tree.Children.Should().OnlyContain(c => c.GetAttribute("role") == "treeitem", "a tree holds only tree items");

        var actual = tree.QuerySelectorAll("[role=treeitem]")
            .Select(row => (
                Screens.LabelOf(row),
                row.GetAttribute("aria-level") ?? "",
                row.GetAttribute("aria-expanded") switch { "true" => "yes", "false" => "no", _ => "" },
                row.GetAttribute("aria-selected") == "true" ? "yes" : "no"))
            .ToList();

        actual.Should().Equal(table.Rows.Select(r => (r["row"], r["level"], r["expanded"], r["selected"])));
    }

    [Then("""^the tree reports "([^"]*)" as the row the keyboard is on$""")]
    public void TreeReportsActive(string label)
        => ui.Stubs.Find("[role=tree]").GetAttribute("aria-activedescendant").Should().Be(ui.Row(label).Id);

    // ---- announcements -------------------------------------------------------------------------

    [Then("""^the screen announces "([^"]*)"$""")]
    public void Announces(string message)
    {
        var region = ui.Stubs.Find("[role=status]");
        region.GetAttribute("aria-live").Should().Be("polite");
        Screens.Text(region).Should().Be(message);
        _announcementSeen = Announcement();
    }

    private string? _announcementSeen;

    [Then("""^the screen announces "([^"]*)" again$""")]
    public void AnnouncesAgain(string message)
    {
        var previous = _announcementSeen;
        Announces(message);
        // A screen reader repeats a live region only when its content is replaced, so the same
        // words must arrive as a new announcement, not as an unchanged element.
        Announcement().Should().NotBeNull().And.NotBe(previous);
    }

    private string? Announcement()
        => ui.Stubs.Find("[role=status]").QuerySelector("[data-announcement]")?.GetAttribute("data-announcement");

    [Then("the screen announces nothing")]
    public void AnnouncesNothing() => Screens.Text(ui.Stubs.Find("[role=status]")).Should().BeEmpty();

    [Then("the failure is announced only once")]
    public void AnnouncedOnce() => Screens.Text(ui.Stubs.Find("[role=status]")).Should().BeEmpty();

    [Then("the stubs screen, with the editor and the delete confirmation open, contains no hidden text")]
    public void StubsScreenNoHiddenText()
    {
        ui.EditorIsOpen.Should().BeTrue();
        ui.DeletePrompt.Should().NotBeNull();
        Accessibility.HiddenText(ui.Stubs.Nodes).Should().BeEmpty();
    }

    [Then("the editor's messages are read out as soon as they appear")]
    public void EditorMessagesAlert()
    {
        var errors = ui.Stubs.Find(".errors");
        errors.GetAttribute("role").Should().Be("alert");
        Screens.Text(errors).Should().NotBeEmpty();
    }

    [Then("the import error is read out as soon as it appears")]
    public void ImportErrorAlert()
        => ui.Stubs.FindAll("[role=alert]").Select(Screens.Text).Should().Contain(t => t.StartsWith("Import failed"));

    // ---- titles --------------------------------------------------------------------------------

    [When("^a browser opens the (stubs|received-requests|help) page$")]
    public async Task OpenPage(string view) => _servedHtml = await app.Admin.GetStringAsync(Pages[view]);

    [Then("""^the page title is "([^"]*)"$""")]
    public void PageTitle(string title)
    {
        if (_servedHtml is not null)
        {
            new HtmlParser().ParseDocument(_servedHtml).QuerySelectorAll("title").Select(t => t.TextContent)
                .Should().Equal(title);
            return;
        }

        // The title of an interactive screen, as the page's head shows it after the latest render.
        var head = app.Ui.Render<HeadOutlet>();
        head.WaitForAssertion(() => head.Find("title").TextContent.Should().Be(title));
    }

    // ---- hidden text ---------------------------------------------------------------------------

    [Then("no served page contains hidden text, hidden comments or instructions in its metadata")]
    public async Task NoHiddenText()
    {
        foreach (var (path, document) in await ServedPages(app))
            Accessibility.HiddenText([document]).Should().BeEmpty("on {0}", path);
    }
}
