using System.Globalization;
using Electronic.Contract;

namespace Core.Parts.Breadboard;

/// <summary>
/// What the breadboard draws over its package: a red line along each plus rail and a blue one along each minus rail,
/// and the names of its rows and columns as printed on the board, never translated. Its holes are in
/// <c>breadboard.part.json</c>.
/// </summary>
/// <remarks>Brought over from BreadboardDrawing.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class Breadboard : IPart
{
    public static readonly PaintColor PlusRail = new(0xD0, 0x40, 0x40);
    public static readonly PaintColor MinusRail = new(0x40, 0x70, 0xD0);
    private static readonly PaintColor Printing = new(0x8A, 0x86, 0x7C);

    private const int Pitch = Package.PinPitchMils;
    private const int Columns = 63;
    private const double LineThickness = 12;
    private const double TextSize = 42;

    // As the holes of the data: the first row of each half of the strips, and the top row of the bottom rails.
    private const int TopRowY = 3 * Pitch;
    private const int BottomRowY = 10 * Pitch;
    private const int BottomRailY = 16 * Pitch;

    public void Draw(IPainter painter)
    {
        const double right = (Columns - 1) * Pitch;
        RailLine(painter, right, -0.6 * Pitch, PlusRail);
        RailLine(painter, right, 1.6 * Pitch, MinusRail);
        RailLine(painter, right, BottomRailY - 0.6 * Pitch, PlusRail);
        RailLine(painter, right, BottomRailY + 1.6 * Pitch, MinusRail);

        // Row letters at both ends of the strips, column numbers above and below them.
        const string rows = "abcdefghij";
        for (var row = 0; row < rows.Length; row++)
        {
            var y = row < 5 ? TopRowY + row * Pitch : BottomRowY + (row - 5) * Pitch;
            var name = PaintText.Raw(rows[row].ToString());
            painter.Text(name, new(-0.8 * Pitch, y), TextSize, Printing, TextAlignment.Centre);
            painter.Text(name, new(right + 0.8 * Pitch, y), TextSize, Printing, TextAlignment.Centre);
        }

        for (var column = 1; column <= Columns; column++)
        {
            if (column != 1 && column % 5 != 0)
                continue;

            var number = PaintText.Raw(column.ToString(CultureInfo.InvariantCulture));
            var x = (column - 1) * Pitch;
            painter.Text(number, new(x, 2.2 * Pitch), TextSize, Printing, TextAlignment.Centre);
            painter.Text(number, new(x, 14.8 * Pitch), TextSize, Printing, TextAlignment.Centre);
        }
    }

    private static void RailLine(IPainter painter, double right, double y, PaintColor colour) =>
        painter.Line(new(0, y), new(right, y), new(colour, LineThickness));
}
