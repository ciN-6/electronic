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
    IReadOnlyList<CopyStock> Inventory)
{
    /// <summary>The tech the Instruction panel shows; null when no tech is unlocked.</summary>
    public string? ShownTech { get; init; }

    /// <summary>The techs unlocked by a success that the player has not shown yet, sorted.</summary>
    public IReadOnlyList<string> NewTechs { get; init; } = [];

    /// <summary>The Sections open in the explanation of each tech where the player opened or closed one, by tech id.</summary>
    public IReadOnlyList<TechSections> OpenSections { get; init; } = [];

    /// <summary>The techs whose list of parts to place the player closed, sorted.</summary>
    public IReadOnlyList<string> ClosedPartsToPlace { get; init; } = [];

    /// <summary>What the main build holds of the parts to place of each unlocked tech that has some, by tech id.</summary>
    public IReadOnlyList<TechParts> PartsToPlace { get; init; } = [];

    /// <summary>The success conditions of unlocked techs still unmet, by tech id then validation id.</summary>
    public IReadOnlyList<TrialState> Trials { get; init; } = [];

    /// <summary>The success conditions met, by tech id then validation id.</summary>
    public IReadOnlyList<TechRecord> Records { get; init; } = [];
}

/// <summary>
/// The Sections of one tech's explanation that are open. A tech with none listed was never touched, so that its first
/// Section is open.
/// </summary>
/// <param name="Open">Their ranks among the level-2 headings, from 0, sorted; empty when all are closed.</param>
public sealed record TechSections(string TechId, IReadOnlyList<int> Open);

/// <summary>The current trial of one success condition still unmet.</summary>
/// <param name="WorkUnits">Of the open trial; 0 when none is open.</param>
/// <param name="Length">How many work units make it complete.</param>
/// <param name="IsJudging">Whether a judge watches the running main build: its interface part is on it.</param>
/// <param name="IsOpen">Whether a trial is open.</param>
public sealed record TrialState(
    string TechId, string ValidationId, string Metric, double Threshold, int WorkUnits, int Length, bool IsJudging, bool IsOpen);

/// <summary>A success condition met: the value each metric of its validation took over the trial that met it.</summary>
public sealed record TechRecord(string TechId, string ValidationId, IReadOnlyList<MetricValue> Values);

public sealed record MetricValue(string Metric, double Value);

/// <summary>The parts to place of one tech, and what buying those missing comes to.</summary>
/// <param name="Total">The price of every missing copy that is on sale.</param>
/// <param name="Refusal">Why <see cref="BuyMissingParts"/> would be refused now; null when it would not.</param>
public sealed record TechParts(string TechId, IReadOnlyList<PartProgress> Parts, decimal Total, Message? Refusal);

/// <summary>One part to place.</summary>
/// <param name="Wanted">How many the main build should hold in all.</param>
/// <param name="Placed">How many it holds, at any grade, burnt out or not.</param>
/// <param name="Missing">How many are to buy: neither placed nor in the inventory.</param>
/// <param name="Price">Of the missing copies, at the lowest grade on sale; 0 when none is on sale.</param>
public sealed record PartProgress(string PartId, int Wanted, int Placed, int Missing, decimal Price);

/// <summary>
/// Buys what neither the main build nor the inventory holds of a tech's parts to place, at the lowest grade on sale, all
/// or none. With nothing missing it buys nothing and is not refused.
/// </summary>
public sealed record BuyMissingParts(string TechId);

/// <summary>Chooses the unlocked tech the Instruction panel shows.</summary>
public sealed record ShowTech(string TechId);

/// <summary>Keeps which Sections of an unlocked tech's explanation are open.</summary>
/// <param name="Open">The ranks of all of them; they replace those kept.</param>
public sealed record SetOpenSections(string TechId, IReadOnlyList<int> Open);

/// <summary>Opens or closes the list of an unlocked tech's parts to place.</summary>
public sealed record SetPartsToPlaceOpen(string TechId, bool IsOpen);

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
