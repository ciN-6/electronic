using Electronic.Contract;

namespace Electronic.App.Workbenches;

/// <summary>
/// Draws a ghost part or wire from its shape alone: pale and dashed, so that nothing of it passes for one that works.
/// </summary>
internal static class GhostPainter
{
    public static readonly PaintColor Ink = new(0xD4, 0xDA, 0xEC);
    public static readonly PaintColor Veil = new(0x7C, 0x86, 0xA8, 0x48);
    // Around the pale ink, which alone would be lost on a board.
    public static readonly PaintColor Edge = new(0x2C, 0x30, 0x44, 0xB0);

    private const double Dash = 55;
    private const double Gap = 45;
    private const double LabelMils = 110;

    /// <param name="pins">Where each pin is on the workbench.</param>
    public static void Part(IPainter painter, PartData data, PaintPoint origin, IReadOnlyList<PaintPoint> pins)
    {
        var label = PaintText.Translated(new(data.NameKey));
        var body = PackageGeometry.Body(data, [.. pins.Select(pin => pin - origin)]);
        body = body with { X = body.X + origin.X, Y = body.Y + origin.Y };
        var twoLeads = data.Package is TwoLeadPackage && pins.Count == 2;

        foreach (var hole in data.Holes)
            painter.Rectangle(new(origin.X + hole.X - 16, origin.Y + hole.Y - 16, 32, 32), null, new(Ink, 6));

        if (twoLeads)
        {
            TwoLeads(painter, pins[0], pins[1]);
        }
        else
        {
            painter.Rectangle(body, Veil, cornerRadius: 20);
            PaintPoint corner = new(body.X, body.Y);
            Dashed(painter, [corner, new(body.Right, body.Y), new(body.Right, body.Bottom), new(body.X, body.Bottom), corner], 16);
        }

        foreach (var pin in pins)
            painter.Ellipse(pin, 24, 24, Edge, new(Ink, 10));

        // A board is covered with what is planted in it, and two leads leave no room: the name goes outside.
        var at = data.Package switch
        {
            BoardPackage => new PaintPoint(body.Centre.X, body.Y - LabelMils * 0.7),
            _ when twoLeads => new(body.Centre.X, body.Bottom + LabelMils * 0.3),
            _ => body.Centre,
        };
        Name(painter, label, at);
    }

    public static void Wire(IPainter painter, WireCurve curve)
    {
        Dashed(painter, curve.Samples, 24);
        painter.Ellipse(curve.Start, 24, 24, Edge, new(Ink, 10));
        painter.Ellipse(curve.End, 24, 24, Edge, new(Ink, 10));
    }

    // Its leads, and where a body lies along them, turned as they are.
    private static void TwoLeads(IPainter painter, PaintPoint first, PaintPoint second)
    {
        Dashed(painter, [first, second], 14);
        var (dx, dy) = (second.X - first.X, second.Y - first.Y);
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length == 0)
            return;

        var (ux, uy) = (dx / length, dy / length);
        var half = Math.Min(130, length * 0.32);
        const double width = 55;
        PaintPoint Corner(double along, double across) => new(
            (first.X + second.X) / 2 + ux * along - uy * across, (first.Y + second.Y) / 2 + uy * along + ux * across);
        PaintPoint[] corners = [Corner(-half, -width), Corner(half, -width), Corner(half, width), Corner(-half, width)];
        var outline = new PaintPathBuilder(corners[0]).LineTo(corners[1]).LineTo(corners[2]).LineTo(corners[3]).Close().Build();
        painter.Path(outline, Veil);
        Dashed(painter, [.. corners, corners[0]], 14);
    }

    // Edged all round, to be read on a board as on the table.
    private static void Name(IPainter painter, PaintText name, PaintPoint at)
    {
        foreach (var (dx, dy) in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1), (-1, 0), (1, 0), (0, -1), (0, 1) })
            painter.Text(name, at + new PaintPoint(dx * 7, dy * 7), LabelMils, Edge, TextAlignment.Centre);
        painter.Text(name, at, LabelMils, Ink, TextAlignment.Centre);
    }

    /// <summary>Draws the line through <paramref name="points"/> in dashes, which run on around its corners.</summary>
    private static void Dashed(IPainter painter, IReadOnlyList<PaintPoint> points, double thickness)
    {
        // How far into a dash and its gap the line is.
        var done = 0.0;
        for (var i = 1; i < points.Count; i++)
        {
            var (from, step) = (points[i - 1], points[i] - points[i - 1]);
            var length = Math.Sqrt(step.X * step.X + step.Y * step.Y);
            for (var at = 0.0; at < length;)
            {
                var drawn = done < Dash;
                var run = Math.Min(length - at, (drawn ? Dash : Dash + Gap) - done);
                if (drawn)
                {
                    painter.Line(Point(at), Point(at + run), new(Edge, thickness + 14, RoundCaps: true));
                    painter.Line(Point(at), Point(at + run), new(Ink, thickness, RoundCaps: true));
                }

                at += run;
                done = (done + run) % (Dash + Gap);
            }

            PaintPoint Point(double along) => from + new PaintPoint(step.X * along / length, step.Y * along / length);
        }
    }
}
