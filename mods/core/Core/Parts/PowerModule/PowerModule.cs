using Electronic.Contract;

namespace Core.Parts.PowerModule;

/// <summary>
/// What the 5 V power module draws over its board: a voltage regulator, two electrolytic capacitors, two resistors and a
/// power LED, the traces that link them down to the pins, and the names of its pins, never translated. The module lies
/// loose or plugs in like any other part, and the player wires it to the rails of the board. The components are decoration
/// only, but for the LED: it is an element of the data, across the supply, and glows as it says. A module whose supply
/// burnt out holds no voltage, so its LED is dark.
/// </summary>
/// <remarks>Brought over from PowerModuleDrawing.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class PowerModule : IPart
{
    /// <summary>The colour its LED glows, powered.</summary>
    public static readonly PaintColor Glow = new(0x40, 0xF0, 0x60);

    /// <summary>Where its LED is, from pin 1.</summary>
    private static readonly PaintPoint Led = new(140, -212);

    private const double LedRadius = 26;

    private static readonly PaintColor Trace = new(0x3A, 0x8C, 0x58);
    private static readonly PaintColor Silkscreen = new(0xF0, 0xF0, 0xE8);
    private static readonly PaintColor Metal = new(0xC4, 0xC8, 0xCE);
    private static readonly PaintColor MetalShade = new(0x8A, 0x90, 0x98);
    private static readonly PaintColor Outline = new(0x16, 0x18, 0x1C);
    private static readonly PaintColor Plastic = new(0x20, 0x20, 0x23);
    private static readonly PaintColor Stripe = new(0x2C, 0x55, 0xA8);
    private static readonly PaintColor Beige = new(0xD9, 0xC6, 0x98);
    private static readonly PaintColor BeigeEdge = new(0x8C, 0x7C, 0x56);
    private static readonly PaintColor UnlitLed = new(0x1C, 0x50, 0x2A);
    private static readonly PaintColor LedEdge = new(0x0E, 0x2A, 0x16);
    private static readonly PaintColor Brown = new(0x6E, 0x40, 0x1E);
    private static readonly PaintColor Black = new(0x18, 0x18, 0x18);
    private static readonly PaintColor Red = new(0xC8, 0x28, 0x20);
    private static readonly PaintColor Gold = new(0xC8, 0xA0, 0x38);

    public void Draw(IPainter painter)
    {
        DrawTraces(painter);
        DrawRegulator(painter);
        DrawCapacitor(painter, new PaintPoint(-18, -395));
        DrawCapacitor(painter, new PaintPoint(118, -395));
        DrawResistor(painter, new PaintPoint(50, -292), leads: 125, body: 75, Brown, Black, Red);
        DrawResistor(painter, new PaintPoint(12, -212), leads: 82, body: 52, Red, Red, Brown);
        painter.Ellipse(Led, LedRadius, LedRadius, UnlitLed, new PaintStroke(LedEdge, 8));
        painter.Ellipse(new PaintPoint(Led.X - 9, Led.Y - 9), 6, 6, new PaintColor(0xFF, 0xFF, 0xFF, 0x60));

        painter.Text(PaintText.Raw("+5V"), new PaintPoint(0, -94), 34, Silkscreen, TextAlignment.Centre);
        painter.Text(PaintText.Raw("GND"), new PaintPoint(Package.PinPitchMils, -94), 34, Silkscreen, TextAlignment.Centre);
    }

    public void DrawLight(IPainter painter)
    {
        if (painter.Elements is not [var light, ..])
            return;
        var brightness = Math.Clamp(light.Brightness, 0, 1);
        if (brightness < 0.01)
            return;

        painter.Ellipse(Led, LedRadius * 2, LedRadius * 2, Glow.WithAlpha((byte)(0x38 * brightness)));
        painter.Ellipse(Led, LedRadius * 1.45, LedRadius * 1.45, Glow.WithAlpha((byte)(0x60 * brightness)));
        painter.Ellipse(Led, LedRadius, LedRadius, Glow.WithAlpha((byte)(0xFF * brightness)));
        painter.Ellipse(Led, LedRadius * 0.45, LedRadius * 0.45, new PaintColor(0xE8, 0xFF, 0xE8, (byte)(0xE0 * brightness)));
    }

    /// <summary>Copper under the components: down both sides of the board and into the pins, around their names.</summary>
    private static void DrawTraces(IPainter painter)
    {
        var stroke = new PaintStroke(Trace, 14, RoundCaps: true);
        void Run(params ReadOnlySpan<(double X, double Y)> points)
        {
            for (var i = 1; i < points.Length; i++)
                painter.Line(new PaintPoint(points[i - 1].X, points[i - 1].Y), new PaintPoint(points[i].X, points[i].Y), stroke);
        }

        Run((20, -470), (-75, -470), (-75, -90), (-47, -68), (0, -68));
        Run((80, -470), (180, -470), (180, -292), (180, -100), (148, -68), (100, -68));
        Run((50, -470), (50, -395), (50, -292));
        Run((90, -212), (116, -212));
        Run((164, -212), (180, -212));
    }

    private static void DrawRegulator(IPainter painter)
    {
        var edge = new PaintStroke(Outline, 6);
        foreach (var x in (ReadOnlySpan<double>)[20, 50, 80])
            painter.Line(new PaintPoint(x, -520), new PaintPoint(x, -468), new PaintStroke(Metal, 14, RoundCaps: true));
        painter.Rectangle(new PaintRectangle(0, -686, 100, 80), Metal, edge, cornerRadius: 8);
        painter.Ellipse(new PaintPoint(50, -651), 17, 17, PackageHole, edge);
        painter.Rectangle(new PaintRectangle(-12, -614, 124, 100), Plastic, edge, cornerRadius: 8);
        painter.Text(PaintText.Raw("5 V"), new PaintPoint(50, -564), 48, Silkscreen, TextAlignment.Centre);
    }

    /// <summary>The board seen through the hole of the regulator's tab.</summary>
    private static readonly PaintColor PackageHole = new(0x1E, 0x5C, 0x3A);

    /// <summary>An electrolytic capacitor from above: its can, scored, and the stripe along its minus side.</summary>
    private static void DrawCapacitor(IPainter painter, PaintPoint centre)
    {
        const double radius = 62;
        painter.Ellipse(centre, radius, radius, Metal, new PaintStroke(Outline, 10));

        const double stripe = radius - 9;
        var across = stripe * 0.82;
        var along = Math.Sqrt(stripe * stripe - across * across);
        var segment = new PaintPathBuilder(new PaintPoint(centre.X + along, centre.Y - across))
            .ArcTo(new PaintPoint(centre.X + along, centre.Y + across), stripe, clockwise: true)
            .Close()
            .Build();
        painter.Path(segment, Stripe);

        var score = new PaintStroke(MetalShade, 7, RoundCaps: true);
        var vent = new PaintPoint(centre.X - 10, centre.Y);
        painter.Line(vent, new PaintPoint(vent.X - 26, vent.Y), score);
        painter.Line(vent, new PaintPoint(vent.X + 13, vent.Y - 23), score);
        painter.Line(vent, new PaintPoint(vent.X + 13, vent.Y + 23), score);
    }

    /// <summary>A level axial resistor: its leads, <paramref name="leads"/> from its middle each way, its body and its bands.</summary>
    private static void DrawResistor(IPainter painter, PaintPoint centre, double leads, double body, PaintColor first, PaintColor second, PaintColor third)
    {
        painter.Line(new PaintPoint(centre.X - leads, centre.Y), new PaintPoint(centre.X + leads, centre.Y), new PaintStroke(Metal, 12, RoundCaps: true));
        painter.Rectangle(new PaintRectangle(centre.X - body, centre.Y - 25, 2 * body, 50), Beige, new PaintStroke(BeigeEdge, 6), cornerRadius: 20);

        void Band(double at, PaintColor colour) =>
            painter.Rectangle(new PaintRectangle(centre.X + at * body - 6, centre.Y - 22, 12, 44), colour);
        Band(-0.6, first);
        Band(-0.25, second);
        Band(0.1, third);
        Band(0.62, Gold);
    }
}
