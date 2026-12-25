using System.Globalization;
using Electronic.Contract;

namespace Electronic.App.Workbenches;

/// <summary>A pin named on the workbench, at any zoom.</summary>
/// <param name="At">Where the pin is on the workbench.</param>
/// <param name="Text">Its number and its name.</param>
internal sealed record PinTag(PaintPoint At, string Text);

/// <summary>
/// The names of a part's pins written on it, from its data alone: on a chip inside its body along each row, facing each
/// leg; beside each lead of a part with two leads. A part has them once a pin's name says more than its number. They show
/// once their text is about <see cref="MinimumPixels"/> tall on screen. Pin names are never translated.
/// </summary>
/// <remarks>Brought over from PinLabels.cs in V1 (6502-builder, c25b817).</remarks>
internal static class PinLabels
{
    /// <summary>How tall a label's text must be on screen, in pixels, to be drawn.</summary>
    public const double MinimumPixels = 8;

    /// <summary>The largest a label's text gets, in thousandths of an inch.</summary>
    public const double LargestMils = 40;

    /// <summary>How tall a tag's text is on screen, in pixels, whatever the zoom.</summary>
    public const double TagPixels = 13;

    // Generous, so that a label never runs into the name.
    private const double CharacterWidth = 0.62;
    private const double CapitalHeight = 0.72;
    private const double Inset = 8;
    private const double LeadGap = 40;

    public static readonly PaintColor Ink = new(0xB4, 0xB4, 0xAC);
    public static readonly PaintColor Plate = new(0x1A, 0x1A, 0x1C, 0xD8);
    public static readonly PaintColor TagInk = new(0xF4, 0xF4, 0xEE);

    public static bool Has(PartData data) =>
        data.Package is DipPackage or TwoLeadPackage && data.Pins.Any(pin => pin.Name != Number(pin.Number));

    /// <summary>The number and name of a pin, such as <c>40 · RESB</c>, or its number alone.</summary>
    public static string Tag(PartData data, int pin)
    {
        var name = data.Pins[pin - 1].Name;
        var number = Number(pin);
        return name == number ? number : $"{number} · {name}";
    }

    /// <summary>How tall the labels' text is, in thousandths of an inch: as large as the room beside the name allows.</summary>
    public static double SizeMils(PartData data)
    {
        if (data.Package is not DipPackage)
            return LargestMils;

        var body = PackageGeometry.Body(data, []);
        var name = Math.Min(80, body.Height * 0.42) * CapitalHeight;
        var room = (body.Height - name) / 2 - 2 * Inset;
        var longest = Math.Max(1, data.Pins.Max(pin => pin.Name.Length));
        return Math.Min(LargestMils, room / (CharacterWidth * longest));
    }

    public static bool AreLegible(PartData data, double zoom) =>
        SizeMils(data) * Camera.PixelsPerMil * zoom >= MinimumPixels * (1 - 1e-9);

    public static void Draw(IPainter workbench, PartData data, PaintPoint origin, IReadOnlyList<PaintPoint> pins, double zoom)
    {
        if (!Has(data) || !AreLegible(data, zoom))
            return;

        switch (data.Package)
        {
            case DipPackage dip: Dip(workbench, data, dip, origin); break;
            case TwoLeadPackage when pins.Count == 2: Leads(workbench, data, pins); break;
        }
    }

    /// <summary>Draws a tag beside the point it names, at the same size on screen whatever the zoom.</summary>
    public static void DrawTag(IPainter workbench, PinTag tag, double zoom)
    {
        var mils = 1 / (Camera.PixelsPerMil * zoom);
        var size = TagPixels * mils;
        var at = tag.At + new PaintPoint(14 * mils, -16 * mils);
        var width = tag.Text.Length * CharacterWidth * size;
        workbench.Rectangle(new(at.X - 4 * mils, at.Y - size * 0.75, width + 8 * mils, size * 1.5), Plate, cornerRadius: 4 * mils);
        workbench.Text(PaintText.Raw(tag.Text), at, size, TagInk);
    }

    private static void Dip(IPainter workbench, PartData data, DipPackage dip, PaintPoint origin)
    {
        var offsets = PinLayout.Offsets(dip);
        var body = PackageGeometry.Body(data, offsets);
        var rows = dip.Width.RowSpacingMils();
        var size = SizeMils(data);
        for (var pin = 1; pin <= offsets.Length; pin++)
        {
            // From the edge by its leg, inwards: up from the bottom row, down from the top one.
            var offset = offsets[pin - 1];
            var bottom = offset.Y > -rows / 2.0;
            var at = origin + new PaintPoint(offset.X, bottom ? body.Bottom - Inset : body.Y + Inset);
            var text = PaintText.Raw(data.Pins[pin - 1].Name);
            if (workbench is IUpwardTextPainter upward)
                upward.TextUpwards(text, at, size, Ink, bottom ? TextAlignment.Left : TextAlignment.Right);
            else
                workbench.Text(text, at, size, Ink, TextAlignment.Centre);
        }
    }

    // Each lead's name just beyond its hole, away from the other lead, level, on a plate.
    private static void Leads(IPainter workbench, PartData data, IReadOnlyList<PaintPoint> pins)
    {
        var (dx, dy) = (pins[1].X - pins[0].X, pins[1].Y - pins[0].Y);
        var length = Math.Sqrt(dx * dx + dy * dy);
        var along = length == 0 ? new PaintPoint(1, 0) : new(dx / length, dy / length);
        const double size = LargestMils;
        for (var pin = 1; pin <= 2; pin++)
        {
            var away = pin == 1 ? new(-along.X, -along.Y) : along;
            var name = data.Pins[pin - 1].Name;
            var width = name.Length * CharacterWidth * size;
            var level = Math.Abs(away.X) >= Math.Abs(away.Y);
            var at = pins[pin - 1] + new PaintPoint(away.X * (level ? LeadGap : 0), away.Y * (LeadGap + (level ? 0 : size / 2)));
            var alignment = !level ? TextAlignment.Centre : away.X > 0 ? TextAlignment.Left : TextAlignment.Right;
            var left = alignment switch
            {
                TextAlignment.Left => at.X,
                TextAlignment.Right => at.X - width,
                _ => at.X - width / 2,
            };
            workbench.Rectangle(new(left - 6, at.Y - size * 0.7, width + 12, size * 1.4), Plate, cornerRadius: 6);
            workbench.Text(PaintText.Raw(name), at, size, Ink, alignment);
        }
    }

    private static string Number(int pin) => pin.ToString(CultureInfo.InvariantCulture);
}
