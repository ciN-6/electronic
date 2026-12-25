using Electronic.Contract;

namespace Electronic.App.Workbenches.Gestures;

/// <summary>A drag from a hole or a free pin to another lays a wire. A click selects what is under it.</summary>
internal sealed class WireGesture(Bench bench, Placer placer) : IGesture
{
    private DragTracker _drag;
    private Plug _from;
    private PaintPoint _to;

    public bool Press(PointerInput pointer)
    {
        if (pointer.Key != PointerKey.Left || !pointer.IsOverWorkbench
            || bench.Layout.ConnectionAt(pointer.At) is not var (point, at))
            return false;

        _from = new(point, at);
        _to = at;
        _drag = new(pointer);
        return true;
    }

    public void Move(PointerInput pointer)
    {
        _drag.Follow(pointer);
        _to = bench.Layout.ConnectionAt(pointer.At)?.At ?? pointer.At;
    }

    public void Release(PointerInput pointer)
    {
        if (!_drag.Follow(pointer))
            bench.Selection.Item = bench.Layout.ItemAt(pointer.At);
        else if (bench.Wire is { } wire && placer.EndAt(wire, pointer.At) is { } end)
            placer.SendEnds(wire, new(wire.Id, wire.Grades[0].Id), _from, end);
    }

    public void Cancel() => _drag = default;

    public (PaintPoint From, PaintPoint To)? WireInProgress => _drag.Dragged ? (_from.At, _to) : null;
}
