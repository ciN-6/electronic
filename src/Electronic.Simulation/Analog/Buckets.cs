namespace Electronic.Simulation.Analog;

/// <summary>
/// Items sorted into numbered buckets without allocating: <see cref="Clear"/>, then <see cref="Count"/> each, then
/// <see cref="Open"/>, then <see cref="Add"/> each again.
/// </summary>
internal sealed class Buckets<T>(int buckets, int items)
{
    private readonly int[] _start = new int[buckets + 1];
    private readonly int[] _end = new int[buckets + 1];
    private readonly T[] _items = new T[items];
    private int _buckets;

    public void Clear(int count)
    {
        _buckets = count;
        Array.Clear(_end, 0, count);
    }

    public void Count(int bucket) => _end[bucket]++;

    public void Open()
    {
        var next = 0;
        for (var b = 0; b < _buckets; b++)
        {
            _start[b] = next;
            next += _end[b];
            _end[b] = _start[b];
        }
    }

    public void Add(int bucket, T item) => _items[_end[bucket]++] = item;

    public ReadOnlySpan<T> this[int bucket] => new(_items, _start[bucket], _end[bucket] - _start[bucket]);
}
