using Electronic.Contract;
using Electronic.Host.Logic;

namespace Electronic.App.Workbenches.Gestures;

/// <summary>
/// A control operated by a press on it: a selector goes to its next open position, back to the first after the last; a
/// switch flips; a push button is 1 until the release, or the gesture is given up.
/// </summary>
/// <remarks>Brought over from WorkbenchViewModel.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class ControlGesture(WorkbenchState state) : IGesture
{
    // The push button held.
    private LaidControl? _held;

    public bool Press(PointerInput pointer)
    {
        if (pointer.Key != PointerKey.Left || !pointer.IsOverWorkbench || state.Layout.ControlAt(pointer.At) is not { } control)
            return false;

        var value = control.Kind switch
        {
            ControlKind.Selector => (control.Value + 1) % control.Positions,
            ControlKind.Switch => 1 - control.Value,
            _ => 1,
        };
        _held = control.Kind == ControlKind.PushButton ? control : null;
        Set(control, value);
        return true;
    }

    public void Release(PointerInput pointer) => LetGo();

    public void Cancel() => LetGo();

    private void LetGo()
    {
        if (_held is { } held)
            Set(held, 0);
        _held = null;
    }

    private void Set(LaidControl control, int value) =>
        state.Send(number => new SetControl(number, control.PartId, control.Rank, value));
}
