using Electronic.Contract.Electrical;
using Electronic.Simulation.Analog;
using Electronic.Simulation.Nets;
using Electronic.Simulation.Parts;

namespace Electronic.Simulation.Compilation;

/// <summary>
/// Sorts the nets into rails, solved nets and digital nets by what is wired alone, every contact taken as possibly closed or
/// open, so that no control ever changes the sorting. Also notes on each net its thresholds and its resistors.
/// </summary>
internal static class NetSorting
{
    public static void Sort(Net[] nets, Circuit circuit, PartState[] parts, EngineOptions options)
    {
        Narrow(nets, parts);
        foreach (var on in parts.SelectMany(part => part.Resistors).Where(r => r.First is not null)
                     .SelectMany(r => new[] { (Net: r.First!, Resistor: r), (Net: r.Second!, Resistor: r) }).GroupBy(x => x.Net, x => x.Resistor))
            on.Key.Resistors = [.. on];

        // The islands the supplies make by themselves, contacts open.
        var islands = new DisjointSet(nets.Length);
        foreach (var supply in parts.SelectMany(part => part.Supplies))
        {
            supply.Plus.IsRail = supply.Minus.IsRail = true;
            islands.Union(supply.Plus.Index, supply.Minus.Index);
        }
        var first = parts.SelectMany(part => part.Supplies).FirstOrDefault();

        foreach (var contact in parts.SelectMany(part => part.Contacts).Where(c => c.First is not null))
            contact.First!.HasContact = contact.Second!.HasContact = true;
        foreach (var element in parts.SelectMany(part => part.Elements).Where(e => e.Anode is not null))
            element.Anode!.IsSolved = element.Cathode!.IsSolved = true;

        foreach (var net in nets)
        {
            if (net.IsRail) continue;
            if (net.HasContact || net.HasSeveralGrounds) net.IsSolved = true;
            foreach (var resistor in net.Resistors)
            {
                var other = resistor.Other(net);
                if (!other.IsRail)
                    net.IsSolved = other.IsSolved = true;
                else
                {
                    // A rail the net's ground does not share by supplies alone may not be at any voltage from it.
                    var ground = net.Ground ?? first?.Minus;
                    if (ground is null || islands.Find(other.Index) != islands.Find(ground.Index))
                        net.IsSolved = true;
                }
            }
        }

        foreach (var net in nets)
            net.IsSolved = !net.IsRail && (net.IsSolved || options.SolveEveryNet);
    }

    private static void Narrow(Net[] nets, PartState[] parts)
    {
        var seen = new HashSet<Net>();
        foreach (var part in parts)
        {
            if (part.Chip is not { } chip) continue;
            var thresholds = part.Data.Thresholds;
            foreach (var group in chip.Groups)
            {
                foreach (var pin in group.Pins)
                {
                    var net = pin.Net;
                    var isFirst = seen.Add(net);
                    net.LowVolts = isFirst ? thresholds.LowVolts : Math.Min(net.LowVolts, thresholds.LowVolts);
                    net.HighVolts = isFirst ? thresholds.HighVolts : Math.Max(net.HighVolts, thresholds.HighVolts);
                }
            }
        }
    }
}
