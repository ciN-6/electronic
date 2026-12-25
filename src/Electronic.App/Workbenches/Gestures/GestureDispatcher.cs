namespace Electronic.App.Workbenches.Gestures;

/// <summary>
/// Picks the gesture that takes a press, and hands it what follows. Escape and a right click give up the gesture under way;
/// with none, they empty the hand.
/// </summary>
internal sealed class GestureDispatcher(Bench bench, IReadOnlyList<IGesture> gestures)
{
    private IGesture? _active;

    public static GestureDispatcher For(Bench bench, Placer placer) => new(bench,
    [
        new TakeGesture(bench, placer),
        new RightClickGesture(bench),
        new PanGesture(bench.Camera),
        new PlaceGesture(bench, placer),
        new MoveGesture(bench),
        new WireGesture(bench, placer),
        new SelectGesture(bench),
    ]);

    public bool IsActive => _active is not null;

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

        bench.Hand.Empty();
        bench.Selection.Item = null;
    }

    public void Delete()
    {
        if (bench.Selection.Item is { } item)
            bench.Remove(item);
    }
}
