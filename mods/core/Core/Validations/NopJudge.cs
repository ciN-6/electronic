using Core.Contract;
using Electronic.Contract;

namespace Core.Validations;

/// <summary>
/// Reads which of exactly three LEDs are lit. A work unit is one step of the count, 7 being followed by 0, the LEDs lying
/// in any order: it keeps the orders that still agree with what it has seen, and breaks when none is left. A pattern counts
/// once it has held for <see cref="HoldNanoseconds"/>, because three lines need not change at one instant; it is decided at
/// the next change.
/// </summary>
public sealed class NopJudge : IJudge
{
    public const long HoldNanoseconds = 100;

    private const int Leds = 3, AllOrders = 0b11_1111;

    // For each of the six orders, the bit of the count each LED shows.
    private static ReadOnlySpan<byte> Orders => [0, 1, 2, 0, 2, 1, 1, 0, 2, 1, 2, 0, 2, 0, 1, 2, 1, 0];

    private int _pattern, _orders;
    private long _since;

    // The last pattern counted; -1 before the first.
    private int _counted;

    public void Begin(in ObservedParts parts, IJudgeContext context)
    {
        _counted = -1;
        _pattern = parts.Count == Leds ? Read(parts) : 0;
        _since = parts.Now;
    }

    public void Observe(in ObservedParts parts, IJudgeContext context)
    {
        if (parts.Count != Leds)
            return;

        var pattern = Read(parts);
        if (pattern == _pattern)
            return;

        if (parts.Now - _since >= HoldNanoseconds)
            Count(_pattern, context);
        _pattern = pattern;
        _since = parts.Now;
    }

    /// <summary>Bit i is whether the i-th LED is lit.</summary>
    private static int Read(in ObservedParts parts)
    {
        var pattern = 0;
        for (var led = 0; led < Leds; led++)
        {
            if (parts.IsLit(led, 0))
                pattern |= 1 << led;
        }

        return pattern;
    }

    private void Count(int pattern, IJudgeContext context)
    {
        // What held before a short glitch and after it is one step.
        if (pattern == _counted)
            return;

        if (_counted < 0)
        {
            _orders = AllOrders;
            context.StartTrial();
        }
        else
        {
            var agreeing = 0;
            int expected = 0, received = 0;
            for (var order = 5; order >= 0; order--)
            {
                if ((_orders & (1 << order)) == 0)
                    continue;

                var next = (Number(_counted, order) + 1) & 7;
                var shown = Number(pattern, order);
                if (shown == next)
                    agreeing |= 1 << order;
                (expected, received) = (next, shown);
            }

            if (agreeing != 0)
            {
                _orders = agreeing;
                context.WorkUnit();
            }
            else
            {
                // Said in the first order that still agreed; the next trial starts from this pattern.
                context.Break(expected, received);
                _orders = AllOrders;
                context.StartTrial();
            }
        }

        _counted = pattern;
    }

    /// <summary>The number the LEDs show, read in one order.</summary>
    private static int Number(int pattern, int order)
    {
        var number = 0;
        for (var led = 0; led < Leds; led++)
            number |= ((pattern >> led) & 1) << Orders[order * Leds + led];
        return number;
    }
}
