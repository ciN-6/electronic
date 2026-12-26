using Electronic.Contract;
using Electronic.Host.Builds;

namespace Electronic.App.Workbenches;

/// <summary>A part of the build where it lies.</summary>
/// <param name="Pins">Where each of its pins is on the workbench, pin <c>n</c> at index <c>n − 1</c>.</param>
/// <param name="Planted">Whether each pin is in a hole.</param>
/// <param name="Bounds">The rectangle its body covers.</param>
internal sealed record LaidPart(
    PlacedPart Part, PartData Data, PaintPoint Origin, IReadOnlyList<PaintPoint> Pins, IReadOnlyList<bool> Planted,
    PaintRectangle Bounds)
{
    /// <summary>Where each control of its data is set, 0 where the build says nothing.</summary>
    public IReadOnlyList<int> Controls { get; } =
        [.. Data.Controls.Select((_, i) => i < Part.Controls.Count ? Part.Controls[i] : 0)];
}

/// <summary>A control of a placed part.</summary>
/// <param name="Rank">Its rank among the controls of the part.</param>
/// <param name="Positions">How many values the player chooses among at this grade.</param>
internal sealed record LaidControl(int PartId, int Rank, ControlKind Kind, int Value, int Positions);

internal sealed record LaidWire(PlacedWire Wire, WireCurve Curve);

/// <param name="Group">The piece of metal it is on, numbered within its part.</param>
internal sealed record LaidHole(int HolderId, string Name, PaintPoint At, int Group);

/// <summary>A part or a wire of the build, by its id.</summary>
internal sealed record WorkbenchItem(int Id, bool IsWire);

/// <summary>Where a DIP or a module goes: its origin, pin 1, and each pin's hole.</summary>
internal sealed record PinPlacement(WorkbenchPoint Position, IReadOnlyList<PlantedPin> Pins);

