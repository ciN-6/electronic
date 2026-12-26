using Electronic.Contract;

namespace Electronic.App.Workbenches;

/// <summary>
/// Hands a part's drawing a painter in the part's own coordinates: every point it draws is moved by the part's origin on
/// the workbench before it reaches the painter underneath.
/// </summary>
/// <remarks>Brought over from PartPainter.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class PartPainter(IPainter workbench, PartData data, PaintPoint origin, IReadOnlyList<PaintPoint> pins, string grade,
    IReadOnlyList<int>? controls = null, IReadOnlyList<ElementLight>? elements = null) : IPainter
{
    public IReadOnlyList<PaintPoint> Pins { get; } = [.. pins.Select(pin => pin - origin)];

    public string Grade { get; } = grade;

    public IReadOnlyList<int> Controls { get; } = controls ?? new int[data.Controls.Count];

    public IReadOnlyList<int> OpenPositions { get; } =
        [.. Enumerable.Range(0, data.Controls.Count).Select(control => data.OpenPositions(control, grade))];

    public IReadOnlyList<ElementLight> Elements { get; } = elements ?? [];

    public double PixelsPerMil => workbench.PixelsPerMil;

    public void Line(PaintPoint from, PaintPoint to, PaintStroke stroke) => workbench.Line(from + origin, to + origin, stroke);

    public void Rectangle(PaintRectangle rectangle, PaintColor? fill, PaintStroke? stroke = null, double cornerRadius = 0) =>
        workbench.Rectangle(rectangle with { X = rectangle.X + origin.X, Y = rectangle.Y + origin.Y }, fill, stroke, cornerRadius);

    public void Ellipse(PaintPoint centre, double radiusX, double radiusY, PaintColor? fill, PaintStroke? stroke = null) =>
        workbench.Ellipse(centre + origin, radiusX, radiusY, fill, stroke);

    public void Path(PaintPath path, PaintColor? fill, PaintStroke? stroke = null) => workbench.Path(Moved(path), fill, stroke);

    public void Text(PaintText text, PaintPoint at, double size, PaintColor colour, TextAlignment alignment = TextAlignment.Left) =>
        workbench.Text(text, at + origin, size, colour, alignment);

    private PaintPath Moved(PaintPath path)
    {
        PaintPathBuilder? builder = null;
        foreach (var segment in path.Segments)
        {
            switch (segment)
            {
                case MoveTo move when builder is null: builder = new(move.To + origin); break;
                case MoveTo move: builder.MoveTo(move.To + origin); break;
                case LineTo line: builder!.LineTo(line.To + origin); break;
                case ArcTo arc:
                    builder!.ArcTo(arc.To + origin, arc.RadiusX, arc.RadiusY, arc.Clockwise, arc.IsLargeArc);
                    break;
                case QuadraticTo curve: builder!.QuadraticTo(curve.Control + origin, curve.To + origin); break;
                case CubicTo curve: builder!.CubicTo(curve.Control1 + origin, curve.Control2 + origin, curve.To + origin); break;
                case ClosePath: builder!.Close(); break;
            }
        }

        return builder?.Build() ?? path;
    }
}

/// <summary>A painter that can also write a text upwards, which a mod's <see cref="IPainter"/> cannot.</summary>
internal interface IUpwardTextPainter : IPainter
{
    /// <summary>Lays the text out as <see cref="IPainter.Text"/> does, turned a quarter anticlockwise around <paramref name="at"/>.</summary>
    void TextUpwards(PaintText text, PaintPoint at, double size, PaintColor colour, TextAlignment alignment);
}
