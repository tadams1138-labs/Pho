using System;
using System.Collections.Generic;
using FluentAssertions;
using Xunit;

namespace Pho.Test.Unit;

public class MatchedStubNamesTests
{
    private static Stub StubNamed(string name, string path = "/x")
        => new()
        {
            Name = name,
            Request = new RequestMatcher { Method = HttpMethodMatch.Get, Path = new PathMatcher(PathMatchType.Exact, path) },
            Response = new ResponseDefinition()
        };

    [Fact]
    public void Names_each_matched_stub_by_its_tree_label_in_matched_order()
    {
        var named = StubNamed("Create");
        var unnamed = StubNamed("", "/items/1");

        var result = MatchedStubNames.Resolve(new[] { unnamed.Id, named.Id }, new[] { named, unnamed });

        result.Should().Equal(
            new MatchedStub(unnamed.Id, "GET /items/1"),
            new MatchedStub(named.Id, "Create"));
    }

    [Fact]
    public void A_stub_deleted_since_is_shown_by_its_id()
    {
        var gone = Guid.NewGuid();

        var result = MatchedStubNames.Resolve(new[] { gone }, new List<Stub>());

        result.Should().Equal(new MatchedStub(gone, $"deleted stub {gone}"));
    }

    [Fact]
    public void No_matched_ids_gives_no_names()
        => MatchedStubNames.Resolve(new List<Guid>(), new[] { StubNamed("a") }).Should().BeEmpty();
}
