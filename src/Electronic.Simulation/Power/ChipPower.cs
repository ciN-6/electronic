using Electronic.Simulation.Parts;

namespace Electronic.Simulation.Power;

/// <summary>Whether a chip runs on what the rails give it (ADR-0017).</summary>
internal static class ChipPower
{
    private const double Tolerance = 1e-9;

    /// <summary>Switches the chip on or off as its pins stand. Off, everything it was doing is dropped.</summary>
    public static void Refresh(ChipState chip, long now)
    {
        var range = chip.Part.Data.Power!;
        var allFed = true;
        var overfed = false;
        for (var p = 0; p < chip.PowerNets.Length; p++)
        {
            var power = chip.PowerNets[p];
            for (var g = 0; g < chip.GroundNets.Length; g++)
            {
                var ground = chip.GroundNets[g];
                if (!power.IsHeld || !ground.IsHeld || power.Island != ground.Island || ground.Island != chip.GroundNets[0].Island)
                {
                    allFed = false;
                    continue;
                }
                var volts = power.Potential - ground.Potential;
                overfed |= volts > range.MaxVolts + Tolerance || volts < -Tolerance;
                allFed &= volts >= range.MinVolts - Tolerance && volts <= range.MaxVolts + Tolerance;
            }
        }

        chip.Overload.Follow(overfed && !chip.IsBurnt, now);
        var on = allFed && !overfed && !chip.IsBurnt;
        if (on)
        {
            chip.Island = chip.GroundNets[0].Island;
            chip.HighRail = chip.PowerNets[0].Potential;
            chip.LowRail = chip.GroundNets[0].Potential;
        }

        if (on == chip.IsOn) return;
        chip.IsOn = on;
        chip.Reset();
        chip.PowerOnPending = on;
    }
}
