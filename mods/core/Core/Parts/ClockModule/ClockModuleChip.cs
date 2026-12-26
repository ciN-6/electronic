using System.Collections.Immutable;
using Electronic.Contract.Chips;

namespace Core.Parts.ClockModule;

/// <summary>
/// The chip of the clock module. Powered, it drives CLK, timing its own edges: in run mode a square wave (50 % duty cycle)
/// at the frequency its selector shows, in step mode one clean pulse, without bounce, for each press of its step button.
/// Changing the frequency or the mode starts anew. The host never sets the selector past what the grade opens, so the chip
/// does not know its grade.
/// </summary>
/// <remarks>Brought over from ClockModule.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class ClockModuleChip : IChip
{
    /// <summary>Its controls, by rank: the frequency selector, the run/step switch (on is step) and the step button.</summary>
    public const int Frequency = 0, StepMode = 1, Step = 2;

    /// <summary>How long CLK stays high after a press of the step button, whatever the press lasts: 20 ms.</summary>
    public const long PulseNanoseconds = 20_000_000;

    /// <summary>The number of CLK.</summary>
    private const int Clk = 3;

    /// <summary>The frequencies of the selector's positions, in hertz: steps of 1, 2 and 5.</summary>
    public static readonly ImmutableArray<int> Frequencies = [1, 2, 5, 10, 20, 50, 100, 200, 500];

    private PinGroup _clk;
    private bool _high, _pulsing;

    // The controls as last seen: a control that moves does not say which.
    private int _frequency, _stepMode, _step;

    public void Declare(IPinDeclarations pins) => _clk = pins.Group([Clk]);

    public void PowerOn(in Pins pins)
    {
        _frequency = pins.Control(Frequency);
        _stepMode = pins.Control(StepMode);
        _step = pins.Control(Step);
        _pulsing = false;
        Set(in pins, high: false);
        if (_stepMode == 0)
            pins.WakeIn(HalfPeriod);
    }

    public void Wake(in Pins pins)
    {
        var frequency = pins.Control(Frequency);
        var stepMode = pins.Control(StepMode);
        var step = pins.Control(Step);
        var pressed = step == 1 && _step == 0;
        _step = step;

        if (frequency != _frequency || stepMode != _stepMode)
        {
            // The edges planned no longer hold: in run mode the next one is half a period from now, at the level CLK is at.
            _frequency = frequency;
            _stepMode = stepMode;
            _pulsing = false;
            if (stepMode == 1)
                Set(in pins, high: false);
            else
                pins.WakeIn(HalfPeriod);
        }
        else if (pins.TimeIsUp)
        {
            // In step mode, the end of a pulse, or a time asked for before the switch moved.
            if (_stepMode == 1)
            {
                _pulsing = false;
                Set(in pins, high: false);
            }
            else
            {
                Set(in pins, !_high);
                pins.WakeIn(HalfPeriod);
            }
        }

        // A press in step mode starts a pulse, unless one is under way; releasing does nothing.
        if (pressed && _stepMode == 1 && !_pulsing)
        {
            _pulsing = true;
            Set(in pins, high: true);
            pins.WakeIn(PulseNanoseconds);
        }
    }

    private long HalfPeriod => 500_000_000L / Frequencies[Math.Clamp(_frequency, 0, Frequencies.Length - 1)];

    private void Set(in Pins pins, bool high)
    {
        _high = high;
        pins.Write(_clk, high ? 1 : 0);
    }
}
