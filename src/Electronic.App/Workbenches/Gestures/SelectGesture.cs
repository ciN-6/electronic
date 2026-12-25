namespace Electronic.App.Workbenches.Gestures;

/// <summary>A click where no other gesture starts selects the part or wire there, or nothing.</summary>
internal sealed class SelectGesture(WorkbenchState state) : IGesture
{
    private DragTracker _drag;

    public bool Press(PointerInput pointer)
    {
        if (pointer.Key != PointerKey.Left || !pointer.IsOverWorkbench)
            return false;

        _drag = new(pointer);
        return true;
    }

    public void Move(PointerInput pointer) => _drag.Follow(pointer);

    public void Release(PointerInput pointer)
    {
        if (!_drag.Follow(pointer))
            state.Selection.Item = state.Layout.ItemAt(pointer.At);
    }
}
