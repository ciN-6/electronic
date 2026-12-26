using System.Collections.Concurrent;
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Electronic.Contract;
using TextAlignment = Electronic.Contract.TextAlignment;

namespace Electronic.App.Workbenches;

/// <summary><see cref="IPainter"/> directly over Avalonia's <see cref="DrawingContext"/>, in the workbench's coordinates.</summary>
/// <remarks>Brought over from DrawingContextPainter.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class DrawingContextPainter(DrawingContext context, MessageFormatter formatter, double pixelsPerMil)
    : IUpwardTextPainter
{
    private static readonly Typeface Font = new(new FontFamily("fonts:Inter#Inter"));
    private static readonly ConcurrentDictionary<PaintColor, ImmutableSolidColorBrush> Brushes = new();
    private static readonly ConcurrentDictionary<PaintStroke, ImmutablePen> Pens = new();

    /// <summary>The workbench has no pins: a part's own painter, in its coordinates, has.</summary>
    public IReadOnlyList<PaintPoint> Pins => [];

    public string Grade => "";

    public IReadOnlyList<int> Controls => [];

    public IReadOnlyList<int> OpenPositions => [];

    public IReadOnlyList<ElementLight> Elements => [];

    public double PixelsPerMil => pixelsPerMil;

    public void Line(PaintPoint from, PaintPoint to, PaintStroke stroke) => context.DrawLine(Pen(stroke), At(from), At(to));

    public void Rectangle(PaintRectangle rectangle, PaintColor? fill, PaintStroke? stroke = null, double cornerRadius = 0) =>
        context.DrawRectangle(
            Brush(fill), stroke is { } s ? Pen(s) : null, new Rect(rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height),
            cornerRadius, cornerRadius);

    public void Ellipse(PaintPoint centre, double radiusX, double radiusY, PaintColor? fill, PaintStroke? stroke = null) =>
        context.DrawEllipse(Brush(fill), stroke is { } s ? Pen(s) : null, At(centre), radiusX, radiusY);

    public void Path(PaintPath path, PaintColor? fill, PaintStroke? stroke = null)
    {
        var geometry = new StreamGeometry();
        using (var figures = geometry.Open())
        {
            var open = false;
            foreach (var segment in path.Segments)
            {
                switch (segment)
                {
                    case MoveTo move:
                        if (open)
                            figures.EndFigure(false);
                        figures.BeginFigure(At(move.To), isFilled: fill is not null);
                        open = true;
                        break;
                    case LineTo line:
                        figures.LineTo(At(line.To));
                        break;
                    case ArcTo arc:
                        figures.ArcTo(At(arc.To), new Size(arc.RadiusX, arc.RadiusY), 0, arc.IsLargeArc,
                            arc.Clockwise ? SweepDirection.Clockwise : SweepDirection.CounterClockwise);
                        break;
                    case QuadraticTo curve:
                        figures.QuadraticBezierTo(At(curve.Control), At(curve.To));
                        break;
                    case CubicTo curve:
                        figures.CubicBezierTo(At(curve.Control1), At(curve.Control2), At(curve.To));
                        break;
                    case ClosePath:
                        figures.EndFigure(true);
                        open = false;
                        break;
                }
            }

            if (open)
                figures.EndFigure(false);
        }

        context.DrawGeometry(Brush(fill), stroke is { } s ? Pen(s) : null, geometry);
    }

    public void Text(PaintText text, PaintPoint at, double size, PaintColor colour, TextAlignment alignment = TextAlignment.Left)
    {
        var shown = text.Message is { } message ? formatter.Format(message) : text.Marking!;
        var formatted = new FormattedText(
            shown, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Font, size, Brush(colour));
        var x = alignment switch
        {
            TextAlignment.Centre => at.X - formatted.Width / 2,
            TextAlignment.Right => at.X - formatted.Width,
            _ => at.X,
        };
        context.DrawText(formatted, new Point(x, at.Y - formatted.Height / 2));
    }

    public void TextUpwards(PaintText text, PaintPoint at, double size, PaintColor colour, TextAlignment alignment)
    {
        var turn = Matrix.CreateTranslation(-at.X, -at.Y) * Matrix.CreateRotation(-Math.PI / 2)
            * Matrix.CreateTranslation(at.X, at.Y);
        using (context.PushTransform(turn))
            Text(text, at, size, colour, alignment);
    }

    private static Point At(PaintPoint point) => new(point.X, point.Y);

    private static ImmutableSolidColorBrush? Brush(PaintColor? colour) =>
        colour is { } value ? Brushes.GetOrAdd(value, each => new(Color.FromArgb(each.A, each.R, each.G, each.B))) : null;

    private static ImmutablePen Pen(PaintStroke stroke) => Pens.GetOrAdd(stroke, each => new(
        Brush(each.Colour), each.Thickness, null,
        each.RoundCaps ? PenLineCap.Round : PenLineCap.Flat,
        each.RoundCaps ? PenLineJoin.Round : PenLineJoin.Miter));
}
