namespace Electronic.Contract;

/// <summary>
/// What a part draws itself with, with no graphics toolkit. Coordinates are in thousandths of an inch from the origin of
/// the part, x to the right and y down: pin 1 of a DIP or a module, the first of two leads, the origin of the holes of a
/// board.
/// </summary>
/// <remarks>Brought over from Painting.cs in V1 (6502-builder, c25b817).</remarks>
public interface IPainter
{
    /// <summary>Where each pin of the part is, pin <c>n</c> at index <c>n − 1</c>.</summary>
    IReadOnlyList<PaintPoint> Pins { get; }

    /// <summary>The id of the grade of the part being drawn.</summary>
    string Grade { get; }

    /// <summary>Where each control of the part is set, in the order of its data.</summary>
    IReadOnlyList<int> Controls { get; }

    /// <summary>How many positions of each control the grade of the part opens, in the order of its data.</summary>
    IReadOnlyList<int> OpenPositions { get; }

    /// <summary>
    /// What each one-way element of the part shows, in the order of its data; empty while the power is off, and always in
    /// <see cref="IPart.Draw"/>.
    /// </summary>
    IReadOnlyList<ElementLight> Elements { get; }

    /// <summary>Pixels of the screen for a thousandth of an inch: what to leave out as too small to see.</summary>
    double PixelsPerMil { get; }

    void Line(PaintPoint from, PaintPoint to, PaintStroke stroke);

    void Rectangle(PaintRectangle rectangle, PaintColor? fill, PaintStroke? stroke = null, double cornerRadius = 0);

    void Ellipse(PaintPoint centre, double radiusX, double radiusY, PaintColor? fill, PaintStroke? stroke = null);

    void Path(PaintPath path, PaintColor? fill, PaintStroke? stroke = null);

    /// <param name="at">The middle of the height of the text, at the end <paramref name="alignment"/> says.</param>
    /// <param name="size">The height of its letters, in thousandths of an inch.</param>
    void Text(PaintText text, PaintPoint at, double size, PaintColor colour, TextAlignment alignment = TextAlignment.Left);
}

/// <summary>What a one-way element shows, such as an LED.</summary>
/// <param name="Brightness">From 0 to 1, averaged since it was last drawn.</param>
/// <param name="Overload">How close it is to burning out, from 0 to 1.</param>
public readonly record struct ElementLight(double Brightness, double Overload);

public readonly record struct PaintPoint(double X, double Y)
{
    public static PaintPoint operator +(PaintPoint a, PaintPoint b) => new(a.X + b.X, a.Y + b.Y);

    public static PaintPoint operator -(PaintPoint a, PaintPoint b) => new(a.X - b.X, a.Y - b.Y);
}

/// <summary>From its top left corner.</summary>
public readonly record struct PaintRectangle(double X, double Y, double Width, double Height)
{
    /// <summary>Between two corners, in any order.</summary>
    public static PaintRectangle Between(PaintPoint a, PaintPoint b) =>
        new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    public double Right => X + Width;

    public double Bottom => Y + Height;

    public PaintPoint Centre => new(X + Width / 2, Y + Height / 2);

    /// <summary>Grown by <paramref name="margin"/> on every side.</summary>
    public PaintRectangle Inflate(double margin) => new(X - margin, Y - margin, Width + 2 * margin, Height + 2 * margin);

    /// <summary>Edges included.</summary>
    public bool Contains(PaintPoint point) => point.X >= X && point.X <= Right && point.Y >= Y && point.Y <= Bottom;
}

public readonly record struct PaintColor(byte R, byte G, byte B, byte A = 255)
{
    public PaintColor WithAlpha(byte alpha) => this with { A = alpha };
}

/// <param name="Thickness">In thousandths of an inch.</param>
/// <param name="RoundCaps">Rounded ends, as a wire's, rather than cut square.</param>
public readonly record struct PaintStroke(PaintColor Colour, double Thickness, bool RoundCaps = false);

/// <summary>Which end of a text its anchor point is.</summary>
public enum TextAlignment
{
    Left,
    Centre,
    Right,
}

/// <summary>
/// A text a part draws: a message the view translates, or a marking shown as it is, such as a silkscreen. It is one or
/// the other.
/// </summary>
public sealed record PaintText
{
    private PaintText(Message? message, string? marking)
    {
        Message = message;
        Marking = marking;
    }

    public Message? Message { get; }

    public string? Marking { get; }

    public static PaintText Translated(Message message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return new(message, null);
    }

    public static PaintText Raw(string marking)
    {
        ArgumentNullException.ThrowIfNull(marking);
        return new(null, marking);
    }
}

/// <summary>An outline made of segments, the first a <see cref="Contract.MoveTo"/>.</summary>
public sealed class PaintPath
{
    internal PaintPath(IReadOnlyList<PathSegment> segments) => Segments = segments;

    public IReadOnlyList<PathSegment> Segments { get; }
}

/// <summary>Builds a <see cref="PaintPath"/> segment by segment, from a starting point.</summary>
public sealed class PaintPathBuilder
{
    private readonly List<PathSegment> _segments = [];

    public PaintPathBuilder(PaintPoint start) => _segments.Add(new MoveTo(start));

    /// <summary>Starts a new figure, not joined to the last one.</summary>
    public PaintPathBuilder MoveTo(PaintPoint to) => Add(new MoveTo(to));

    public PaintPathBuilder LineTo(PaintPoint to) => Add(new LineTo(to));

    /// <summary>An arc of a circle.</summary>
    public PaintPathBuilder ArcTo(PaintPoint to, double radius, bool clockwise, bool isLargeArc = false) =>
        Add(new ArcTo(to, radius, radius, clockwise, isLargeArc));

    /// <summary>An arc of an ellipse.</summary>
    public PaintPathBuilder ArcTo(PaintPoint to, double radiusX, double radiusY, bool clockwise, bool isLargeArc) =>
        Add(new ArcTo(to, radiusX, radiusY, clockwise, isLargeArc));

    public PaintPathBuilder QuadraticTo(PaintPoint control, PaintPoint to) => Add(new QuadraticTo(control, to));

    public PaintPathBuilder CubicTo(PaintPoint control1, PaintPoint control2, PaintPoint to) =>
        Add(new CubicTo(control1, control2, to));

    /// <summary>Closes the current figure back to its start.</summary>
    public PaintPathBuilder Close() => Add(new ClosePath());

    /// <summary>The path so far; the builder may go on without changing it.</summary>
    public PaintPath Build() => new([.. _segments]);

    private PaintPathBuilder Add(PathSegment segment)
    {
        _segments.Add(segment);
        return this;
    }
}

public abstract record PathSegment;

public sealed record MoveTo(PaintPoint To) : PathSegment;

public sealed record LineTo(PaintPoint To) : PathSegment;

public sealed record ArcTo(PaintPoint To, double RadiusX, double RadiusY, bool Clockwise, bool IsLargeArc) : PathSegment;

public sealed record QuadraticTo(PaintPoint Control, PaintPoint To) : PathSegment;

public sealed record CubicTo(PaintPoint Control1, PaintPoint Control2, PaintPoint To) : PathSegment;

public sealed record ClosePath : PathSegment;
