namespace Core.Contract;

/// <summary>One node of the tech tree, as its data says it. Its text is a key made from its id.</summary>
/// <remarks>Brought over from TechData.cs in V1 (6502-builder, c25b817).</remarks>
/// <param name="money">What it pays once, when it unlocks.</param>
/// <param name="unlockedParts">The parts that go on sale in the Shop, each when its entry says.</param>
/// <param name="unlockConditions">The ids of the techs that must have succeeded; none unlocks it when the playthrough starts.</param>
/// <param name="partsToPlace">How many of each part the main build should hold in all, wires left out.</param>
/// <param name="successConditions">All required for it to succeed; a tech with none never does.</param>
public sealed class TechData(
    string id,
    decimal money = 0,
    IReadOnlyList<UnlockedPart>? unlockedParts = null,
    IReadOnlyList<string>? unlockConditions = null,
    IReadOnlyList<PartToPlace>? partsToPlace = null,
    IReadOnlyList<SuccessCondition>? successConditions = null)
{
    public string Id { get; } = id;

    public string NameKey => $"tech.{Id}";

    public decimal Money { get; } = money;

    public IReadOnlyList<UnlockedPart> UnlockedParts { get; } = unlockedParts ?? [];

    public IReadOnlyList<string> UnlockConditions { get; } = unlockConditions ?? [];

    public IReadOnlyList<PartToPlace> PartsToPlace { get; } = partsToPlace ?? [];

    public IReadOnlyList<SuccessCondition> SuccessConditions { get; } = successConditions ?? [];
}

/// <summary>When a part a tech unlocks goes on sale.</summary>
public enum SaleMoment
{
    /// <summary>As soon as the tech unlocks: what its explanation has the player build.</summary>
    Unlock,

    /// <summary>Once the tech is completed: better grades and parts for later.</summary>
    Completion,
}

/// <param name="Grade">Null for the lowest grade of the part.</param>
public sealed record UnlockedPart(string PartId, string? Grade = null, SaleMoment Sale = SaleMoment.Unlock);

public sealed record PartToPlace(string PartId, int Count);

/// <summary>A metric of a validation reaching a threshold over a complete trial.</summary>
public sealed record SuccessCondition(string ValidationId, string Metric, double Threshold);
