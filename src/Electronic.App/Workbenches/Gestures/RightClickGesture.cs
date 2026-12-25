namespace Electronic.App.Workbenches.Gestures;

/// <summary>
/// A right click empties the hand; with the hand empty, it removes the part or wire under it only with Shift: alone it
/// destroys nothing.
/// </summary>
internal sealed class RightClickGesture(WorkbenchState state) : IGesture
{
    public bool Press(PointerInput pointer)
    {
        if (pointer.Key != PointerKey.Right)
            return false;

        if (state.Hand.Part is not null)
            state.Hand.Empty();
        else if (pointer.Shift && pointer.IsOverWorkbench && state.Layout.ItemAt(pointer.At) is { } item)
            state.Remove(item);
        return true;
    }
}
