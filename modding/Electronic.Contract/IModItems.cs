using System.Diagnostics.CodeAnalysis;

namespace Electronic.Contract;

/// <summary>One item of an extension point.</summary>
public sealed record ModItem<T>(string Id, T Item);

/// <summary>
/// What a mod reads during the second pass. The first fault it reports refuses a mod and ends the pass. It throws once
/// the check is over.
/// </summary>
public interface IModItems
{
    /// <summary>The items of any point the mod knows, not only its own, the first given first.</summary>
    IReadOnlyList<ModItem<T>> Items<T>(ExtensionPoint<T> point);

    /// <summary>
    /// Refuses the last mod that gave <paramref name="field"/> of an item, a dotted path such as
    /// <c>grades.fast.price</c>; with no field, the last mod that gave the item.
    /// </summary>
    [DoesNotReturn]
    void Refuse<T>(ExtensionPoint<T> point, string id, string? field, Message reason);

    /// <summary>
    /// Says that an item names, in <paramref name="field"/>, an item that is not there. Refuses the mod that took the
    /// needed item out, or else the mod that gave the field naming it.
    /// </summary>
    [DoesNotReturn]
    void Missing<TNeeding, TNeeded>(
        ExtensionPoint<TNeeding> needingPoint, string id, string field,
        ExtensionPoint<TNeeded> neededPoint, string neededId, Message reason);
}
