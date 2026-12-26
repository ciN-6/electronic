using Electronic.Contract.Chips;
using Electronic.Contract.Electrical;

namespace Electronic.Simulation.Compilation;

/// <summary>Refuses a circuit that the host or a part's data got wrong, before anything of the run is touched.</summary>
internal static class CircuitCheck
{
    public static void Check(Circuit circuit)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(circuit.NetCount);
        var ids = new HashSet<int>();
        var chips = new HashSet<IChip>(ReferenceEqualityComparer.Instance);
        foreach (var part in circuit.Parts)
        {
            if (!ids.Add(part.Id)) throw Error(part, "has the id of another part");
            // A chip holds the state and the pin groups of one part.
            if (part.Chip is { } chip && !chips.Add(chip)) throw Error(part, "has the chip of another part");
            CheckPart(part, circuit.NetCount);
        }
    }

    private static void CheckPart(CircuitPart part, int netCount)
    {
        var data = part.Data;
        var numbers = new HashSet<int>();
        foreach (var pin in data.Pins)
            if (!numbers.Add(pin.Number))
                throw Error(part, $"has pin {pin.Number} twice");

        foreach (var (pin, net) in part.NetOfPin)
        {
            if (!numbers.Contains(pin)) throw Error(part, $"has a net for pin {pin}, which it lacks");
            if (net < 0 || net >= netCount) throw Error(part, $"has pin {pin} on net {net}, which is none");
        }

        foreach (var pin in data.NamedPins())
            if (!numbers.Contains(pin))
                throw Error(part, $"joins pin {pin}, which it lacks");

        if (part.Controls.Count != 0 && part.Controls.Count != data.ControlCount)
            throw Error(part, $"has {data.ControlCount} controls and is given {part.Controls.Count} values");
        foreach (var contact in data.Contacts)
            if (contact.Control >= data.ControlCount)
                throw Error(part, $"has a contact on control {contact.Control}, which it lacks");

        foreach (var rank in part.BurntElements)
            if ((uint)rank >= (uint)data.OneWayElements.Count)
                throw Error(part, $"has no element {rank} to be burnt");
        foreach (var rank in part.BurntSupplies)
            if ((uint)rank >= (uint)data.Supplies.Count)
                throw Error(part, $"has no supply {rank} to be burnt");

        if (part.Chip is null) return;
        if (data.Power is null) throw Error(part, "has a chip and no supply voltage");
        if (data.Pins.All(pin => pin.Kind != PinKind.Power)) throw Error(part, "has a chip and no power pin");
        if (data.Pins.All(pin => pin.Kind != PinKind.Ground)) throw Error(part, "has a chip and no ground pin");
    }

    /// <summary>The pins the part's elements, contacts and supplies name.</summary>
    public static IEnumerable<int> NamedPins(this ElectricalData data) =>
        data.Resistors.SelectMany(r => new[] { r.FirstPin, r.SecondPin })
            .Concat(data.OneWayElements.SelectMany(e => new[] { e.AnodePin, e.CathodePin }))
            .Concat(data.Contacts.SelectMany(c => new[] { c.FirstPin, c.SecondPin }))
            .Concat(data.Supplies.SelectMany(s => new[] { s.PlusPin, s.MinusPin }));

    private static ArgumentException Error(CircuitPart part, string what) => new($"Part {part.Id} {what}.");
}
