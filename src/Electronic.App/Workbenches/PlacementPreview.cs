using Electronic.Contract;

namespace Electronic.App.Workbenches;

/// <summary>The part in hand, or being moved, where it would land. It is not part of the build.</summary>
/// <param name="Id">The id it has or would likely take, which gives a wire its colour.</param>
/// <param name="Pins">Where each of its pins would be, or a wire's two ends.</param>
/// <param name="Holes">The holes it would go in, those already taken included.</param>
/// <param name="TakenHoles">Those of <paramref name="Holes"/> something else is already in.</param>
/// <param name="Carried">For a part moved, what it carries along, each where it would land.</param>
/// <remarks>Brought over from PlacementPreview.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed record PlacementPreview(
    PartData Data, string Grade, int Id, PaintPoint Origin, IReadOnlyList<PaintPoint> Pins,
    IReadOnlyList<PaintPoint> Holes, IReadOnlyList<PaintPoint> TakenHoles, bool IsBlocked,
    IReadOnlyList<PlacementPreview>? Carried = null)
{
    public IReadOnlyList<PlacementPreview> CarriedParts => Carried ?? [];

    /// <summary>A ghost part moved is drawn as one.</summary>
    public bool IsGhost { get; init; }

    /// <summary>Whether it is drawn exactly as <paramref name="other"/> is.</summary>
    public bool LooksLike(PlacementPreview? other) =>
        other is not null && Data == other.Data && Grade == other.Grade && Id == other.Id && Origin == other.Origin
        && IsBlocked == other.IsBlocked && Pins.SequenceEqual(other.Pins) && Holes.SequenceEqual(other.Holes)
        && TakenHoles.SequenceEqual(other.TakenHoles) && CarriedParts.Count == other.CarriedParts.Count
        && CarriedParts.Zip(other.CarriedParts).All(pair => pair.First.LooksLike(pair.Second));
}
