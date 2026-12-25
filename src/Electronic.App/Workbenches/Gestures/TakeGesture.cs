namespace Electronic.App.Workbenches.Gestures;

/// <summary>
/// A part taken from the Parts list by a click, which a second click puts back, or dragged to the workbench; dropped
/// anywhere else, it goes back.
/// </summary>
/// <remarks>Brought over from CareerView.axaml.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class TakeGesture(WorkbenchState state, Placer placer) : IGesture
{
    private PartAtGrade _line;
    private bool _wasInHand;

    public bool Press(PointerInput pointer)
    {
        if (pointer.Key != PointerKey.Left || pointer.Line is not { } line)
            return false;

        _line = line;
        _wasInHand = state.Hand.Part == line.Part && state.Hand.Grade == line.Grade;
        if (!_wasInHand)
            state.Hand.Take(line.Part, line.Grade);
        return true;
    }

    public void Move(PointerInput pointer) => state.Hand.At = pointer.IsOverWorkbench ? pointer.At : null;

    public void Release(PointerInput pointer)
    {
        if (pointer.Line == _line)
        {
            if (_wasInHand)
                state.Hand.Empty();
        }
        else if (pointer.IsOverWorkbench)
            placer.Place(pointer.At, another: pointer.Shift);
        else
            state.Hand.Empty();
    }

    public void Cancel() => state.Hand.Empty();
}
