namespace Electronic.App.Workbenches.Gestures;

/// <summary>
/// A part taken from the Parts list by a click, which a second click puts back, or dragged to the workbench; dropped
/// anywhere else, it goes back.
/// </summary>
/// <remarks>Brought over from CareerView.axaml.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class TakeGesture(Bench bench, Placer placer) : IGesture
{
    private PartPick _line;
    private bool _wasInHand;

    public bool Press(PointerInput pointer)
    {
        if (pointer.Key != PointerKey.Left || pointer.Line is not { } line)
            return false;

        _line = line;
        _wasInHand = bench.Hand.Part == line.Part && bench.Hand.Grade == line.Grade;
        if (!_wasInHand)
            bench.Hand.Take(line.Part, line.Grade);
        return true;
    }

    public void Move(PointerInput pointer) => bench.Hand.At = pointer.IsOverWorkbench ? pointer.At : null;

    public void Release(PointerInput pointer)
    {
        if (pointer.Line == _line)
        {
            if (_wasInHand)
                bench.Hand.Empty();
        }
        else if (pointer.IsOverWorkbench)
            placer.Place(pointer.At, another: pointer.Shift);
        else
            bench.Hand.Empty();
    }

    public void Cancel() => bench.Hand.Empty();
}
