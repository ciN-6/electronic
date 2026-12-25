namespace Electronic.Simulation.Timing;

/// <summary>
/// The overload of one element that declares a maximum current, and when it burns out (from V1). Above the limit it grows
/// by (current ÷ limit − 1) per simulated second; at 1 the element burns out. It never goes down.
/// </summary>
/// <remarks>The current is constant between two calls to <see cref="Follow"/>, so the instant is exact.</remarks>
internal sealed class ElementOverload(double maxAmperes)
{
    private const double NanosecondsPerSecond = 1e9;

    /// <summary>What rounding may add to the time left, in nanoseconds, far under one: it must not cost a whole nanosecond more.</summary>
    private const double Rounding = 0.01;

    private double _sum;
    private double _perSecond;
    private long _since;

    /// <summary>When the element burns out if its current stays as it is; <see cref="long.MaxValue"/> while within its limit.</summary>
    public long BurnsAt { get; private set; } = long.MaxValue;

    /// <summary>The current through the element is this one from now on, whichever way it goes.</summary>
    public void Follow(double amperes, long now)
    {
        var perSecond = Math.Max(0, Math.Abs(amperes) / maxAmperes - 1);
        if (perSecond == _perSecond) return;

        _sum = At(now);
        _since = now;
        _perSecond = perSecond;
        BurnsAt = long.MaxValue;
        if (perSecond > 0)
        {
            var left = Math.Max(0, Math.Ceiling((1 - _sum) / perSecond * NanosecondsPerSecond - Rounding));
            if (left < long.MaxValue - now)
                BurnsAt = now + (long)left;
        }
    }

    /// <summary>The overload at an instant no earlier than the last call to <see cref="Follow"/>, from 0 to 1.</summary>
    public double At(long now) => Math.Min(1, _sum + _perSecond * (now - _since) / NanosecondsPerSecond);

    /// <summary>The element has burnt: its overload stays full.</summary>
    public void Fill()
    {
        _sum = 1;
        _perSecond = 0;
        BurnsAt = long.MaxValue;
    }
}
