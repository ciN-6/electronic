namespace Electronic.App.Workbenches.Gestures;

/// <summary>
/// A right click empties the hand; with the hand empty, it removes the part or wire under it only with Shift: alone it
/// destroys nothing.
/// </summary>
internal sealed class RightClickGesture(Bench bench) : IGesture
{
    public bool Press(PointerInput pointer)
    {
        if (pointer.Key != PointerKey.Right)
            return false;

        if (bench.Hand.Part is not null)
            bench.Hand.Empty();
        else if (pointer.Shift && pointer.IsOverWorkbench && bench.Layout.ItemAt(pointer.At) is { } item)
            bench.Remove(item);
        return true;
    }
}
