using Electronic.Contract;
using Electronic.Host.Builds;
using Electronic.Host.Logic;

namespace Electronic.App.Workbenches;

/// <summary>
/// The part in hand: where its preview shows it, and placing it there. A part with two leads or a wire takes a place for
/// each end.
/// </summary>
/// <remarks>Brought over from WorkbenchViewModel.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class Placer(Bench bench)
{
    private const int UnplantedSpan = PinLayout.UnplantedLeadSpan;

    private Hand Hand => bench.Hand;

    private WorkbenchLayout Layout => bench.Layout;

    public static bool HasTwoEnds(PartData data) => data.Package is TwoLeadPackage or WirePackage;

    public PlacementPreview? Preview()
    {
        if (Hand.At is not { } at || Hand.Part is not { } data)
            return null;
        return HasTwoEnds(data) ? Ends(data, at) : Whole(data, at);
    }

    /// <summary>
    /// Places the part where its preview shows it at <paramref name="at"/>. A part that cannot go there stays in hand, and
    /// the reason is shown.
    /// </summary>
    /// <param name="another">Whether the hand then takes another copy instead of being empty.</param>
    public void Place(PaintPoint at, bool another)
    {
        Hand.At = at;
        if (Hand.Part is not { } data || Preview() is not { } preview)
            return;

        var copy = new PartCopy(data.Id, Hand.Grade);
        if (!HasTwoEnds(data))
        {
            var (position, pins) = Placements.Of(Layout, data, at);
            bench.Send(number => new PlacePart(number, copy, position, pins));
        }
        else
        {
            if (EndAt(data, at) is not { } end)
                return;
            if (Hand.FirstEnd is not { } first)
            {
                if (preview.IsBlocked)
                    bench.Refuse(new("build.refused.hole-occupied", MessageArgument.Raw("hole", end.Point.Hole ?? "")));
                else
                    Hand.FirstEnd = end;
                return;
            }

            SendEnds(data, copy, first, end);
        }

        // A part refused stays in hand.
        if (preview.IsBlocked)
            return;
        if (another)
            Hand.FirstEnd = null;
        else
            Hand.Empty();
    }

    /// <summary>Where an end of the part goes near <paramref name="at"/>: a hole, or a free pin too for a wire.</summary>
    public Plug? EndAt(PartData data, PaintPoint at) =>
        Layout.ConnectionAt(at) is var (point, where) && (point.Hole is not null || data.Package is WirePackage)
            ? new Plug(point, where)
            : null;

    public void SendEnds(PartData data, PartCopy copy, Plug from, Plug to)
    {
        if (data.Package is WirePackage)
        {
            bench.Send(number => new AddWire(number, copy, from.Point, to.Point));
            return;
        }

        var position = new WorkbenchPoint((int)Math.Round(from.At.X), (int)Math.Round(from.At.Y));
        bench.Send(number => new PlacePart(number, copy, position,
            [new(1, from.Point.PartId, from.Point.Hole!), new(2, to.Point.PartId, to.Point.Hole!)]));
    }

    private PlacementPreview Whole(PartData data, PaintPoint at)
    {
        var (position, planted) = Placements.Of(Layout, data, at);
        var origin = new PaintPoint(position.X, position.Y);
        var pins = PinLayout.Offsets(data.Package);
        for (var i = 0; i < pins.Length; i++)
            pins[i] += origin;
        var taken = planted.Where(pin => Layout.IsTaken(pin.HolderId, pin.Hole)).Select(pin => pins[pin.Pin - 1]).ToList();
        return New(data, origin, pins, [.. planted.Select(pin => pins[pin.Pin - 1])], taken, taken.Count > 0);
    }

    private PlacementPreview Ends(PartData data, PaintPoint at)
    {
        var here = EndAt(data, at);
        var tip = here?.At ?? at;
        var holes = new List<PaintPoint>();
        var taken = new List<PaintPoint>();
        if (Hand.FirstEnd is { Point.Hole: not null } planted)
            holes.Add(planted.At);
        if (here is { Point: { Hole: { } hole } point })
        {
            holes.Add(tip);
            if (Layout.IsTaken(point.PartId, hole) || point == Hand.FirstEnd?.Point)
                taken.Add(tip);
        }

        if (Hand.FirstEnd is not { } first)
            return New(data, tip, [tip, tip + new PaintPoint(UnplantedSpan, 0)], holes, taken, taken.Count > 0);

        var (dx, dy) = (tip.X - first.At.X, tip.Y - first.At.Y);
        var tooFar = data.Package is TwoLeadPackage { MaxSpan: { } span } && Math.Sqrt(dx * dx + dy * dy) > span * Package.PinPitchMils;
        return New(data, first.At, [first.At, tip], holes, taken, tooFar || taken.Count > 0 || here?.Point == first.Point);
    }

    private PlacementPreview New(
        PartData data, PaintPoint origin, IReadOnlyList<PaintPoint> pins, IReadOnlyList<PaintPoint> holes,
        IReadOnlyList<PaintPoint> taken, bool isBlocked) =>
        new(data, Hand.Grade, bench.NextId, origin, pins, holes, taken, isBlocked);
}
