namespace Electronic.Simulation.Timing;

internal enum EventKind : byte
{
    /// <summary>A write of a pin group lands.</summary>
    Write,

    /// <summary>The delay of a chip has passed.</summary>
    Delay,

    /// <summary>The time a chip asked for has come.</summary>
    Request,
}

/// <summary>
/// An event of a chip. Its generation is that of what scheduled it: an event replaced since, or of a chip gone or off, is
/// dropped.
/// </summary>
internal readonly record struct ScheduledEvent(long Time, long Sequence, EventKind Kind, object Target, int Generation);

/// <summary>
/// Scheduled events, earliest first and, at equal time, in the order they were scheduled (from V1). A binary heap of
/// structs: it allocates only when it grows past the capacity reserved at compilation.
/// </summary>
internal sealed class EventQueue(bool reverseTies)
{
    private ScheduledEvent[] _heap = new ScheduledEvent[256];
    private int _count;
    private long _nextSequence;

    /// <summary>The instant of the earliest event, <see cref="long.MaxValue"/> with none.</summary>
    public long NextTime => _count > 0 ? _heap[0].Time : long.MaxValue;

    public void EnsureCapacity(int capacity)
    {
        if (capacity > _heap.Length)
            Array.Resize(ref _heap, capacity);
    }

    public void Enqueue(long time, EventKind kind, object target, int generation)
    {
        if (_count == _heap.Length)
            Array.Resize(ref _heap, _heap.Length * 2);

        var item = new ScheduledEvent(time, _nextSequence++, kind, target, generation);
        var index = _count++;
        while (index > 0)
        {
            var parent = (index - 1) / 2;
            if (!Before(item, _heap[parent])) break;
            _heap[index] = _heap[parent];
            index = parent;
        }
        _heap[index] = item;
    }

    /// <summary>Takes out the earliest event if it is due at or before <paramref name="time"/>.</summary>
    public bool TryDequeueDue(long time, out ScheduledEvent due)
    {
        if (_count == 0 || _heap[0].Time > time)
        {
            due = default;
            return false;
        }

        due = _heap[0];
        var last = _heap[--_count];
        _heap[_count] = default;
        var index = 0;
        while (true)
        {
            var child = 2 * index + 1;
            if (child >= _count) break;
            if (child + 1 < _count && Before(_heap[child + 1], _heap[child])) child++;
            if (!Before(_heap[child], last)) break;
            _heap[index] = _heap[child];
            index = child;
        }
        if (_count > 0)
            _heap[index] = last;
        return true;
    }

    private bool Before(in ScheduledEvent a, in ScheduledEvent b) =>
        a.Time < b.Time || (a.Time == b.Time && (reverseTies ? a.Sequence > b.Sequence : a.Sequence < b.Sequence));
}
