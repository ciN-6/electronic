using Electronic.Contract;

namespace Electronic.App.Tests;

/// <summary>A painter that keeps the ellipses drawn on it, which is what a burn mark and smoke are told by.</summary>
internal sealed class RecordingPainter : IPainter
{
    public List<(PaintPoint Centre, PaintColor? Fill)> Ellipses { get; } = [];

    public IReadOnlyList<PaintPoint> Pins => [];

    public string Grade => "";

    public IReadOnlyList<int> Controls => [];

    public IReadOnlyList<int> OpenPositions => [];

    public IReadOnlyList<ElementLight> Elements => [];

    public double PixelsPerMil => 0.1;

    public void Line(PaintPoint from, PaintPoint to, PaintStroke stroke)
    {
    }

    public void Rectangle(PaintRectangle rectangle, PaintColor? fill, PaintStroke? stroke = null, double cornerRadius = 0)
    {
    }

    public void Ellipse(PaintPoint centre, double radiusX, double radiusY, PaintColor? fill, PaintStroke? stroke = null) =>
        Ellipses.Add((centre, fill));

    public void Path(PaintPath path, PaintColor? fill, PaintStroke? stroke = null)
    {
    }

    public void Text(PaintText text, PaintPoint at, double size, PaintColor colour, TextAlignment alignment = TextAlignment.Left)
    {
    }
}
