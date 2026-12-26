using Electronic.Simulation.Compilation;
using Electronic.Simulation.Nets;
using Electronic.Simulation.Parts;
using Electronic.Simulation.Timing;

namespace Electronic.Simulation.Running;

/// <summary>
/// What a run keeps when its circuit is compiled again: the parts left in place with their state, and the voltage of what
/// floats.
/// </summary>
internal static class Recompiler
{
    /// <summary>
    /// The parts of the new circuit. One stays in place when its id is there with the same data and chip instances; the rest
    /// start afresh, and the chips that are gone are switched off.
    /// </summary>
    public static PartState[] Parts(
        Circuit circuit, CompiledCircuit? old, Timeline time, ulong seed, out List<PartState> added, out List<PartState> moved)
    {
        added = [];
        moved = [];
        var parts = new PartState[circuit.Parts.Count];
        var kept = new HashSet<PartState>();
        for (var p = 0; p < parts.Length; p++)
        {
            var wired = circuit.Parts[p];
            var part = old?.PartsById.GetValueOrDefault(wired.Id);
            if (part is null || !ReferenceEquals(part.Data, wired.Data) || !ReferenceEquals(part.Source, wired.Chip))
            {
                part = new PartState(wired.Id, wired.Data, wired.Chip, time, seed);
                added.Add(part);
            }
            else
            {
                kept.Add(part);
                if (!part.Controls.SequenceEqual(ControlsOf(wired))) moved.Add(part);
            }
            parts[p] = part;
        }

        foreach (var part in old?.Parts ?? [])
        {
            if (part.Chip is not { } chip || kept.Contains(part)) continue;
            chip.IsOn = false;
            chip.Reset();
        }

        for (var p = 0; p < parts.Length; p++)
            Apply(parts[p], circuit.Parts[p], time.Now);
        return parts;
    }

    private static int[] ControlsOf(CircuitPart wired) =>
        wired.Controls.Count == 0 ? new int[wired.Data.ControlCount] : [.. wired.Controls];

    /// <summary>What the host says of the part: its controls, and what of it is burnt already.</summary>
    private static void Apply(PartState part, CircuitPart wired, long now)
    {
        part.Controls = ControlsOf(wired);
        foreach (var rank in wired.BurntElements)
            part.Elements[rank].Burn(now);
        if (wired.IsChipBurnt && part.Chip is { } chip)
        {
            chip.IsBurnt = true;
            chip.Overload.Fill();
        }
        foreach (var rank in wired.BurntSupplies)
        {
            var supply = part.Supplies[rank];
            supply.IsBurnt = true;
            supply.Overload.Fill();
        }
    }

    /// <summary>
    /// Hands each new net the voltage and release time of its former self: that of the first pin on it that was on a net
    /// before. The first instant then holds or releases it.
    /// </summary>
    public static void CarryFloating(Dictionary<PartState, Net?[]> former, PartState[] parts)
    {
        var done = new HashSet<View>();
        foreach (var part in parts)
        {
            if (!former.TryGetValue(part, out var oldNets)) continue;
            for (var i = 0; i < oldNets.Length; i++)
            {
                if (oldNets[i] is not { } from || part.PinNets[i] is not { } to) continue;
                if (done.Add(to.Host)) Copy(from.Host, to.Host);
                if (part.Chip is not { } chip) continue;
                var was = ReaderOf(from, chip.FormerGround);
                var view = ReaderOf(to, chip.GroundNets[0]);
                if (was is not null && view is not null && done.Add(view)) Copy(was, view);
            }
        }

        // A ground that no pin brought anything to counts from what the host saw.
        foreach (var part in parts)
        {
            foreach (var net in part.PinNets)
            {
                if (net is null || !done.Contains(net.Host)) continue;
                foreach (var view in net.Readers)
                    if (done.Add(view))
                        Copy(net.Host, view);
            }
        }
    }

    private static View? ReaderOf(Net net, Net? ground)
    {
        foreach (var view in net.Readers)
            if (view.Ground == ground)
                return view;
        return null;
    }

    private static void Copy(View from, View to)
    {
        to.IsHeld = from.IsHeld;
        to.Volts = from.Volts;
        to.ReleasedAt = from.ReleasedAt;
    }
}
