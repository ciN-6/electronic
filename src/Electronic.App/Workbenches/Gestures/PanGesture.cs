namespace Electronic.App.Workbenches.Gestures;

/// <summary>The view dragged by the middle button, or with space held.</summary>
internal sealed class PanGesture(Camera camera) : IGesture
{
    private double _x;
    private double _y;

    public bool Press(PointerInput pointer)
    {
        if (!pointer.IsOverWorkbench || !(pointer.Key == PointerKey.Middle || (pointer.Key == PointerKey.Left && pointer.Space)))
            return false;

        (_x, _y) = (pointer.X, pointer.Y);
        return true;
    }

    public void Move(PointerInput pointer)
    {
        camera.PanBy(pointer.X - _x, pointer.Y - _y);
        (_x, _y) = (pointer.X, pointer.Y);
    }
}
