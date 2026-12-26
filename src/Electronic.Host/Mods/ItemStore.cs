using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>What one mod gave of one item: in code, or by a file. No mod is the program.</summary>
internal sealed record Layer(string? Mod, object? Code, DataFile? File);

/// <summary>What an item came to, and who gave it: merged data, or the mod whose code did.</summary>
/// <param name="Givers">The mods whose files were merged into it, in load order; the mod of the code alone.</param>
internal sealed record Given(object? Value, string? CodeMod, MergedObject? Data, IReadOnlyList<string> Givers)
{
    /// <summary>The mod that gave it, the last one for merged data; null for the program.</summary>
    public string? Mod => Data is null ? CodeMod : Data.Mod;
}

internal sealed class ItemEntry(string id)
{
    public string Id { get; } = id;
    public List<Layer> Layers { get; } = [];

    /// <summary>Null while the item is absent.</summary>
    public Given? Result { get; set; }

    /// <summary>The mod whose <c>null</c> took the absent item out.</summary>
    public string? RemovedBy { get; set; }
}

/// <summary>An open extension point, with what was given to it, the first given first.</summary>
internal abstract class PointTable(string id, string? owner, string? folder)
{
    private readonly OrderedDictionary<string, ItemEntry> _entries = new(StringComparer.Ordinal);

    public string Id { get; } = id;

    /// <summary>The mod that opened it, or null for the program.</summary>
    public string? Owner { get; } = owner;

    public string? Folder { get; } = folder;

    public IEnumerable<ItemEntry> Entries => _entries.Values;

    public ItemEntry? Find(string item) => _entries.GetValueOrDefault(item);

    /// <returns>False when the mod already gave this item.</returns>
    public bool Give(string item, Layer layer)
    {
        if (!_entries.TryGetValue(item, out var entry))
            _entries[item] = entry = new(item);
        if (entry.Layers is [.., var last] && last.Mod == layer.Mod)
            return false;

        entry.Layers.Add(layer);
        return true;
    }

    /// <summary>Runs the reader of the folder.</summary>
    public abstract object? Read(ItemFields fields);
}

internal sealed class PointTable<T>(string id, string? owner, string? folder, IItemReader<T>? reader)
    : PointTable(id, owner, folder)
{
    public override object? Read(ItemFields fields) => reader!.Read(fields);

    public IReadOnlyList<ModItem<T>> Items() =>
        [.. Entries.Where(e => e.Result is not null).Select(e => new ModItem<T>(e.Id, (T)e.Result!.Value!))];
}

/// <summary>The points of one attempt to load, in the order they were opened.</summary>
internal sealed class ItemStore
{
    private readonly OrderedDictionary<string, PointTable> _points = new(StringComparer.Ordinal);

    public IEnumerable<PointTable> Points => _points.Values;

    public PointTable? Find(string point) => _points.GetValueOrDefault(point);

    public void Open(PointTable table) => _points.Add(table.Id, table);

    public IReadOnlyList<ModItem<T>> Items<T>(ExtensionPoint<T> point) => Find(point.Id) switch
    {
        null => [],
        PointTable<T> table => table.Items(),
        _ => throw new InvalidOperationException($"The point '{point.Id}' holds another type than {typeof(T)}."),
    };
}
