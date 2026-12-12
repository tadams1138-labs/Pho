using System;
using System.Collections.Generic;
using System.Linq;

namespace Pho.Domain;

/// <summary>A stub a received request matched: its identity and the name to show for it.</summary>
public sealed record MatchedStub(Guid Id, string Name);

/// <summary>
/// Names the stubs a received request matched (SPEC.md F5.6, F5.7, L-27). Names are looked up at
/// display time from the current stubs, not stored with the request, so a renamed stub shows its
/// new name and a stub deleted since is shown by its id.
/// </summary>
public static class MatchedStubNames
{
    public static IReadOnlyList<MatchedStub> Resolve(IEnumerable<Guid> matchedIds, IEnumerable<Stub> currentStubs)
    {
        var byId = currentStubs.ToDictionary(s => s.Id);

        return matchedIds
            .Select(id => new MatchedStub(id, byId.TryGetValue(id, out var stub) ? StubLabel.For(stub) : $"deleted stub {id}"))
            .ToList();
    }
}
