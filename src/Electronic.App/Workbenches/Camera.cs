using Electronic.Contract;

namespace Electronic.App.Workbenches;

/// <summary>Where the player looks: the zoom and the pan of the workbench.</summary>
/// <remarks>Brought over from WorkbenchViewModel.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class Camera
{
    /// <summary>Pixels to a thousandth of an inch at zoom 1.</summary>
    public const double PixelsPerMil = 0.1;

    public const double MinimumZoom = 0.25;
    public const double MaximumZoom = 4;
    public const double ZoomStep = 1.25;

    // Where the workbench's origin sits in the viewport until the player moves it.
    private const double HomePan = 24;

    public double Zoom { get; private set; } = 1;

    public double PanX { get; private set; } = HomePan;

    public double PanY { get; private set; } = HomePan;

    public event Action? Changed;

    public PaintPoint ToWorkbench(double x, double y) =>
        new((x - PanX) / (Zoom * PixelsPerMil), (y - PanY) / (Zoom * PixelsPerMil));

    public (double X, double Y) ToViewport(PaintPoint point) =>
        (PanX + point.X * Zoom * PixelsPerMil, PanY + point.Y * Zoom * PixelsPerMil);

    /// <summary>One step closer per positive step, the point under the pointer staying put.</summary>
    public void ZoomAround(double steps, double x, double y)
    {
        var anchor = ToWorkbench(x, y);
        Zoom = Math.Clamp(Zoom * Math.Pow(ZoomStep, steps), MinimumZoom, MaximumZoom);
        PanX = x - anchor.X * Zoom * PixelsPerMil;
        PanY = y - anchor.Y * Zoom * PixelsPerMil;
        Changed?.Invoke();
    }

    /// <summary>Brings a point to the middle of a viewport.</summary>
    public void CentreOn(PaintPoint point, double width, double height)
    {
        PanX = width / 2 - point.X * Zoom * PixelsPerMil;
        PanY = height / 2 - point.Y * Zoom * PixelsPerMil;
        Changed?.Invoke();
    }

    public void PanBy(double dx, double dy)
    {
        PanX += dx;
        PanY += dy;
        Changed?.Invoke();
    }
}
