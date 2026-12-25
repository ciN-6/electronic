using Electronic.Contract.Chips;
using Electronic.Simulation.Parts;
using Electronic.Simulation.Timing;

namespace Electronic.Simulation.Nets;

/// <summary>
/// Tells the chips what their pins see change, judged pin by pin on 0, 1 and undefined: a net is noted before it is worked
/// out, and compared after. Keeps the chips to wake.
/// </summary>
internal sealed class PinWatch(Timeline time, NetBits bits, int chips)
{
    /// <summary>The chips to wake at this instant.</summary>
    public readonly ChipState[] Listed = new ChipState[chips];

    /// <summary>The chips with a change on a group that wakes after its delay.</summary>
    public readonly ChipState[] Touched = new ChipState[chips];

    public int ListedCount, TouchedCount;

    public void List(ChipState chip)
    {
        if (chip.IsListed) return;
        chip.IsListed = true;
        Listed[ListedCount++] = chip;
    }

    public int LevelOf(PinState pin)
    {
        var net = pin.Net;
        if ((bits.Apart[net.Word] & net.Mask) == 0)
            return (bits.Level[net.Word] & net.Mask) != 0 ? View.High : View.Low;

        var thresholds = pin.Group.Chip.Part.Data.Thresholds;
        return pin.View.LevelAt(time.Now, thresholds.LowVolts, thresholds.HighVolts);
    }

    public void Note(Net net)
    {
        var pins = net.Pins;
        for (var i = 0; i < pins.Length; i++)
            pins[i].Had = LevelOf(pins[i]);
    }

    public void Compare(Net net)
    {
        var pins = net.Pins;
        for (var i = 0; i < pins.Length; i++)
            Compare(pins[i], LevelOf(pins[i]));
    }

    /// <summary>The pin now reads <paramref name="level"/>. Going undefined wakes nothing and re-arms nothing.</summary>
    public void Compare(PinState pin, int level)
    {
        var group = pin.Group;
        var chip = group.Chip;
        if (level == View.Undefined || group.Wake == WakeOn.Never || !chip.IsOn || chip.PowerOnPending) return;

        if (group.Wake == WakeOn.Change)
        {
            if (pin.Had == level) return;
            group.LastChange = time.Now;
            if (chip.IsTouched) return;
            chip.IsTouched = true;
            Touched[TouchedCount++] = chip;
            return;
        }

        var last = pin.LastDefined;
        pin.LastDefined = level;
        if (last < 0 || last == level) return;
        if (level == View.High) group.RoseAt = time.Pass;
        else group.FellAt = time.Pass;
        if (group.Wake == (level == View.High ? WakeOn.Fall : WakeOn.Rise)) return;
        List(chip);
    }

    /// <summary>A chip just powered on: its edges are measured from what its pins show now.</summary>
    public void Forget(ChipState chip)
    {
        for (var g = 0; g < chip.Groups.Length; g++)
        {
            var pins = chip.Groups[g].Pins;
            for (var i = 0; i < pins.Length; i++)
            {
                var level = LevelOf(pins[i]);
                pins[i].LastDefined = level == View.Undefined ? -1 : level;
            }
        }
    }
}
