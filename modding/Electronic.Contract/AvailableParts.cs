namespace Electronic.Contract;

/// <summary>How many copies of each part are left, or that there is no limit. It never changes.</summary>
public sealed class AvailableParts
{
    private readonly Dictionary<PartCopy, int>? _left;

    private AvailableParts(Dictionary<PartCopy, int>? left) => _left = left;

    public static AvailableParts NoLimit { get; } = new(null);

    /// <summary>A copy that is not listed has none left.</summary>
    public static AvailableParts Counted(IEnumerable<KeyValuePair<PartCopy, int>> left)
    {
        var counts = new Dictionary<PartCopy, int>(left);
        foreach (var count in counts.Values)
            ArgumentOutOfRangeException.ThrowIfNegative(count, nameof(left));

        return new(counts);
    }

    public bool HasLimit => _left is not null;

    /// <returns>Null when there is no limit.</returns>
    public int? Left(PartCopy copy) => _left?.GetValueOrDefault(copy);
}
