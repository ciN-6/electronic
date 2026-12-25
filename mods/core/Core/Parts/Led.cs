using Electronic.Contract;

namespace Core.Parts;

/// <summary>The LED seen from above, unlit: a red dome across its leads, flat on the cathode's side.</summary>
/// <remarks>Brought over from Led.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class Led : IPart
{
    /// <summary>The dome's colour.</summary>
    public static readonly PaintColor Dome = new(0x8A, 0x14, 0x14);

    /// <summary>The dome's radius, in thousandths of an inch: a 5 mm LED.</summary>
    public const double Radius = 100;

    private static readonly PaintColor Edge = new(0x52, 0x0A, 0x0A);

    public void Draw(IPainter painter)
    {
        if (painter.Pins is not [var anode, var cathode] || anode == cathode)
            return;

        var (dx, dy) = (cathode.X - anode.X, cathode.Y - anode.Y);
        var length = Math.Sqrt(dx * dx + dy * dy);
        var (ux, uy) = (dx / length, dy / length);
        var centre = new PaintPoint((anode.X + cathode.X) / 2, (anode.Y + cathode.Y) / 2);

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
}
