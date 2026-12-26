using Electronic.Contract;

namespace Core.Tests;

internal abstract record PaintCall;

internal sealed record LineCall(PaintPoint From, PaintPoint To, PaintStroke Stroke) : PaintCall;

internal sealed record RectangleCall(PaintRectangle Rectangle, PaintColor? Fill, PaintStroke? Stroke) : PaintCall;

internal sealed record EllipseCall(PaintPoint Centre, double RadiusX, double RadiusY, PaintColor? Fill, PaintStroke? Stroke) : PaintCall;

internal sealed record PathCall(PaintPath Path, PaintColor? Fill, PaintStroke? Stroke) : PaintCall;

internal sealed record TextCall(PaintText Text, PaintPoint At, double Size) : PaintCall;

/// <summary>Keeps what a drawing asks for.</summary>
internal sealed class RecordingPainter(params PaintPoint[] pins) : IPainter
{
    public List<PaintCall> Calls { get; } = [];

    public IReadOnlyList<PaintPoint> Pins => pins;

    public string Grade { get; init; } = PartData.StandardGradeId;

    public IReadOnlyList<int> Controls { get; init; } = [];

    public IReadOnlyList<int> OpenPositions { get; init; } = [];

    public IReadOnlyList<ElementLight> Elements { get; init; } = [];

    public double PixelsPerMil => 1;

    public void Line(PaintPoint from, PaintPoint to, PaintStroke stroke) => Calls.Add(new LineCall(from, to, stroke));

    public void Rectangle(PaintRectangle rectangle, PaintColor? fill, PaintStroke? stroke, double cornerRadius) =>
        Calls.Add(new RectangleCall(rectangle, fill, stroke));

    public void Ellipse(PaintPoint centre, double radiusX, double radiusY, PaintColor? fill, PaintStroke? stroke) =>
        Calls.Add(new EllipseCall(centre, radiusX, radiusY, fill, stroke));

    public void Path(PaintPath path, PaintColor? fill, PaintStroke? stroke) => Calls.Add(new PathCall(path, fill, stroke));

    public void Text(PaintText text, PaintPoint at, double size, PaintColor colour, TextAlignment alignment) =>
        Calls.Add(new TextCall(text, at, size));
}
