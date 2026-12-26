using Electronic.Contract;

namespace Core.Contract;

/// <summary>
/// What the Career publishes, found by its type; nobody does in another game mode. It never changes: the Career publishes
/// another. Ids no mod knows today are left out.
/// </summary>
/// <param name="Money">Exact to the cent; it may be negative.</param>
/// <param name="UnlockedTechs">Ids, sorted. Their data is at <see cref="CorePoints.Techs"/>.</param>
/// <param name="SucceededTechs">Ids, sorted.</param>
/// <param name="Offers">What the Shop sells, by part id, then in the order of the grades.</param>
/// <param name="Inventory">The copies owned and not placed, by part id then grade; none listed with 0.</param>
public sealed record CareerState(
    decimal Money,
    IReadOnlyList<string> UnlockedTechs,
    IReadOnlyList<string> SucceededTechs,
    IReadOnlyList<ShopOffer> Offers,
    IReadOnlyList<CopyStock> Inventory);

/// <summary>A part at a grade on sale.</summary>
/// <param name="Price">Of one copy.</param>
public sealed record ShopOffer(PartCopy Copy, decimal Price, ShopOfferKind Kind);

public enum ShopOfferKind
{
    /// <summary>Bought up to <see cref="BuyPart.MaxQuantity"/> at a time, into debt if need be.</summary>
    Copies,

    /// <summary>A better grade of equipment: one at a time, and only out of a positive balance.</summary>
    EquipmentGrade,
}

public sealed record CopyStock(PartCopy Copy, int Count);

/// <summary>Buys copies from the Shop, all or none.</summary>
public sealed record BuyPart(string PartId, string Grade, int Quantity)
{
    /// <summary>The most copies one purchase buys.</summary>
    public const int MaxQuantity = 100;
}
