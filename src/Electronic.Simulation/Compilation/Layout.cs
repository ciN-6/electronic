using Electronic.Simulation.Nets;
using Electronic.Simulation.Parts;

namespace Electronic.Simulation.Compilation;

/// <summary>
/// Places each net's bit so that the pins of a group lie side by side, the widest groups first, and tells each group where to
/// read and what it drives.
/// </summary>
internal static class Layout
{
    public sealed record Result(NetBits Bits, Net?[] NetOfBit, DriverEntry[][] WordDrivers);

    public static Result Place(Net[] nets, GroupState[] groups, bool grouped)
    {
        var placed = new HashSet<Net>();
        var next = 0;
        if (grouped)
        {
            foreach (var group in groups.OrderByDescending(group => group.Pins.Length))
            {
                var free = group.Pins.Select(pin => pin.Net).Distinct().Where(net => !placed.Contains(net)).ToArray();
                // A group whose nets are all new never lies across two words.
                if (free.Length == group.Pins.Length && next % 64 + free.Length > 64) next = (next / 64 + 1) * 64;
                foreach (var net in free)
                {
                    net.Bit = next++;
                    placed.Add(net);
                }
            }
        }
        foreach (var net in nets)
            if (!placed.Contains(net))
                net.Bit = grouped ? next++ : net.Index * 64;

        var words = nets.Length == 0 ? 0 : nets.Max(net => net.Word) + 1;
        var bits = new NetBits(words);
        var netOfBit = new Net?[words * 64];
        foreach (var net in nets)
        {
            netOfBit[net.Bit] = net;
            bits.Apart[net.Word] |= net.Mask;
        }

        var drivers = new List<DriverEntry>[words];
        for (var w = 0; w < words; w++)
            drivers[w] = [];
        foreach (var group in groups)
        {
            var first = group.Pins[0].Net;
            group.Bits = bits;
            group.Word = first.Word;
            group.Shift = first.Bit & 63;
            group.Straight = grouped && group.Pins.All(pin => pin.Net.Bit == first.Bit + pin.Index && pin.Net.Word == first.Word);
            group.Mask = group.Straight ? ((1UL << group.Pins.Length) - 1) << group.Shift : 0;

            var entries = new List<DriverEntry>();
            foreach (var inWord in group.Pins.Where(pin => pin.IsOutput).GroupBy(pin => pin.Net.Word))
            {
                var entry = new DriverEntry(group, [.. inWord]);
                entries.Add(entry);
                drivers[inWord.Key].Add(entry);
            }
            group.Entries = [.. entries];
            group.RefreshEntries();
        }
        return new Result(bits, netOfBit, [.. drivers.Select(list => list.ToArray())]);
    }
}
