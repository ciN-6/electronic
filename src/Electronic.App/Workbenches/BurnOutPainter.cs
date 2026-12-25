using Electronic.Contract;

namespace Electronic.App.Workbenches;

/// <summary>
/// What shows that a part burnt out: a discreet scorch mark that stays on it, and a cloud of smoke that rises for
/// <see cref="SmokeSeconds"/>. Both are drawn in the workbench's coordinates. The smoke is a function of its age alone, so it
/// lasts as long whatever the frame rate.
/// </summary>
/// <remarks>Brought over from BurnOutPainter.cs in V1 (6502-builder, c25b817).</remarks>
internal static class BurnOutPainter
{
    public const double SmokeSeconds = 3;

    private static readonly PaintColor Scorch = new(0x12, 0x0E, 0x0A);

    private static readonly PaintColor Ash = new(0xB8, 0xB0, 0xA4);

    private static readonly PaintColor Smoke = new(0x6E, 0x6E, 0x72);

    /// <summary>How many puffs the cloud is made of, each leaving a little after the one before.</summary>
    private const int Puffs = 6;

    /// <summary>How long a puff takes to leave after the one before, in seconds.</summary>
    private const double Delay = 0.3;

    /// <summary>The scorch mark: a dark stain with a few cracks, at the middle of the part's body.</summary>
    public static void DrawMark(IPainter workbench, PaintRectangle body)
    {
        var centre = body.Centre;
        var radius = Radius(body);
        workbench.Ellipse(centre, radius * 1.3, radius * 1.05, Scorch.WithAlpha(0x55), new PaintStroke(Ash.WithAlpha(0x90), Math.Max(6, radius * 0.08)));
        workbench.Ellipse(new PaintPoint(centre.X + radius * 0.1, centre.Y + radius * 0.05), radius * 0.7, radius * 0.55, Scorch.WithAlpha(0xD0));
        var crack = new PaintStroke(Scorch.WithAlpha(0xC0), Math.Max(6, radius * 0.06), RoundCaps: true);
        workbench.Line(new PaintPoint(centre.X - radius * 0.2, centre.Y - radius * 0.1), new PaintPoint(centre.X - radius * 0.9, centre.Y - radius * 0.55), crack);
        workbench.Line(new PaintPoint(centre.X + radius * 0.15, centre.Y + radius * 0.1), new PaintPoint(centre.X + radius * 0.85, centre.Y + radius * 0.6), crack);
        workbench.Line(new PaintPoint(centre.X, centre.Y + radius * 0.1), new PaintPoint(centre.X - radius * 0.35, centre.Y + radius * 0.85), crack);
    }

    /// <summary>The smoke of a part <paramref name="age"/> seconds after it burnt out: nothing from <see cref="SmokeSeconds"/> on.</summary>
    public static void DrawSmoke(IPainter workbench, PaintRectangle body, double age)
    {
        if (age < 0 || age >= SmokeSeconds)
            return;

        var centre = body.Centre;
        var radius = Radius(body);
        var life = SmokeSeconds - (Puffs - 1) * Delay;
        for (var puff = 0; puff < Puffs; puff++)
        {
            var t = age - puff * Delay;
            if (t < 0 || t >= life)
                continue;

            // Each puff rises and sways on its own side; it grows and thins as it goes.
            var progress = t / life;
            var side = puff % 2 == 0 ? 1 : -1;
            var sway = side * radius * 0.5 * Math.Sin(progress * Math.PI * 1.5 + puff);
            var at = new PaintPoint(centre.X + sway + side * radius * 0.15 * puff / Puffs, centre.Y - radius * 0.3 - progress * radius * 5);
            var size = radius * (0.7 + 1.3 * progress);
            var fade = Math.Min(1, t / 0.15) * (1 - progress);
            workbench.Ellipse(at, size, size * 0.85, Smoke.WithAlpha((byte)(0xC0 * fade)));
            workbench.Ellipse(new PaintPoint(at.X - size * 0.15, at.Y - size * 0.15), size * 0.55, size * 0.5, Smoke.WithAlpha((byte)(0x70 * fade)));
        }
    }

    /// <summary>A third of the part's smaller side, between a little and a lot: a LED's stain is not a chip's.</summary>
    private static double Radius(PaintRectangle body) => Math.Clamp(Math.Min(body.Width, body.Height) * 0.3, 60, 220);
}
