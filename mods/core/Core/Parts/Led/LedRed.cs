using Electronic.Contract;

namespace Core.Parts.Led;

/// <summary>
/// The LED seen from above: a red dome across its leads, flat on the cathode's side; and, in the light layer, its glow,
/// which follows its brightness and spreads as it is overloaded. Its electrical data is in <c>led-red.part.json</c>.
/// </summary>
/// <remarks>Brought over from Led.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class LedRed : IPart
{
    /// <summary>The dome's colour.</summary>
    public static readonly PaintColor Dome = new(0x8A, 0x14, 0x14);

    /// <summary>The colour it glows, lit.</summary>
    public static readonly PaintColor Glow = new(0xFF, 0x3C, 0x28);

    /// <summary>The dome's radius, in thousandths of an inch: a 5 mm LED.</summary>
    public const double Radius = 100;

    private static readonly PaintColor Edge = new(0x52, 0x0A, 0x0A);

    public void Draw(IPainter painter)
    {
        if (Frame(painter) is not var (centre, ux, uy))
            return;

        painter.Ellipse(centre, Radius, Radius, Dome, new(Edge, 10));
        // The flat on the cathode's side, across the dome.
        var flat = Radius * 0.78;
        var across = Math.Sqrt(Radius * Radius - flat * flat);
        painter.Line(
            new(centre.X + ux * flat - uy * across, centre.Y + uy * flat + ux * across),
            new(centre.X + ux * flat + uy * across, centre.Y + uy * flat - ux * across),
            new(Edge, 14));
        painter.Ellipse(new(centre.X - Radius * 0.35, centre.Y - Radius * 0.35), Radius * 0.22, Radius * 0.22, new PaintColor(0xFF, 0xFF, 0xFF, 0x50));
    }

    public void DrawLight(IPainter painter)
    {
        if (painter.Elements is not [var light, ..] || Frame(painter) is not var (centre, _, _))
            return;
        var brightness = Math.Clamp(light.Brightness, 0, 1);
        if (brightness < 0.01)
            return;

        // Past its limit it shines too bright, more and more: its halo spreads and its core goes from red toward white.
        var overload = Math.Clamp(light.Overload, 0, 1);
        var spread = 1 + 1.2 * overload;
        var heat = new PaintColor(
            Glow.R, (byte)(Glow.G + (0xF0 - Glow.G) * overload), (byte)(Glow.B + (0xE0 - Glow.B) * overload));
        painter.Ellipse(centre, Radius * 2.4 * spread, Radius * 2.4 * spread, Glow.WithAlpha((byte)(0x40 * brightness)));
        painter.Ellipse(centre, Radius * 1.5 * spread, Radius * 1.5 * spread, Glow.WithAlpha((byte)(0x70 * brightness)));
        painter.Ellipse(centre, Radius, Radius, heat.WithAlpha((byte)(0xFF * brightness)));
        painter.Ellipse(centre, Radius * 0.45, Radius * 0.45, new PaintColor(0xFF, 0xD8, 0xC8, (byte)(0xE0 * brightness)));
    }

    /// <summary>The middle of the leads, and the unit vector from the anode to the cathode; none for leads in one point.</summary>
    private static (PaintPoint Centre, double Ux, double Uy)? Frame(IPainter painter)
    {
        if (painter.Pins is not [var anode, var cathode] || anode == cathode)
            return null;

        var (dx, dy) = (cathode.X - anode.X, cathode.Y - anode.Y);
        var length = Math.Sqrt(dx * dx + dy * dy);
        return (new((anode.X + cathode.X) / 2, (anode.Y + cathode.Y) / 2), dx / length, dy / length);
    }
}
