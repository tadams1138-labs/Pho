using System;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Pho.Domain;
using Pho.Infrastructure;
using Xunit;

namespace Pho.Test.Integration;

public class ConfigHistoryIntegrationTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly PhoDbContext _context;
    private readonly StubService _stubs;
    private readonly ConfigHistoryService _history;

    public ConfigHistoryIntegrationTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _context = new PhoDbContext(
            new DbContextOptionsBuilder<PhoDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();

        _stubs = new StubService(new EfStubRepository(_context));
        _history = new ConfigHistoryService(new EfConfigHistoryStore(_context));
    }

    private Task<Stub> AddStub(string name)
        => _stubs.CreateAsync(new Stub
        {
            Name = name,
            Request = new RequestMatcher { Path = new PathMatcher(PathMatchType.Exact, "/" + name) },
            Response = new ResponseDefinition { Status = 200, Body = name }
        });

    [Fact]
    public async Task Undo_and_redo_restore_persisted_configuration()
    {
        await AddStub("A");
        await _history.RecordAsync("add A");
        await AddStub("B");
        await _history.RecordAsync("add B");

        (await _stubs.ListAsync()).Should().HaveCount(2);

        await _history.UndoAsync();
        (await _stubs.ListAsync()).Select(s => s.Name).Should().BeEquivalentTo("A");

        await _history.UndoAsync();
        (await _stubs.ListAsync()).Should().BeEmpty();

        await _history.RedoAsync();
        (await _stubs.ListAsync()).Select(s => s.Name).Should().BeEquivalentTo("A");
    }

    [Fact]
    public async Task Restored_stub_keeps_its_definition()
    {
        await AddStub("hello");
        await _history.RecordAsync("add hello");
        await AddStub("second");
        await _history.RecordAsync("add second");

        await _history.UndoAsync();

        var restored = (await _stubs.ListAsync()).Single();
        restored.Name.Should().Be("hello");
        restored.Request.Path.Value.Should().Be("/hello");
        restored.Response.Body.Should().Be("hello");
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task Lists_persisted_revisions_oldest_first_without_their_configuration()
    {
        await AddStub("a");
        await _history.RecordAsync("first");
        await AddStub("b");
        await _history.RecordAsync("second");

        var history = await _history.ListAsync();

        history.Revisions.Select(r => (r.Sequence, r.Summary)).Should().Equal((1, "first"), (2, "second"));
        history.Revisions.Should().OnlyContain(r => r.CreatedAt > DateTimeOffset.UtcNow.AddMinutes(-1));
        history.CurrentSequence.Should().Be(2);
    }

    // ---- retention (H-8) ----------------------------------------------------------------------

    private sealed class ShiftedClock : TimeProvider
    {
        public TimeSpan Offset { get; set; }
        public override DateTimeOffset GetUtcNow() => System.GetUtcNow() + Offset;
    }

    [Fact]
    public async Task Recording_prunes_persisted_revisions_older_than_the_window_and_undo_stops_at_the_floor()
    {
        var clock = new ShiftedClock();
        var history = new ConfigHistoryService(
            new EfConfigHistoryStore(_context), new ConfigHistoryRetention { Value = TimeSpan.FromDays(365) }, clock);

        clock.Offset = TimeSpan.FromDays(-500);
        await AddStub("a");
        await history.RecordAsync("first");
        clock.Offset = TimeSpan.FromDays(-400);
        await AddStub("b");
        await history.RecordAsync("second");
        clock.Offset = TimeSpan.Zero;
        await AddStub("c");
        await history.RecordAsync("third");

        (await _context.ConfigRevisions.Select(r => r.Sequence).OrderBy(s => s).ToListAsync()).Should().Equal(2, 3);

        await history.UndoAsync();
        await history.UndoAsync();
        (await _stubs.ListAsync()).Select(s => s.Name).Should().BeEquivalentTo("a", "b");

        // A fresh service (e.g. after a restart) still cannot reach the pruned baseline.
        var reopened = new ConfigHistoryService(new EfConfigHistoryStore(_context));
        (await reopened.CanUndoAsync()).Should().BeFalse();
        (await reopened.ListAsync()).Revisions.First().CreatedAt
            .Should().BeCloseTo(DateTimeOffset.UtcNow.AddDays(-400), TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task Deleting_revisions_before_a_sequence_keeps_that_revision_and_later_ones()
    {
        var store = new EfConfigHistoryStore(_context);
        foreach (var sequence in new[] { 1, 2, 3 })
            await store.AppendRevisionAsync(sequence, $"r{sequence}", ConfigSnapshot.Empty, DateTimeOffset.UtcNow);

        await store.DeleteRevisionsBeforeAsync(2);

        (await store.ListRevisionsAsync()).Select(r => r.Sequence).Should().Equal(2, 3);
    }
}
