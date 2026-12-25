using Electronic.Contract;

namespace Electronic.App.Workbenches;

/// <summary>Draws the package a part's data declares, with no code from its mod, and wires.</summary>
/// <remarks>Brought over from PackagePainter.cs in V1 (6502-builder, c25b817).</remarks>
internal static class PackagePainter
{
    private const int Pitch = Package.PinPitchMils;

    /// <summary>How far each end of a wire is stripped, bare metal going into its hole.</summary>
    public const double StrippedMils = 45;

    public static readonly PaintColor BoardBody = new(0xEE, 0xEA, 0xE0);
    public static readonly PaintColor BoardEdge = new(0xC9, 0xC2, 0xB2);
    public static readonly PaintColor Groove = new(0xD8, 0xD2, 0xC4);
    public static readonly PaintColor HoleColour = new(0x4A, 0x48, 0x44);
    public static readonly PaintColor ChipBody = new(0x26, 0x26, 0x29);
    public static readonly PaintColor ChipEdge = new(0x3C, 0x3C, 0x40);
    public static readonly PaintColor ChipMarking = new(0xD8, 0xD8, 0xD0);
    public static readonly PaintColor Metal = new(0xB8, 0xBC, 0xC2);
    public static readonly PaintColor ModuleBody = new(0x1E, 0x5C, 0x3A);
    public static readonly PaintColor HeaderPin = new(0xD4, 0xB0, 0x48);
    public static readonly PaintColor LeadBody = new(0xD9, 0xC6, 0x98);

    /// <summary>The colours wires take in turn, by their id: red, black, blue, yellow, green, orange, white.</summary>
    public static readonly IReadOnlyList<PaintColor> WireColours =
    [
        new(0xD0, 0x30, 0x30), new(0x24, 0x24, 0x26), new(0x30, 0x60, 0xD0), new(0xE0, 0xC0, 0x30),
        new(0x30, 0xA0, 0x50), new(0xE0, 0x80, 0x30), new(0xEE, 0xEE, 0xEE),
    ];

    /// <summary>Draws the part's package in its own coordinates, its pins where <see cref="IPainter.Pins"/> says.</summary>
    /// <param name="marked">
    /// Whether a DIP or a module carries its name; a part whose own drawing goes over its package carries its own markings.
    /// </param>
    public static void Draw(IPainter painter, PartData data, bool marked = true)
    {
        var body = PackageGeometry.Body(data, painter.Pins);
        switch (data.Package)
        {
            case DipPackage dip: Dip(painter, data, dip, body, marked); break;
            case ModulePackage: Module(painter, data, body, marked); break;
            case TwoLeadPackage: TwoLeads(painter, painter.Pins); break;
            case BoardPackage: Board(painter, data.Holes, body); break;
        }
    }

    /// <summary>
    /// Draws a wire along its curve, in the colour its id gives it: a shadow, a coloured sheath with its sheen, and both
    /// ends stripped into their holes.
    /// </summary>
    public static void Wire(IPainter painter, WireCurve curve, int id)
    {
        var colour = WireColours[id % WireColours.Count];
        var sheath = curve.Trimmed(StrippedMils);

        // The bare ends, under the sheath.
        painter.Line(curve.Start, sheath.Start, new(Metal, 12, RoundCaps: true));
        painter.Line(curve.End, sheath.End, new(Metal, 12, RoundCaps: true));
        painter.Ellipse(curve.Start, 12, 12, Metal);
        painter.Ellipse(curve.End, 12, 12, Metal);

        painter.Path(Shifted(sheath, new(6, 10)), null, new(new(0, 0, 0, 0x50), 30, RoundCaps: true));
        painter.Path(sheath.ToPath(), null, new(Darker(colour), 30, RoundCaps: true));
        painter.Path(sheath.ToPath(), null, new(colour, 20, RoundCaps: true));
        painter.Path(Shifted(sheath, new(-3, -4)), null, new(Lighter(colour).WithAlpha(0xA0), 5, RoundCaps: true));
    }

    private static PaintPath Shifted(WireCurve curve, PaintPoint by) =>
        new PaintPathBuilder(curve.Start + by).CubicTo(curve.Control1 + by, curve.Control2 + by, curve.End + by).Build();

    private static PaintColor Lighter(PaintColor colour) => new(
        (byte)(colour.R + (255 - colour.R) * 0.55), (byte)(colour.G + (255 - colour.G) * 0.55),
        (byte)(colour.B + (255 - colour.B) * 0.55), colour.A);

