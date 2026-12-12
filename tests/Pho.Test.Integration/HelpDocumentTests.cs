using FluentAssertions;
using Pho.Web.Help;
using Xunit;

namespace Pho.Test.Integration;

public class HelpDocumentTests
{
    [Fact]
    public void Raw_html_in_the_help_text_is_escaped_rather_than_passed_through()
        => HelpDocument.ToHtml("Text <script>alert(1)</script>").Should().NotContain("<script>");

    [Fact]
    public void The_help_page_renders_the_embedded_text_with_the_base_address_filled_in()
        => HelpDocument.Html("http://host/tools/pho/").Should().Contain("http://host/tools/pho/mcp").And.Contain("<h2>");
}
