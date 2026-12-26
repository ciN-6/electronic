using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>A mod that loaded.</summary>
public sealed record LoadedMod(ModManifest Manifest, string Folder, bool Shipped);

/// <summary>A mod that did not, and why. Its name and version are those of its manifest, when they could be read.</summary>
public sealed record RefusedMod(string Id, string? Name, string? Version, string Folder, string? File, Message Reason);

/// <summary>What a load gave.</summary>
public sealed class LoadedMods
{
    private readonly ItemStore _items;

    internal LoadedMods(
        IReadOnlyList<LoadedMod> mods, IReadOnlyList<RefusedMod> refused, IReadOnlyList<Message> log,
        ItemStore items, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> texts,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> documents)
    {
        Mods = mods;
        Refused = refused;
        Log = log;
        _items = items;
        Texts = texts;
        Documents = documents;
    }

    /// <summary>In load order.</summary>
    public IReadOnlyList<LoadedMod> Mods { get; }

    /// <summary>Sorted by id.</summary>
    public IReadOnlyList<RefusedMod> Refused { get; }

    public IReadOnlyList<Message> Log { get; }

    /// <summary>Language, then key, then text.</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Texts { get; }

    /// <summary>Language, then path without its suffix, such as <c>techs/hard-wired-nop</c>, then Markdown.</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Documents { get; }

    /// <summary>The items of a point, the first given first; none when nobody opened it.</summary>
    public IReadOnlyList<ModItem<T>> Items<T>(ExtensionPoint<T> point) => _items.Items(point);

    /// <summary>Every mod that brought or changed an item there is, in load order; none for the program's.</summary>
    internal IReadOnlyList<string> GiversOf<T>(ExtensionPoint<T> point, string id) =>
        _items.Find(point.Id)!.Find(id)!.Result!.Givers;

    /// <summary>The mod that gave a field of an item there is; the item's when code made it; null for the program.</summary>
    internal string? GiverOf<T>(ExtensionPoint<T> point, string id, string field)
    {
        var given = _items.Find(point.Id)!.Find(id)!.Result!;
        return given.Data is { } data ? data.Closest(field).Mod : given.Mod;
    }
}
