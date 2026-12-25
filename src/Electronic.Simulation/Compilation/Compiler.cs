using Electronic.Contract.Electrical;
using Electronic.Simulation.Nets;
using Electronic.Simulation.Parts;

namespace Electronic.Simulation.Compilation;

/// <summary>
/// Builds the nets of a circuit from parts already made: the pins on each, what is wired between them, and where the levels lie
/// in memory. Nothing here depends on a control: the rails see to that.
/// </summary>
internal static class Compiler
{
    public static CompiledCircuit Compile(Circuit circuit, PartState[] parts, EngineOptions options)
    {
        var nets = new List<Net>(circuit.NetCount);
        for (var i = 0; i < circuit.NetCount; i++)
            nets.Add(NewNet(i));

        var chips = parts.Where(part => part.Chip is not null).Select(part => part.Chip!).ToArray();
        for (var p = 0; p < parts.Length; p++)
            Wire(parts[p], circuit.Parts[p], nets);

        WireGroups(chips);
        var all = nets.ToArray();
        NetSorting.Sort(all, circuit, parts, options);

        var groups = chips.SelectMany(chip => chip.Groups).ToArray();
        var layout = Layout.Place(all, groups, options.GroupNets);
        return new CompiledCircuit
        {
            HostNets = circuit.NetCount,
            Nets = all,
            Parts = parts,
            PartsById = parts.ToDictionary(part => part.Id),
            Chips = chips,
            Groups = groups,
            Resistors = [.. parts.SelectMany(part => part.Resistors)],
            Elements = [.. parts.SelectMany(part => part.Elements)],
            Contacts = [.. parts.SelectMany(part => part.Contacts).Where(contact => contact.First is not null)],
            Supplies = [.. parts.SelectMany(part => part.Supplies)],
            Bits = layout.Bits,
            WordDrivers = layout.WordDrivers,
            NetOfBit = layout.NetOfBit,
        };
    }

    private static Net NewNet(int index)
    {
        var net = new Net { Index = index, Host = null! };
        net.Host = new View(net, null);
        return net;
    }

    /// <summary>
    /// Gives each pin of a part its net. The pins of a chip and the terminals of a supply left unconnected get a net of their
    /// own, so that a pin group is whole in memory and a supply holds its terminals.
    /// </summary>
    private static void Wire(PartState part, CircuitPart wired, List<Net> nets)
    {
        var netOfPin = new Dictionary<int, Net>();
        foreach (var (pin, net) in wired.NetOfPin)
            netOfPin.Add(pin, nets[net]);

        foreach (var pin in part.Data.Pins)
        {
            var needsNet = part.Chip is not null || part.Data.Supplies.Any(s => s.PlusPin == pin.Number || s.MinusPin == pin.Number);
            if (!needsNet || netOfPin.ContainsKey(pin.Number)) continue;
            var net = NewNet(nets.Count);
            net.PrivatePart = part.Id;
            net.PrivatePin = pin.Number;
            nets.Add(net);
            netOfPin.Add(pin.Number, net);
        }

        Net? At(int pin) => netOfPin.GetValueOrDefault(pin);
        part.PinNets = [.. part.Data.Pins.Select(pin => At(pin.Number))];

        foreach (var resistor in part.Resistors)
        {
            (resistor.First, resistor.Second) = Pair(At(resistor.Data.FirstPin), At(resistor.Data.SecondPin));
            if (resistor.First == resistor.Second) resistor.First = resistor.Second = null;
        }
        foreach (var element in part.Elements)
            (element.Anode, element.Cathode) = Pair(At(element.Data.AnodePin), At(element.Data.CathodePin));
        for (var i = 0; i < part.Contacts.Length; i++)
        {
            var data = part.Data.Contacts[i];
            (part.Contacts[i].First, part.Contacts[i].Second) = Pair(At(data.FirstPin), At(data.SecondPin));
        }
        foreach (var supply in part.Supplies)
            (supply.Plus, supply.Minus) = (At(supply.Data.PlusPin)!, At(supply.Data.MinusPin)!);

        if (part.Chip is not { } chip) return;
        chip.PowerNets = [.. part.Data.Pins.Where(pin => pin.Kind == PinKind.Power).Select(pin => netOfPin[pin.Number])];
        chip.GroundNets = [.. part.Data.Pins.Where(pin => pin.Kind == PinKind.Ground).Select(pin => netOfPin[pin.Number])];
        foreach (var group in chip.Groups)
            foreach (var pin in group.Pins)
                pin.Net = netOfPin[pin.Number];

        // The ground each net's readers count from, and the thresholds they judge it by.
        foreach (var pin in part.Data.Pins)
        {
            if (pin.Kind is not (PinKind.Input or PinKind.Output)) continue;
            var net = netOfPin[pin.Number];
            var ground = chip.GroundNets[0];
            if (net.Readers.All(view => view.Ground != ground))
                net.Readers = [.. net.Readers, new View(net, ground)];
            net.Ground ??= ground;
            net.HasSeveralGrounds |= net.Ground != ground;
        }
    }

    private static (Net?, Net?) Pair(Net? first, Net? second) => first is null || second is null ? (null, null) : (first, second);

    private static void WireGroups(ChipState[] chips)
    {
        var pins = chips.SelectMany(chip => chip.Groups).SelectMany(group => group.Pins).ToArray();
        foreach (var pin in pins)
            pin.View = pin.Net.Readers.First(view => view.Ground == pin.Group.Chip.GroundNets[0]);
        foreach (var on in pins.GroupBy(pin => pin.Net))
        {
            on.Key.Pins = [.. on];
            on.Key.Drivers = [.. on.Where(pin => pin.IsOutput)];
        }
    }
}
