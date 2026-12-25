namespace Electronic.App.Workbenches.Gestures;

/// <summary>
/// With a part in hand, the left button places it: on release, or for a part with two ends, a first end on the press and
/// the second on the release of a drag or at the next click.
/// </summary>
/// <remarks>Brought over from WorkbenchView.axaml.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class PlaceGesture(Bench bench, Placer placer) : IGesture
{
    private DragTracker _drag;
    private PointerInput _pressed;
    private bool _firstEndOnPress;

    public bool Press(PointerInput pointer)
    {
        if (pointer.Key != PointerKey.Left || !pointer.IsOverWorkbench || bench.Hand.Part is not { } part)
            return false;

        _pressed = pointer;
        _drag = new(pointer);
        _firstEndOnPress = Placer.HasTwoEnds(part) && bench.Hand.FirstEnd is null;
        if (_firstEndOnPress)
            placer.Place(pointer.At, another: false);
        return true;
    }

    public void Move(PointerInput pointer) => _drag.Follow(pointer);

    public void Release(PointerInput pointer)
    {
        // A drag from hole to hole plants both ends; letting go on the hole the first is in is only its click.
        var second = _drag.Follow(pointer) && bench.Hand.FirstEnd is not null
            && bench.Layout.ConnectionAt(pointer.At)?.Point != bench.Layout.ConnectionAt(_pressed.At)?.Point;
        if (pointer.IsOverWorkbench && (!_firstEndOnPress || second))
            placer.Place(pointer.At, another: pointer.Shift);
    }

    public void Cancel() => bench.Hand.Empty();
}
