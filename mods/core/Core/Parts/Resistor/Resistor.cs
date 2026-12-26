using Electronic.Contract;

namespace Core.Parts.Resistor;

/// <summary>
/// What a resistor draws over its body: its colour bands, read from its first lead: two digits, a multiplier and a gold
/// band for 5 %. The body is the one the package draws, along the middle of the leads, turned as they are.
/// </summary>
/// <remarks>Brought over from Resistor.cs in V1 (6502-builder, c25b817).</remarks>
public abstract class Resistor : IPart
{
    /// <summary>The colours of the digits 0 to 9: black, brown, red, orange, yellow, green, blue, violet, grey, white.</summary>
    public static readonly IReadOnlyList<PaintColor> DigitColours =
    [
        new(0x1C, 0x1C, 0x1C), new(0x7A, 0x44, 0x1E), new(0xD0, 0x24, 0x24), new(0xF0, 0x80, 0x20), new(0xF2, 0xD0, 0x20),
        new(0x2C, 0xA0, 0x40), new(0x2C, 0x5C, 0xD8), new(0x8C, 0x3C, 0xC0), new(0x80, 0x80, 0x80), new(0xF4, 0xF4, 0xF4),
    ];

    /// <summary>The tolerance band: gold, 5 %.</summary>
    public static readonly PaintColor Gold = new(0xC8, 0xA0, 0x40);

    private readonly PaintColor[] _bands;

    private protected Resistor(int first, int second, int multiplier) =>
        _bands = [DigitColours[first], DigitColours[second], DigitColours[multiplier], Gold];

    public void Draw(IPainter painter)
    {
        if (painter.Pins is not [var first, var second] || first == second)
            return;

        var (dx, dy) = (second.X - first.X, second.Y - first.Y);
        var length = Math.Sqrt(dx * dx + dy * dy);
        // The same body as the package's: half its length along the leads, at most 130, and 45 to each side.
        var (ux, uy) = (dx / length, dy / length);
        var half = Math.Min(130, length * 0.32);
        const double width = 43;
        var centre = new PaintPoint((first.X + second.X) / 2, (first.Y + second.Y) / 2);
        PaintPoint At(double along, double across) => new(centre.X + ux * along - uy * across, centre.Y + uy * along + ux * across);

        double[] places = [-0.62, -0.32, -0.02, 0.6];
        var band = half * 0.16;
        for (var b = 0; b < _bands.Length; b++)
        {
            var middle = places[b] * half;
            var quad = new PaintPathBuilder(At(middle - band / 2, -width))
                .LineTo(At(middle + band / 2, -width))
                .LineTo(At(middle + band / 2, width))
                .LineTo(At(middle - band / 2, width))
                .Close()
                .Build();
            painter.Path(quad, _bands[b]);
        }
    }
}

/// <summary>220 Ω: red, red, brown.</summary>
public sealed class Resistor220() : Resistor(2, 2, 1);

/// <summary>1 kΩ: brown, black, red.</summary>
public sealed class Resistor1k() : Resistor(1, 0, 2);
