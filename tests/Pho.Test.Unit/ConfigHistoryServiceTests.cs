using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;

namespace Pho.Test.Unit;

public class ConfigHistoryServiceTests
{
    // A fake store whose "live config" is a list of names the test mutates before recording.
    private sealed class FakeStore : IConfigHistoryStore
    {
        public List<string> Live { get; private set; } = new();
        private int _current;
        private readonly Dictionary<int, List<string>> _revisions = new();
        private readonly Dictionary<int, DateTimeOffset> _createdAt = new();

        public IReadOnlyCollection<int> StoredSequences => _revisions.Keys.Order().ToList();

        public Task<int> GetCurrentSequenceAsync() => Task.FromResult(_current);
        public Task SetCurrentSequenceAsync(int sequence) { _current = sequence; return Task.CompletedTask; }

        public Task<ConfigSnapshot> CaptureAsync()
            => Task.FromResult(Snapshot(Live));

        public Task RestoreAsync(ConfigSnapshot snapshot)
        {
            Live = snapshot.Stubs.Select(s => s.Name).ToList();
            return Task.CompletedTask;
        }

        public Task AppendRevisionAsync(int sequence, string summary, ConfigSnapshot snapshot, DateTimeOffset createdAt)
        {
            _revisions[sequence] = snapshot.Stubs.Select(s => s.Name).ToList();
            _createdAt[sequence] = createdAt;
            return Task.CompletedTask;
        }

        public Task TruncateAfterAsync(int sequence)
        {
            foreach (var key in _revisions.Keys.Where(k => k > sequence).ToList())
                _revisions.Remove(key);
            return Task.CompletedTask;
        }

        public Task DeleteRevisionsBeforeAsync(int sequence)
        {
            foreach (var key in _revisions.Keys.Where(k => k < sequence).ToList())
            {
                _revisions.Remove(key);
                _createdAt.Remove(key);
            }
            return Task.CompletedTask;
        }

        /// <summary>Loses one stored revision, as if its row had gone missing.</summary>
        public void Lose(int sequence)
        {
            _revisions.Remove(sequence);
            _createdAt.Remove(sequence);
        }

        public Task<IReadOnlyList<ConfigRevisionInfo>> ListRevisionsAsync()
            => Task.FromResult<IReadOnlyList<ConfigRevisionInfo>>(_revisions.Keys.Order()
                .Select(k => new ConfigRevisionInfo(k, _createdAt[k], $"revision {k}")).ToList());

        public Task<ConfigSnapshot?> GetRevisionSnapshotAsync(int sequence)
            => Task.FromResult(_revisions.TryGetValue(sequence, out var names) ? Snapshot(names) : null);

        private static ConfigSnapshot Snapshot(IEnumerable<string> names)
            => new(names.Select(n => new Stub
            {
                Name = n,
                Request = new RequestMatcher { Path = new PathMatcher(PathMatchType.Exact, "/" + n) },
                Response = new ResponseDefinition()
            }).ToList(), new List<Group>());
    }

    private static async Task ChangeAsync(FakeStore store, ConfigHistoryService history, string addName)
    {
        store.Live.Add(addName);
        await history.RecordAsync($"add {addName}");
    }

    [Fact]
    public async Task Undo_restores_the_previous_configuration()
    {
        var store = new FakeStore();
        var history = new ConfigHistoryService(store);
        await ChangeAsync(store, history, "A");
        await ChangeAsync(store, history, "B");

        await history.UndoAsync();

        store.Live.Should().ContainSingle().Which.Should().Be("A");
    }

