using Electronic.Contract;

namespace Core.Tests;

internal abstract record PaintCall;

internal sealed record LineCall(PaintPoint From, PaintPoint To, PaintStroke Stroke) : PaintCall;

internal sealed record EllipseCall(PaintPoint Centre, double RadiusX, double RadiusY, PaintColor? Fill) : PaintCall;

internal sealed record PathCall(PaintPath Path, PaintColor? Fill) : PaintCall;

internal sealed record TextCall(PaintText Text, PaintPoint At) : PaintCall;

/// <summary>Keeps what a drawing asks for; a call no part of <c>core</c> makes throws.</summary>
internal sealed class RecordingPainter(params PaintPoint[] pins) : IPainter
{
    public List<PaintCall> Calls { get; } = [];

    public IReadOnlyList<PaintPoint> Pins => pins;

    public string Grade { get; init; } = PartData.StandardGradeId;

    public IReadOnlyList<int> Controls { get; init; } = [];

    public IReadOnlyList<ElementLight> Elements { get; init; } = [];

    public double PixelsPerMil => 1;

    public void Line(PaintPoint from, PaintPoint to, PaintStroke stroke) => Calls.Add(new LineCall(from, to, stroke));

    public void Rectangle(PaintRectangle rectangle, PaintColor? fill, PaintStroke? stroke, double cornerRadius) =>
        throw new NotSupportedException();

    public void Ellipse(PaintPoint centre, double radiusX, double radiusY, PaintColor? fill, PaintStroke? stroke) =>
        Calls.Add(new EllipseCall(centre, radiusX, radiusY, fill));

    public void Path(PaintPath path, PaintColor? fill, PaintStroke? stroke) => Calls.Add(new PathCall(path, fill));

    public void Text(PaintText text, PaintPoint at, double size, PaintColor colour, TextAlignment alignment) =>
        Calls.Add(new TextCall(text, at));
}
