using System.Diagnostics.CodeAnalysis;
using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>What the check of one mod reads. Its first fault stays, even if the mod swallows it.</summary>
internal sealed class ModItems(ItemStore store, string? checker) : IModItems
{
    private bool _closed;

    public ModFault? Fault { get; private set; }

    public void Close() => _closed = true;

    public IReadOnlyList<ModItem<T>> Items<T>(ExtensionPoint<T> point)
    {
        Use();
        return store.Items(point);
    }

    [DoesNotReturn]
    public void Refuse<T>(ExtensionPoint<T> point, string id, string? field, Message reason)
    {
        var given = Find(point.Id, id);
        var (mod, file) = Giver(given, field);
        throw Blame(mod, ModMessages.Item(point.Id, id, field, reason), file);
    }

    [DoesNotReturn]
    public void Missing<TNeeding, TNeeded>(
        ExtensionPoint<TNeeding> needingPoint, string id, string field,
        ExtensionPoint<TNeeded> neededPoint, string neededId, Message reason)
    {
        var given = Find(needingPoint.Id, id);
        var needed = store.Find(neededPoint.Id)?.Find(neededId);
        var (mod, file) = needed is { Result: null, RemovedBy: { } remover } ? (remover, null) : Giver(given, field);
        throw Blame(mod, ModMessages.NeededItem(needingPoint.Id, id, field, neededPoint.Id, neededId, reason), file);
    }

    private static (string? Mod, string? File) Giver(Given given, string? field)
    {
        if (given.Data is not { } data)
            return (given.CodeMod, null);

        var node = field is null ? data : data.Closest(field);
        return (node.Mod, node.File);
    }

    private Given Find(string point, string id)
    {
        Use();
        return store.Find(point)?.Find(id)?.Result
            ?? throw new ArgumentException($"There is no item '{id}' in '{point}'.", nameof(id));
    }

    // What no mod gave is the fault of the mod that refuses it.
    private ModFault Blame(string? mod, Message reason, string? file)
    {
        mod ??= checker ?? throw new InvalidOperationException(
            $"The program refuses an item of its own: {reason.Key}.");
        return Fault ??= new(mod, reason, file);
    }

    private void Use()
    {
        if (_closed)
            throw new InvalidOperationException("The items are closed: a mod reads them only during its check.");
    }
}