    private static PaintColor Darker(PaintColor colour) =>
        new((byte)(colour.R * 0.7), (byte)(colour.G * 0.7), (byte)(colour.B * 0.7), colour.A);

    private static void Dip(IPainter painter, PartData data, DipPackage dip, PaintRectangle body, bool marked)
    {
        var rows = dip.Width.RowSpacingMils();
        foreach (var pin in painter.Pins)
        {
            // Each leg runs from the body's edge into its hole.
            var bottom = pin.Y > -rows / 2.0;
            var legTop = bottom ? body.Bottom - 5 : pin.Y - 14;
            var legBottom = bottom ? pin.Y + 14 : body.Y + 5;
            painter.Rectangle(new(pin.X - 20, legTop, 40, legBottom - legTop), Metal);
        }

        painter.Rectangle(body, ChipBody, new(ChipEdge, 8), cornerRadius: 12);

        // The notch at pin 1's end, and the dot beside pin 1.
        var middle = body.Y + body.Height / 2;
        var notch = new PaintPathBuilder(new(body.X, middle - 35))
            .ArcTo(new(body.X, middle + 35), 35, clockwise: true)
            .Close()
            .Build();
        painter.Path(notch, ChipEdge);
        painter.Ellipse(new(body.X + 45, body.Bottom - 40), 14, 14, ChipEdge);

        if (marked)
            Name(painter, data, body.Centre, Math.Min(80, body.Height * 0.42));
    }

    private static void Module(IPainter painter, PartData data, PaintRectangle body, bool marked)
    {
        painter.Rectangle(body, ModuleBody, new(Darker(ModuleBody), 10), cornerRadius: 20);
        foreach (var pin in painter.Pins)
        {
            painter.Rectangle(new(pin.X - 40, pin.Y - 40, 80, 80), Darker(ModuleBody));
            painter.Rectangle(new(pin.X - 16, pin.Y - 16, 32, 32), HeaderPin);
        }

        if (marked)
            Name(painter, data, body.Centre, 90);
    }

    private static void Name(IPainter painter, PartData data, PaintPoint at, double size) =>
        painter.Text(PaintText.Translated(new(data.NameKey)), at, size, ChipMarking, TextAlignment.Centre);

    private static void TwoLeads(IPainter painter, IReadOnlyList<PaintPoint> pins)
    {
        var (first, second) = (pins[0], pins[1]);
        painter.Line(first, second, new(Metal, 14, RoundCaps: true));

        // A body along the middle of the leads, turned as they are.
        var length = Math.Sqrt((second.X - first.X) * (second.X - first.X) + (second.Y - first.Y) * (second.Y - first.Y));
        if (length == 0)
            return;
        var (ux, uy) = ((second.X - first.X) / length, (second.Y - first.Y) / length);
        var half = Math.Min(130, length * 0.32);
        const double width = 45;
        var centre = new PaintPoint((first.X + second.X) / 2, (first.Y + second.Y) / 2);
        PaintPoint Corner(double along, double across) => new(centre.X + ux * along - uy * across, centre.Y + uy * along + ux * across);
        var outline = new PaintPathBuilder(Corner(-half, -width))
            .LineTo(Corner(half, -width))
            .LineTo(Corner(half, width))
            .LineTo(Corner(-half, width))
            .Close()
            .Build();
        painter.Path(outline, LeadBody, new(Darker(LeadBody), 8));
    }

    private static void Board(IPainter painter, IReadOnlyList<Hole> holes, PaintRectangle body)
    {
        painter.Rectangle(body, BoardBody, new(BoardEdge, 10), cornerRadius: 40);

        // A groove where the widest gap between rows of holes is, if one is at least three pitches wide.
        var rows = holes.Select(hole => hole.Y).Distinct().Order().ToList();
        var (gap, below) = (0, 0);
        for (var i = 1; i < rows.Count; i++)
        {
            if (rows[i] - rows[i - 1] > gap)
                (gap, below) = (rows[i] - rows[i - 1], rows[i]);
        }

        if (gap >= 3 * Pitch)
            painter.Rectangle(new(body.X + 20, below - gap / 2.0 - 40, body.Width - 40, 80), Groove);

        foreach (var hole in holes)
            painter.Rectangle(new(hole.X - 16, hole.Y - 16, 32, 32), HoleColour, cornerRadius: 4);
    }
}
