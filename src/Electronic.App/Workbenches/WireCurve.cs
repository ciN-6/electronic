using Electronic.Contract;

namespace Electronic.App.Workbenches;

/// <summary>
/// The curve a wire is drawn along and clicked on: it sags a little, in proportion to its length up to a ceiling, always
/// towards the same side of the screen, whichever end it was drawn from, so that parallel wires stay parallel.
/// </summary>
/// <remarks>Brought over from WireCurve.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class WireCurve
{
    /// <summary>How far a wire sags at its middle, as a fraction of its length.</summary>
    public const double SagRatio = 0.08;

    /// <summary>How far a wire sags at most, in thousandths of an inch.</summary>
    public const double MaxSagMils = 120;

    private const int SampleCount = 16;

    private WireCurve(PaintPoint start, PaintPoint control1, PaintPoint control2, PaintPoint end)
    {
        (Start, Control1, Control2, End) = (start, control1, control2, end);
        var samples = new PaintPoint[SampleCount + 1];
        for (var i = 0; i <= SampleCount; i++)
            samples[i] = PointAt(i / (double)SampleCount);
        Samples = samples;
    }

    public PaintPoint Start { get; }

    public PaintPoint Control1 { get; }

    public PaintPoint Control2 { get; }

    public PaintPoint End { get; }

    /// <summary>Points along it, the start first.</summary>
    public IReadOnlyList<PaintPoint> Samples { get; }

    public static WireCurve Between(PaintPoint from, PaintPoint to)
    {
        var (dx, dy) = (to.X - from.X, to.Y - from.Y);
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 1e-3)
            return new(from, from, to, to);

        var normal = new PaintPoint(-dy / length, dx / length);
        if (normal.Y < -1e-9 || (Math.Abs(normal.Y) <= 1e-9 && normal.X < 0))
            normal = new(-normal.X, -normal.Y);

        // A cubic whose two controls sit 4/3 of the sag off the chord sags by exactly the sag at its middle.
        var push = Math.Min(length * SagRatio, MaxSagMils) * 4 / 3;
        var offset = new PaintPoint(normal.X * push, normal.Y * push);
        return new(from, Lerp(from, to, 1.0 / 3) + offset, Lerp(from, to, 2.0 / 3) + offset, to);
    }

    public PaintPath ToPath() => new PaintPathBuilder(Start).CubicTo(Control1, Control2, End).Build();

    /// <summary>
    /// The curve with about <paramref name="mils"/> taken off each end, where the stripped ends of a wire show; the whole
    /// curve when it is too short.
    /// </summary>
    public WireCurve Trimmed(double mils)
    {
        var length = 0.0;
        for (var i = 1; i < Samples.Count; i++)
            length += Distance(Samples[i - 1], Samples[i]);
        if (length < 3 * mils)
            return this;

        var t = mils / length;
        var (head, _) = Split(this, 1 - t);
        var (_, middle) = Split(head, t / (1 - t));
        return middle;
    }

    public double DistanceTo(PaintPoint point)
    {
        var best = double.MaxValue;
        for (var i = 1; i < Samples.Count; i++)
            best = Math.Min(best, DistanceToSegment(point, Samples[i - 1], Samples[i]));
        return best;
    }

    private PaintPoint PointAt(double t)
    {
        var (a, b) = (Lerp(Start, Control1, t), Lerp(Control1, Control2, t));
        var c = Lerp(Control2, End, t);
        return Lerp(Lerp(a, b, t), Lerp(b, c, t), t);
    }

    private static (WireCurve Head, WireCurve Tail) Split(WireCurve curve, double t)
    {
        var a = Lerp(curve.Start, curve.Control1, t);
        var b = Lerp(curve.Control1, curve.Control2, t);
        var c = Lerp(curve.Control2, curve.End, t);
        var ab = Lerp(a, b, t);
        var bc = Lerp(b, c, t);
        var middle = Lerp(ab, bc, t);
        return (new(curve.Start, a, ab, middle), new(middle, bc, c, curve.End));
    }

    private static PaintPoint Lerp(PaintPoint a, PaintPoint b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    private static double Distance(PaintPoint a, PaintPoint b) =>
        Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static double DistanceToSegment(PaintPoint point, PaintPoint a, PaintPoint b)
    {
        var length = (b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y);
        if (length == 0)
            return Distance(point, a);
        var t = Math.Clamp(((point.X - a.X) * (b.X - a.X) + (point.Y - a.Y) * (b.Y - a.Y)) / length, 0, 1);
        return Distance(point, Lerp(a, b, t));
    }
}
