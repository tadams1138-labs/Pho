using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Pho.Domain;

/// <summary>Configured retention window for configuration history (default 1 year; SPEC.md H-8, section 10).</summary>
public sealed class ConfigHistoryRetention
{
    private readonly TimeSpan _value = TimeSpan.FromDays(365);

    /// <summary>The window; must be positive.</summary>
    public TimeSpan Value
    {
        get => _value;
        init => _value = value > TimeSpan.Zero
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Value), value,
                "The configuration-history retention window must be positive (Pho:ConfigHistoryRetentionDays > 0).");
    }
}

/// <summary>
/// Whole-configuration undo/redo (F6). Every change records a new revision capturing the
/// entire configuration; undo/redo step a pointer through the revisions and restore state.
/// Making a new change after undo discards the forward (redo) revisions.
/// Revisions older than the retention window are pruned and undo stops at the floor (H-8).
/// See SPEC.md section 5.8 (H-1 to H-10) and F6.
/// </summary>
public sealed class ConfigHistoryService
{
    private readonly IConfigHistoryStore _store;
    private readonly ConfigHistoryRetention _retention;
    private readonly TimeProvider _clock;

    public ConfigHistoryService(IConfigHistoryStore store, ConfigHistoryRetention? retention = null, TimeProvider? clock = null)
    {
        _store = store;
        _retention = retention ?? new ConfigHistoryRetention();
        _clock = clock ?? TimeProvider.System;
    }

    /// <summary>Records the current configuration as a new revision after a change, then prunes (H-8).</summary>
    public async Task RecordAsync(string summary)
    {
        var current = await _store.GetCurrentSequenceAsync();
        await _store.TruncateAfterAsync(current);

        var snapshot = await _store.CaptureAsync();
        var next = current + 1;
        await _store.AppendRevisionAsync(next, summary, snapshot, _clock.GetUtcNow());
        await _store.SetCurrentSequenceAsync(next);

        var floor = HistoryFloor.Of(await _store.ListRevisionsAsync(), next, Cutoff);
        if (floor > 0) await _store.DeleteRevisionsBeforeAsync(floor);
    }

    /// <summary>Every remaining revision, oldest first, with the current position (H-1, H-3, H-8).</summary>
    public async Task<ConfigHistory> ListAsync()
    {
        var revisions = await _store.ListRevisionsAsync();
        var current = await _store.GetCurrentSequenceAsync();
        var floor = HistoryFloor.Of(revisions, current, Cutoff);
        return new ConfigHistory(
            revisions.Where(r => r.Sequence >= floor).ToList(),
            current,
            current > floor,
            revisions.Any(r => r.Sequence == current + 1));
    }

    public async Task<bool> CanUndoAsync()
        => await _store.GetCurrentSequenceAsync() > await FloorAsync();

    public async Task<bool> CanRedoAsync()
    {
        var current = await _store.GetCurrentSequenceAsync();
        return await _store.GetRevisionSnapshotAsync(current + 1) is not null;
    }

    /// <summary>Steps back one revision; false (and nothing changed) when there is nothing to restore.</summary>
    public async Task<bool> UndoAsync()
    {
        var current = await _store.GetCurrentSequenceAsync();
        if (current <= await FloorAsync()) return false;

        var target = current - 1;
        // Sequence 0 is the empty baseline: no stored snapshot, restore an empty configuration.
        // Any other missing revision (e.g. pruned, H-8) must never be read as "empty".
        var snapshot = target == 0 ? ConfigSnapshot.Empty : await _store.GetRevisionSnapshotAsync(target);
        if (snapshot is null) return false;

        await _store.RestoreAsync(snapshot);
        await _store.SetCurrentSequenceAsync(target);
        return true;
    }

    public async Task RedoAsync()
    {
        var current = await _store.GetCurrentSequenceAsync();
        var target = current + 1;

        var snapshot = await _store.GetRevisionSnapshotAsync(target);
        if (snapshot is null) return;

        await _store.RestoreAsync(snapshot);
        await _store.SetCurrentSequenceAsync(target);
    }

    // Clamped: a window longer than the representable past means nothing has expired.
    private DateTimeOffset Cutoff
    {
        get
        {
            var now = _clock.GetUtcNow();
            return now - DateTimeOffset.MinValue <= _retention.Value ? DateTimeOffset.MinValue : now - _retention.Value;
        }
    }

    private async Task<int> FloorAsync()
        => HistoryFloor.Of(await _store.ListRevisionsAsync(), await _store.GetCurrentSequenceAsync(), Cutoff);
}

/// <summary>
/// The oldest sequence undo may reach (SPEC.md H-8). 0 is the empty baseline. The floor is the
/// newer of: the newest revision older than the retention cutoff (at most the current one), whose
/// configuration is the state when the window began; and the oldest stored revision once revision 1
/// has been pruned. Derived from the stored revisions alone, so it needs no extra persisted state.
/// </summary>
public static class HistoryFloor
{
    public static int Of(IReadOnlyList<ConfigRevisionInfo> revisions, int current, DateTimeOffset cutoff)
    {
        var expired = revisions.Where(r => r.Sequence <= current && r.CreatedAt < cutoff)
            .Select(r => r.Sequence).DefaultIfEmpty(0).Max();
        var oldest = revisions.Select(r => r.Sequence).DefaultIfEmpty(0).Min();
        var pruned = oldest > 1 ? oldest : 0;
        return Math.Min(Math.Max(expired, pruned), current);
    }
}

/// <summary>The configuration history as a list: every revision and where the live configuration is.</summary>
public sealed record ConfigHistory(
    IReadOnlyList<ConfigRevisionInfo> Revisions, int CurrentSequence, bool CanUndo, bool CanRedo);
