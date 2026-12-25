using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>The registry of one mod. Its first fault stays, even if the mod swallows it.</summary>
internal sealed class ModRegistry(ItemStore store, string? mod) : IModRegistry
{
    public const string ProgramName = "host";

    private bool _closed;

    public ModFault? Fault { get; private set; }

    public void Close() => _closed = true;

    public void Open<T>(ExtensionPoint<T> point)
    {
        ArgumentNullException.ThrowIfNull(point);
        Add(new PointTable<T>(point.Id, mod, null, null));
    }

    public void Open<T>(ExtensionPoint<T> point, string folder, IItemReader<T> reader)
    {
        ArgumentNullException.ThrowIfNull(point);
        ArgumentNullException.ThrowIfNull(reader);
        if (!Ids.IsValid(folder) || folder == DataFolders.Texts)
            throw Refuse(ModMessages.InvalidFolder(point.Id, folder ?? ""));
        if (store.Points.FirstOrDefault(p => p.Folder == folder) is { } taken)
            throw Refuse(ModMessages.FolderTaken(point.Id, folder, taken.Owner ?? ProgramName));

        Add(new PointTable<T>(point.Id, mod, folder, reader));
    }

    public void Add<T>(ExtensionPoint<T> point, string id, T item)
    {
        ArgumentNullException.ThrowIfNull(point);
        Use();
        var table = store.Find(point.Id) ?? throw Refuse(ModMessages.PointNotOpen(point.Id));
        if (table is not PointTable<T>)
            throw Refuse(ModMessages.PointType(point.Id));
        if (!Ids.IsValid(id))
            throw Refuse(ModMessages.InvalidItemId(point.Id, id ?? ""));
        if (!table.Give(id, new(mod, item, null)))
            throw Refuse(ModMessages.DuplicateItem(point.Id, id));
    }

    private void Add(PointTable table)
    {
        Use();
        if (store.Find(table.Id) is { } taken)
            throw Refuse(ModMessages.PointTaken(table.Id, taken.Owner ?? ProgramName));

        store.Open(table);
    }

    private void Use()
    {
        if (_closed)
            throw new InvalidOperationException("The registry is closed: a mod registers only during the first pass.");
    }

    private ModFault Refuse(Message reason) => Fault ??= new(mod ?? ProgramName, reason);
}
