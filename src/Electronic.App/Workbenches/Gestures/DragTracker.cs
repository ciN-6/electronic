namespace Electronic.App.Workbenches.Gestures;

/// <summary>Tells a click from a drag.</summary>
internal struct DragTracker(PointerInput pressed)
{
    /// <summary>How far the pointer goes, in device-independent pixels, before a press becomes a drag.</summary>
    public const double Threshold = 4;

    private readonly double _x = pressed.X;
    private readonly double _y = pressed.Y;

    public bool Dragged { get; private set; }

    public bool Follow(PointerInput pointer)
    {
        var (dx, dy) = (pointer.X - _x, pointer.Y - _y);
        Dragged |= dx * dx + dy * dy >= Threshold * Threshold;
        return Dragged;
    }
}