    [Fact]
    public async Task Undo_to_the_baseline_yields_an_empty_configuration()
    {
        var store = new FakeStore();
        var history = new ConfigHistoryService(store);
        await ChangeAsync(store, history, "A");

        await history.UndoAsync();

        store.Live.Should().BeEmpty();
        (await history.CanUndoAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task Redo_reapplies_an_undone_change()
    {
        var store = new FakeStore();
        var history = new ConfigHistoryService(store);
        await ChangeAsync(store, history, "A");
        await ChangeAsync(store, history, "B");
        await history.UndoAsync();

        (await history.CanRedoAsync()).Should().BeTrue();
        await history.RedoAsync();

        store.Live.Should().BeEquivalentTo("A", "B");
    }

    [Fact]
    public async Task A_new_change_after_undo_discards_the_redo_stack()
    {
        var store = new FakeStore();
        var history = new ConfigHistoryService(store);
        await ChangeAsync(store, history, "A");
        await ChangeAsync(store, history, "B");
        await history.UndoAsync();          // back to {A}

        await ChangeAsync(store, history, "C"); // new change

        store.Live.Should().BeEquivalentTo("A", "C");
        (await history.CanRedoAsync()).Should().BeFalse();
    }

    // ---- retention (H-8) -------------------------------------------------------------------

    private sealed class ShiftedClock : TimeProvider
    {
        public TimeSpan Offset { get; set; }
        public override DateTimeOffset GetUtcNow() => System.GetUtcNow() + Offset;
    }

    private static (FakeStore Store, ConfigHistoryService History, ShiftedClock Clock) WithRetention(int days = 365)
    {
        var store = new FakeStore();
        var clock = new ShiftedClock();
        var history = new ConfigHistoryService(store, new ConfigHistoryRetention { Value = TimeSpan.FromDays(days) }, clock);
        return (store, history, clock);
    }

    private static async Task ChangeAtAsync(FakeStore store, ConfigHistoryService history, ShiftedClock clock, string addName, int daysAgo)
    {
        clock.Offset = TimeSpan.FromDays(-daysAgo);
        await ChangeAsync(store, history, addName);
        clock.Offset = TimeSpan.Zero;
    }

    [Fact]
    public async Task Within_the_window_undo_reaches_back_to_the_empty_baseline()
    {
        var (store, history, clock) = WithRetention();
        await ChangeAtAsync(store, history, clock, "A", daysAgo: 300);
        await ChangeAtAsync(store, history, clock, "B", daysAgo: 0);

        await history.UndoAsync();
        await history.UndoAsync();

        store.Live.Should().BeEmpty();
        store.StoredSequences.Should().Equal(1, 2);
    }

    [Fact]
    public async Task Undo_stops_at_the_newest_revision_older_than_the_window()
    {
        var (store, history, clock) = WithRetention();
        await ChangeAtAsync(store, history, clock, "A", daysAgo: 500);
        await ChangeAtAsync(store, history, clock, "B", daysAgo: 400);
        await ChangeAtAsync(store, history, clock, "C", daysAgo: 0);

        await history.UndoAsync();
        await history.UndoAsync();

        store.Live.Should().BeEquivalentTo("A", "B");
        (await history.CanUndoAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task Recording_a_change_prunes_revisions_before_the_floor()
    {
        var (store, history, clock) = WithRetention();
        await ChangeAtAsync(store, history, clock, "A", daysAgo: 500);
        await ChangeAtAsync(store, history, clock, "B", daysAgo: 400);
        await ChangeAtAsync(store, history, clock, "C", daysAgo: 0);

        store.StoredSequences.Should().Equal(2, 3);
    }

    [Fact]
    public async Task Once_pruned_the_oldest_remaining_revision_is_the_floor()
    {
        // A longer window later (or a restart) must not make the pruned baseline reachable again.
        var (store, history, clock) = WithRetention();
        await ChangeAtAsync(store, history, clock, "A", daysAgo: 500);
        await ChangeAtAsync(store, history, clock, "B", daysAgo: 400);
        await ChangeAtAsync(store, history, clock, "C", daysAgo: 0);
        var reopened = new ConfigHistoryService(store, new ConfigHistoryRetention { Value = TimeSpan.FromDays(10_000) }, clock);

        await reopened.UndoAsync();
        await reopened.UndoAsync();

        store.Live.Should().BeEquivalentTo("A", "B");
        (await reopened.CanUndoAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task The_current_revision_and_its_redo_revisions_outlive_the_window()
    {
        var (store, history, clock) = WithRetention();
        await ChangeAtAsync(store, history, clock, "A", daysAgo: 500);
        await ChangeAtAsync(store, history, clock, "B", daysAgo: 400);
        await ChangeAtAsync(store, history, clock, "C", daysAgo: 0);
        await history.UndoAsync();          // current is B; C can be redone
        clock.Offset = TimeSpan.FromDays(400); // now every revision is older than the window

        (await history.CanUndoAsync()).Should().BeFalse();
        (await history.CanRedoAsync()).Should().BeTrue();
        await ChangeAsync(store, history, "D");    // replaces C after B

        store.StoredSequences.Should().Equal(2, 3);
        store.Live.Should().BeEquivalentTo("A", "B", "D");
        await history.UndoAsync();
        store.Live.Should().BeEquivalentTo("A", "B");
    }

    [Fact]
    public async Task The_history_list_starts_at_the_floor_and_cannot_undo_there()
    {
        var (store, history, clock) = WithRetention();
        await ChangeAtAsync(store, history, clock, "A", daysAgo: 500);
        await ChangeAtAsync(store, history, clock, "B", daysAgo: 400);
        await ChangeAtAsync(store, history, clock, "C", daysAgo: 0);
        await history.UndoAsync();

        var list = await history.ListAsync();

        list.Revisions.Select(r => r.Sequence).Should().Equal(2, 3);
        list.CurrentSequence.Should().Be(2);
        list.CanUndo.Should().BeFalse();
        list.CanRedo.Should().BeTrue();
    }

    [Fact]
    public async Task Revisions_are_stamped_with_the_clock()
    {
        var (store, history, clock) = WithRetention();
        await ChangeAtAsync(store, history, clock, "A", daysAgo: 10);

        var list = await history.ListAsync();

        list.Revisions.Single().CreatedAt.Should().BeCloseTo(DateTimeOffset.UtcNow.AddDays(-10), TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task A_window_reaching_before_the_earliest_representable_time_does_not_break_history()
    {
        var (store, history, _) = WithRetention(days: 1_000_000);
        await ChangeAsync(store, history, "A");

        await history.UndoAsync();

        store.Live.Should().BeEmpty();
        (await history.ListAsync()).CanRedo.Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_retention_window_that_is_not_positive_is_refused(int days)
    {
        var act = () => new ConfigHistoryRetention { Value = TimeSpan.FromDays(days) };

        act.Should().Throw<ArgumentOutOfRangeException>().WithMessage("*retention*");
    }

    [Fact]
    public async Task Undo_does_nothing_when_the_revision_to_restore_is_missing()
    {
        var store = new FakeStore();
        var history = new ConfigHistoryService(store);
        await ChangeAsync(store, history, "A");
        await ChangeAsync(store, history, "B");
        await ChangeAsync(store, history, "C");
        store.Lose(2);

        var undone = await history.UndoAsync();

        undone.Should().BeFalse();
        store.Live.Should().BeEquivalentTo("A", "B", "C");
        (await store.GetCurrentSequenceAsync()).Should().Be(3);
    }
}