/// <summary>
/// Where everything of a build lies on the workbench, in thousandths of an inch. It answers what is under the pointer and
/// where a part dropped on the workbench snaps to.
/// </summary>
/// <remarks>Brought over from WorkbenchLayout.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class WorkbenchLayout
{
    /// <summary>How close to a hole or a pin the pointer must be to take it: half the pin pitch.</summary>
    public const double ReachMils = Package.PinPitchMils / 2.0;

    /// <summary>How close to a wire the pointer must be to take it.</summary>
    public const double WireReachMils = 35;

    private const double SnapReachMils = 2.5 * Package.PinPitchMils;

    private readonly Dictionary<(long X, long Y), LaidHole> _holesAt = [];
    private readonly Dictionary<int, LaidPart> _partsById = [];
    private readonly Dictionary<(int HolderId, string Hole), int> _taken = [];

    private WorkbenchLayout(BuildState? build, IReadOnlyDictionary<string, PartData>? data)
    {
        var parts = new List<LaidPart>();
        var holes = new List<LaidHole>();
        var wires = new List<LaidWire>();
        if (build is not null && data is not null)
        {
            // Boards first: they hold the others, which are drawn over them.
            foreach (var part in build.Parts)
            {
                if (data[part.PartId].Holes.Count > 0)
                    parts.Add(LayBoard(part, data[part.PartId], holes));
            }

            foreach (var part in build.Parts)
            {
                if (data[part.PartId].Holes.Count == 0)
                    parts.Add(LayPart(part, data[part.PartId]));
            }

            foreach (var part in build.Parts)
            {
                foreach (var pin in part.Pins)
                    _taken[(pin.HolderId, pin.Hole)] = part.Id;
            }

            foreach (var wire in build.Wires)
            {
                if (PointOf(wire.From) is { } from && PointOf(wire.To) is { } to)
                    wires.Add(new(wire, WireCurve.Between(from, to)));
                foreach (var end in new[] { wire.From, wire.To })
                {
                    if (end.Hole is { } hole)
                        _taken[(end.PartId, hole)] = wire.Id;
                }
            }
        }

        Parts = parts;
        Holes = holes;
        Wires = wires;
    }

    public static WorkbenchLayout Empty { get; } = new(null, null);

    /// <summary>The parts, boards first: the order they are drawn in.</summary>
    public IReadOnlyList<LaidPart> Parts { get; }

    public IReadOnlyList<LaidWire> Wires { get; }

    public IReadOnlyList<LaidHole> Holes { get; }

    public static WorkbenchLayout Of(BuildState build, IReadOnlyDictionary<string, PartData> data) => new(build, data);

    public LaidPart? Part(int id) => _partsById.GetValueOrDefault(id);

    public bool IsTaken(int holderId, string hole) => _taken.ContainsKey((holderId, hole));

    /// <summary>Whether anything but the part <paramref name="id"/> is in this hole.</summary>
    public bool IsTakenByOther(int holderId, string hole, int id) =>
        _taken.TryGetValue((holderId, hole), out var occupant) && occupant != id;

    public LaidHole? HoleAt(PaintPoint point)
    {
        LaidHole? nearest = null;
        var best = ReachMils * ReachMils;
        foreach (var hole in Holes)
        {
            var distance = SquaredDistance(hole.At, point);
            if (distance <= best)
                (best, nearest) = (distance, hole);
        }

        return nearest;
    }

    public LaidHole? HoleExactlyAt(PaintPoint point) => _holesAt.GetValueOrDefault(Key(point));

    /// <summary>
    /// The control under the pointer: none under another part, which is then what the pointer is on, but one under a wire
    /// still works, or a wire across a button would take it out of use.
    /// </summary>
    public LaidControl? ControlAt(PaintPoint point)
    {
        for (var i = Parts.Count - 1; i >= 0; i--)
        {
            var part = Parts[i];
            for (var rank = 0; rank < part.Data.Controls.Count; rank++)
            {
                var control = part.Data.Controls[rank];
                if (control.Bounds.Contains(point - part.Origin))
                {
                    return new(part.Part.Id, rank, control.Kind, part.Controls[rank],
                        part.Data.OpenPositions(rank, part.Part.Grade));
                }
            }

            if (part.Bounds.Contains(point))
                return null;
        }

        return null;
    }

    /// <summary>Where a wire's end plugs in: the nearest hole, else the nearest pin planted nowhere.</summary>
    public (PlugPoint Point, PaintPoint At)? ConnectionAt(PaintPoint point)
    {
        if (HoleAt(point) is { } hole)
            return (PlugPoint.AtHole(hole.HolderId, hole.Name), hole.At);

        (PlugPoint, PaintPoint)? nearest = null;
        var best = ReachMils * ReachMils;
        foreach (var part in Parts)
        {
            for (var pin = 1; pin <= part.Pins.Count; pin++)
            {
                if (part.Planted[pin - 1])
                    continue;
                var distance = SquaredDistance(part.Pins[pin - 1], point);
                if (distance <= best)
                    (best, nearest) = (distance, (PlugPoint.AtPin(part.Part.Id, pin), part.Pins[pin - 1]));
            }
        }

        return nearest;
    }

    /// <summary>The pin under the pointer, on the part on top where two meet; none on an empty hole.</summary>
    public PinTag? PinTagAt(PaintPoint point)
    {
        PinTag? nearest = null;
        var best = ReachMils * ReachMils;
        foreach (var part in Parts)
        {
            for (var pin = 1; pin <= part.Pins.Count; pin++)
            {
                var distance = SquaredDistance(part.Pins[pin - 1], point);
                if (distance <= best)
                    (best, nearest) = (distance, new(part.Pins[pin - 1], PinLabels.Tag(part.Data, pin)));
            }
        }

        return nearest;
    }

    /// <summary>A wire first, then a part on top of the others, then the board holding them.</summary>
    public WorkbenchItem? ItemAt(PaintPoint point)
    {
        for (var i = Wires.Count - 1; i >= 0; i--)
        {
            if (Wires[i].Curve.DistanceTo(point) <= WireReachMils)
                return new(Wires[i].Wire.Id, IsWire: true);
        }

        return PartAt(point) is { } part ? new(part.Part.Id, IsWire: false) : null;
    }

    public LaidPart? PartAt(PaintPoint point)
    {
        for (var i = Parts.Count - 1; i >= 0; i--)
        {
            if (Parts[i].Bounds.Contains(point))
                return Parts[i];
        }

        return null;
    }

    public PaintPoint? PointOf(PlugPoint plug)
    {
        if (!_partsById.TryGetValue(plug.PartId, out var part))
            return null;
        if (plug.Hole is null)
            return plug.Pin >= 1 && plug.Pin <= part.Pins.Count ? part.Pins[plug.Pin - 1] : null;
        return part.Data.FindHole(plug.Hole) is { } hole ? part.Origin + new PaintPoint(hole.X, hole.Y) : null;
    }

    /// <summary>
    /// Where a DIP or a module whose pin 1 is wanted at <paramref name="pin1"/> snaps to: the nearest hole from which every
    /// pin falls in a hole, no two on the same piece of metal; none when there is none near.
    /// </summary>
    public PinPlacement? SnapPins(PartData data, PaintPoint pin1)
    {
        var offsets = PinLayout.Offsets(data.Package);
        PinPlacement? best = null;
        var bestDistance = SnapReachMils * SnapReachMils;
        foreach (var start in Holes)
        {
            var distance = SquaredDistance(start.At, pin1);
            if (distance > bestDistance)
                continue;

            if (TryPlant(start.At, offsets) is { } planted)
            {
                bestDistance = distance;
                best = new(new((int)Math.Round(start.At.X), (int)Math.Round(start.At.Y)), planted);
            }
        }

        return best;
    }

    private PlantedPin[]? TryPlant(PaintPoint start, PaintPoint[] offsets)
    {
        var planted = new PlantedPin[offsets.Length];
        var metal = new HashSet<(int, int)>();
        for (var pin = 1; pin <= offsets.Length; pin++)
        {
            if (HoleExactlyAt(start + offsets[pin - 1]) is not { } hole || !metal.Add((hole.HolderId, hole.Group)))
                return null;
            planted[pin - 1] = new(pin, hole.HolderId, hole.Name);
        }

        return planted;
    }

    private LaidPart LayBoard(PlacedPart part, PartData data, List<LaidHole> holes)
    {
        var laid = LayPart(part, data);
        foreach (var hole in data.Holes)
        {
            var at = laid.Origin + new PaintPoint(hole.X, hole.Y);
            var laidHole = new LaidHole(part.Id, hole.Name, at, hole.Group);
            holes.Add(laidHole);
            _holesAt.TryAdd(Key(at), laidHole);
        }

        return laid;
    }

    private LaidPart LayPart(PlacedPart part, PartData data)
    {
        var origin = new PaintPoint(part.Position.X, part.Position.Y);
        var pins = PackageGeometry.Pins(data.Package, origin);
        var planted = new bool[pins.Length];
        foreach (var pin in part.Pins)
        {
            // Boards are laid before the parts planted in them, so a part finds its holder here.
            if (PointOf(PlugPoint.AtHole(pin.HolderId, pin.Hole)) is not { } at)
                continue;
            pins[pin.Pin - 1] = at;
            planted[pin.Pin - 1] = true;
        }

        var body = PackageGeometry.Body(data, [.. pins.Select(pin => pin - origin)]);
        var laid = new LaidPart(
            part, data, origin, pins, planted, body with { X = origin.X + body.X, Y = origin.Y + body.Y });
        _partsById[part.Id] = laid;
        return laid;
    }

    private static (long, long) Key(PaintPoint point) => ((long)Math.Round(point.X), (long)Math.Round(point.Y));

    private static double SquaredDistance(PaintPoint a, PaintPoint b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);
}
