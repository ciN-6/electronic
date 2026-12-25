namespace Electronic.Simulation.Timing;

/// <summary>
/// The overload of what stands a fault for 0.5 s of simulated time in all: a supply in a short, a chip fed the wrong voltage
/// (ADR-0017). Counted in whole nanoseconds; it never goes down.
/// </summary>
internal sealed class FaultClock
{
    public const long Limit = 500_000_000;

    private long _sum;
    private long _since;
    private bool _active;

    public long BurnsAt => _active ? Timeline.After(_since, Limit - _sum) : Timeline.Never;

    /// <summary>Whether the fault is there from now on.</summary>
    public void Follow(bool active, long now)
    {
        if (active == _active) return;
        if (_active) _sum += now - _since;
        _since = now;
        _active = active;
    }

    /// <summary>The overload, from 0 to 1.</summary>
    public double At(long now) => Math.Min(1.0, (double)(_sum + (_active ? now - _since : 0)) / Limit);

    public void Fill()
    {
        _sum = Limit;
        _active = false;
    }
}
