namespace Electronic.App.Workbenches.Gestures;

/// <summary>
/// Picks the gesture that takes a press, and hands it what follows. Escape and a right click give up the gesture under way;
/// with none, they empty the hand.
/// </summary>
internal sealed class GestureDispatcher(WorkbenchState state, IReadOnlyList<IGesture> gestures)
{
    private IGesture? _active;

    public static GestureDispatcher For(WorkbenchState state, Placer placer) => new(state,
    [
        new TakeGesture(state, placer),
        new RightClickGesture(state),
        new PanGesture(state.Camera),
        new PlaceGesture(state, placer),
        new ControlGesture(state),
        new MoveGesture(state),
        new WireGesture(state, placer),
        new SelectGesture(state),
    ]);

    public bool IsActive => _active is not null;

    /// <summary>
    /// Whether a gesture that changes the build or the selection is under way: a push button held and the view panned do
    /// neither, and the Net trace shows through them.
    /// </summary>
    public bool IsChanging => _active is not (null or ControlGesture or PanGesture);

    public PlacementPreview? Preview => _active?.Preview;

    public (Electronic.Contract.PaintPoint From, Electronic.Contract.PaintPoint To)? WireInProgress => _active?.WireInProgress;

    public void Press(PointerInput pointer)
    {
        if (_active is null)
            _active = gestures.FirstOrDefault(gesture => gesture.Press(pointer));
        else if (pointer.Key == PointerKey.Right)
            Cancel();
    }

    public void Move(PointerInput pointer)
    {
        // A button pressed while another is held comes as a move, not as a press.
        if (_active is not (null or RightClickGesture) && pointer.Key == PointerKey.Right)
            Cancel();
        else
            _active?.Move(pointer);
    }

    public void Release(PointerInput pointer)
    {
        var gesture = _active;
        _active = null;
        gesture?.Release(pointer);
    }

    /// <summary>Gives up the gesture under way, if any.</summary>
    public void Cancel()
    {
        var gesture = _active;
        _active = null;
        gesture?.Cancel();
    }

    public void Escape()
    {
        if (_active is not null)
        {
            Cancel();
            return;
        }

        state.Hand.Empty();
        state.Selection.Item = null;
    }

    public void Delete()
    {
        if (state.Selection.Item is { } item)
            state.Remove(item);
    }
}
