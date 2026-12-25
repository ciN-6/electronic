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
/// The one event something can have pending: a group its write, a chip its delay and its request. Scheduling it again moves
/// it, so what it replaces never comes, and cancelling it takes it out.
/// </summary>
internal sealed class ScheduledEvent(EventKind kind, object target)
{
    public EventKind Kind => kind;
    public object Target => target;

    // Where the queue keeps it.
    public long Time;
    public long Sequence;
    public int Index = -1;

    public bool IsPending => Index >= 0;
}

/// <summary>
/// The pending events, earliest first and, at equal time, in the order they were scheduled. A binary heap (from V1) that
/// holds each event once, so that it never grows past the room made at compilation.
/// </summary>
internal sealed class EventQueue(bool reverseTies)
{
    private ScheduledEvent[] _heap = [];
    private int _count;
    private long _nextSequence;

    /// <summary>The instant of the earliest event, <see cref="long.MaxValue"/> with none.</summary>
    public long NextTime => _count > 0 ? _heap[0].Time : long.MaxValue;

    public void EnsureCapacity(int capacity)
    {
        if (capacity > _heap.Length)
            Array.Resize(ref _heap, capacity);
    }

    /// <summary>Sets the event to come at <paramref name="time"/>, in place of when it was to.</summary>
    public void Schedule(ScheduledEvent item, long time)
    {
        item.Time = time;
        item.Sequence = _nextSequence++;
        if (!item.IsPending)
            Place(item, _count++);
        Sift(item);
    }

    public void Cancel(ScheduledEvent item)
    {
        if (!item.IsPending) return;
        var index = item.Index;
        item.Index = -1;
        var last = _heap[--_count];
        _heap[_count] = null!;
        if (ReferenceEquals(last, item)) return;
        Place(last, index);
        Sift(last);
    }

    /// <summary>Takes out the earliest event if it is due at or before <paramref name="time"/>.</summary>
    public bool TryDequeueDue(long time, out ScheduledEvent due)
    {
        if (_count == 0 || _heap[0].Time > time)
        {
            due = null!;
            return false;
        }

        due = _heap[0];
        Cancel(due);
        return true;
    }

    private void Place(ScheduledEvent item, int index)
    {
        _heap[index] = item;
        item.Index = index;
    }

    private void Sift(ScheduledEvent item)
    {
        var index = item.Index;
        while (index > 0)
        {
            var parent = (index - 1) / 2;
            if (!Before(item, _heap[parent])) break;
            Place(_heap[parent], index);
            index = parent;
        }
        while (true)
        {
            var child = 2 * index + 1;
            if (child >= _count) break;
            if (child + 1 < _count && Before(_heap[child + 1], _heap[child])) child++;
            if (!Before(_heap[child], item)) break;
            Place(_heap[child], index);
            index = child;
        }
        Place(item, index);
    }

    private bool Before(ScheduledEvent a, ScheduledEvent b) =>
        a.Time < b.Time || (a.Time == b.Time && (reverseTies ? a.Sequence > b.Sequence : a.Sequence < b.Sequence));
}
