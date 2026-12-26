using Electronic.Contract;
using Electronic.Host.Builds;
using Electronic.Host.Logic;

namespace Electronic.App.Workbenches.Gestures;

/// <summary>
/// A part placed, dragged by its body, moved with what it holds; let go where it cannot go, it stays. A click selects what
/// is under it.
/// </summary>
/// <remarks>Brought over from WorkbenchViewModel.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class MoveGesture(WorkbenchState state) : IGesture
{
    private DragTracker _drag;
    private int _id;
    private PaintPoint _from;
    private PaintPoint _at;
    private bool _over;

    public bool Press(PointerInput pointer)
    {
        // A hole or a free pin draws a wire, before the body around it.
        if (pointer.Key != PointerKey.Left || !pointer.IsOverWorkbench
            || state.Layout.PartAt(pointer.At) is not { } part || state.Layout.ConnectionAt(pointer.At) is not null)
            return false;

        _id = part.Part.Id;
        _from = _at = pointer.At;
        _over = true;
        _drag = new(pointer);
        return true;
    }

    public void Move(PointerInput pointer)
    {
        _drag.Follow(pointer);
        (_at, _over) = (pointer.At, pointer.IsOverWorkbench);
    }

    public void Release(PointerInput pointer)
    {
        if (!_drag.Follow(pointer))
        {
            state.Selection.Item = state.Layout.ItemAt(pointer.At);
            return;
        }

        // Let go off the workbench, the part stays where it was.
        _at = pointer.At;
        if (!pointer.IsOverWorkbench || state.Layout.Part(_id) is not { } part || Target(part) is not { CanGo: true } target
            || (target.Position == part.Part.Position && target.Pins.SequenceEqual(part.Part.Pins)))
            return;
        state.Send(number => new MovePart(number, _id, target.Position, target.Pins));
    }

    public void Cancel() => _drag = default;

    public PlacementPreview? Preview =>
        _drag.Dragged && _over && state.Layout.Part(_id) is { } part ? Target(part).Preview : null;

    private sealed record MoveTarget(
        WorkbenchPoint Position, IReadOnlyList<PlantedPin> Pins, bool CanGo, PlacementPreview Preview);

    /// <summary>Where the part would land, with what it carries, and whether it can go there.</summary>
    private MoveTarget Target(LaidPart laid)
    {
        var layout = state.Layout;
        var (data, placed) = (laid.Data, laid.Part);
        var delta = _at - _from;
        WorkbenchPoint position;
        IReadOnlyList<PlantedPin> planted = [];
        PaintPoint[] pins;
        var canGo = true;

        if (data.Package is TwoLeadPackage)
        {
            // It keeps the span of its leads, its first lead in the hole nearest where it is taken.
            var span = laid.Pins[1] - laid.Pins[0];
            var wanted = laid.Pins[0] + delta;
            var first = layout.HoleAt(wanted);
            var second = first is null ? null : layout.HoleExactlyAt(first.At + span);
            if (first is not null && second is not null)
            {
                pins = [first.At, second.At];
                planted = [new(1, first.HolderId, first.Name), new(2, second.HolderId, second.Name)];
            }
            else
            {
                pins = [wanted, wanted + span];
                canGo = false;
            }
            position = new((int)Math.Round(pins[0].X), (int)Math.Round(pins[0].Y));
        }
        else
        {
            var centre = PackageGeometry.Body(data, PinLayout.Offsets(data.Package)).Centre;
            (position, planted) = Placements.Of(layout, data, laid.Origin + centre + delta);
            pins = PackageGeometry.Pins(data.Package, new(position.X, position.Y));
        }

        var taken = planted.Where(pin => layout.IsTakenByOther(pin.HolderId, pin.Hole, placed.Id))
            .Select(pin => pins[pin.Pin - 1]).ToList();
        var landed = new PaintPoint(position.X, position.Y);
        var carried = CarriedBy(laid, landed - laid.Origin, ref canGo);
        canGo &= taken.Count == 0;
        var preview = new PlacementPreview(
            data, placed.Grade, placed.Id, landed, pins, [.. planted.Select(pin => pins[pin.Pin - 1])], taken, !canGo, carried)
        {
            IsGhost = placed.Ghost is not null,
        };
        return new(position, planted, canGo, preview);
    }

    /// <summary>
    /// What a board moved by <paramref name="shift"/> carries, each where it would land: the parts planted in its holes alone
    /// move with it; a part with two leads held by it and by another one stretches, red beyond its reach; any other part
    /// held so is red, and the board cannot go.
    /// </summary>
    private List<PlacementPreview> CarriedBy(LaidPart carrier, PaintPoint shift, ref bool canGo)
    {
        var carried = new List<PlacementPreview>();
        var carrierId = carrier.Part.Id;
        foreach (var (part, hold) in Moves.Carried(state.Layout.Parts, carrierId, each => each.Part, each => each.Data.Package))
        {
            var pins = part.Pins.ToArray();
            foreach (var pin in part.Part.Pins)
            {
                if (pin.HolderId == carrierId)
                    pins[pin.Pin - 1] += shift;
            }

            var origin = part.Origin;
            if (hold == Hold.Whole)
            {
                for (var i = 0; i < pins.Length; i++)
                    pins[i] = part.Pins[i] + shift;
                origin += shift;
            }
            else if (hold == Hold.Stretched)
                origin = pins[0];

            var span = hold == Hold.Stretched ? pins[1] - pins[0] : default;
            var blocked = hold == Hold.Straddling
                || (hold == Hold.Stretched && !Moves.LeadsReach((TwoLeadPackage)part.Data.Package, span.X, span.Y));
            canGo &= !blocked;
            carried.Add(new(part.Data, part.Part.Grade, part.Part.Id, origin, pins, [], [], blocked)
            {
                IsGhost = part.Part.Ghost is not null,
            });
        }

        return carried;
    }
}
