namespace Electronic.Simulation.Nets;

/// <summary>
/// A net as counted from one ground: that of the chips reading it, or the host's. It stands for what is worked out of a net
/// apart, and for what it keeps once nothing holds it.
/// </summary>
internal sealed class View(Net net, Net? ground)
{
    /// <summary>How long a released net keeps its voltage, in nanoseconds (ADR-0018).</summary>
    public const long Retention = 5000;

    /// <summary>The levels of a pin.</summary>
    public const int Low = 0, High = 1, Undefined = 2;

    public Net Net { get; } = net;

    /// <summary>What it counts from; <see langword="null"/> for the host.</summary>
    public Net? Ground { get; } = ground;

    public bool IsHeld;
    public double Volts;
    public long ReleasedAt = long.MinValue / 2;

    public void Hold(double volts)
    {
        IsHeld = true;
        Volts = Snap(volts);
    }

    public void Release(long now)
    {
        if (!IsHeld) return;
        IsHeld = false;
        ReleasedAt = now;
    }

    public int LevelAt(long now, double lowVolts, double highVolts) =>
        !IsHeld && now - Retention >= ReleasedAt ? Undefined : Volts >= highVolts ? High : Volts <= lowVolts ? Low : Undefined;

    /// <summary>
    /// Rounded to the nanovolt: the word-parallel path and the solver must not fall on two sides of a threshold by the last
    /// bit of a sum.
    /// </summary>
    public static double Snap(double volts) => Math.Round(volts * 1e9) / 1e9 + 0.0;
}
