using Electronic.Contract.Chips;
using Electronic.Contract.Electrical;

namespace Electronic.Simulation.Tests;

/// <summary>
/// A small processor: an address counter and a data latch. Pins: 1 clock, 2-9 address, 10-17 data, 18 read (1) or write (0).
/// At each falling edge it latches the data bus of the cycle that ends, then puts out the next one.
/// </summary>
internal sealed class Processor(int room = 0) : IChip
{
    private PinGroup _clock, _address, _data, _read;
    private int _cycle;

    /// <summary>The bus cycles seen: address, data as latched, read or not.</summary>
    public List<(long Time, int Address, int Data, bool Read)> Cycles { get; } = new(room);

    public static int AddressOf(int cycle) => (cycle * 37 + cycle / 5 * 11) & 0xFF;

    public void Declare(IPinDeclarations pins)
    {
        _clock = pins.Group([1], WakeOn.Fall);
        _address = pins.Group([2, 3, 4, 5, 6, 7, 8, 9]);
        _data = pins.Group([10, 11, 12, 13, 14, 15, 16, 17]);
        _read = pins.Group([18]);
    }

    public void PowerOn(in Pins pins)
    {
        _cycle = 0;
        pins.Write(_address, AddressOf(0));
        pins.Write(_read, 1);
    }

    public void Wake(in Pins pins)
    {
        if (!pins.Fell(_clock)) return;
        var address = AddressOf(_cycle);
        Cycles.Add((pins.Now, address, pins.Read(_data), !Writes(_cycle)));

        _cycle++;
        pins.Write(_address, AddressOf(_cycle), after: 10);
        pins.Write(_read, Writes(_cycle) ? 0 : 1, after: 10);
        if (Writes(_cycle)) pins.Write(_data, (_cycle * 13) & 0xFF, after: 60);
        else pins.Release(_data, after: 10);
    }

    /// <summary>One cycle in three writes, when it addresses the RAM.</summary>
    private static bool Writes(int cycle) => cycle % 3 == 1 && AddressOf(cycle) < 0x80;
}

/// <summary>
/// A memory of 128 bytes. Pins: 1-7 address, 8 select (active low), 9 read (a ROM leaves it unwired), 10 clock, 11-18 data.
/// A RAM stores at a falling edge of the clock while selected and written.
/// </summary>
internal sealed class Memory(bool isRom, int delay) : IChip
{
    private readonly byte[] _bytes = new byte[128];
    private PinGroup _address, _select, _read, _clock, _data;

    public static int RomByte(int address) => (address * 7 + 3) & 0xFF;

    public void Declare(IPinDeclarations pins)
    {
        _address = pins.Group([1, 2, 3, 4, 5, 6, 7], WakeOn.Change, delay);
        _select = pins.Group([8], WakeOn.Change, delay);
        _read = pins.Group([9], isRom ? WakeOn.Never : WakeOn.Change, isRom ? 0 : delay);
        _clock = pins.Group([10], isRom ? WakeOn.Never : WakeOn.Fall);
        _data = pins.Group([11, 12, 13, 14, 15, 16, 17, 18]);
    }

    public void PowerOn(in Pins pins)
    {
        for (var i = 0; i < _bytes.Length; i++)
            _bytes[i] = isRom ? (byte)RomByte(i) : (byte)pins.Random.NextInt32(256);
    }

    public void Wake(in Pins pins)
    {
        var selected = !pins.IsHigh(_select);
        var read = isRom || pins.IsHigh(_read);
        if (!isRom && pins.Fell(_clock) && selected && !read)
            _bytes[pins.Read(_address)] = (byte)pins.Read(_data);

        if (selected && read) pins.Write(_data, _bytes[pins.Read(_address)]);
        else pins.Release(_data);
    }
}

public enum Wiring
{
    Right,
    Crossed,
    InTheAir,
    Opposed,
    WithLeds,
}

/// <summary>The processor, a ROM above 0x80, a RAM below and the inverter that selects the ROM, on one bus.</summary>
internal static class BusRig
{
    public static (Rig Rig, Processor Processor, int[] Address, int[] Data) Build(Wiring wiring, int romDelay = 150, int room = 0)
    {
        var rig = new Rig();
        var (clock, read, notHigh) = (rig.Net(), rig.Net(), rig.Net());
        var address = rig.Nets(8);
        var data = rig.Nets(8);
        rig.Drive(new Clock(500), clock);

        var processor = new Processor(room);
        rig.Add(TestParts.Chip(1, 17), processor, [clock, .. address, .. data, read, rig.Vcc, rig.Gnd]);
        rig.Chip(new Inverter(delay: 15), [address[7]], [notHigh]);

        var romAddress = address[..7];
        var romData = data.ToArray();
        var ramData = data.ToArray();
        switch (wiring)
        {
            case Wiring.Crossed:
                (romAddress[0], romAddress[5]) = (romAddress[5], romAddress[0]);
                (romData[1], romData[6]) = (romData[6], romData[1]);
                (ramData[0], ramData[7]) = (ramData[7], ramData[0]);
                break;
            case Wiring.InTheAir:
                romAddress[2] = -1;
                ramData[3] = -1;
                romData[5] = rig.Net();
                break;
            case Wiring.Opposed:
                rig.Drive(new Driver(0), data[3], outputOhms: 50);
                rig.Drive(new Driver(1), data[4], outputOhms: 300);
                rig.Drive(new Driver(1), address[1], outputOhms: 50);
                break;
            case Wiring.WithLeds:
                for (var i = 0; i < 3; i++)
                {
                    var anode = rig.Net();
                    rig.Resistor(1000, address[i], anode);
                    rig.Led(anode, rig.Gnd);
                }
                rig.Resistor(10_000, data[0], rig.Vcc);
                rig.Resistor(10_000, data[1], rig.Gnd);
                break;
        }

        rig.Add(MemoryData(), new Memory(isRom: true, romDelay), [.. romAddress, notHigh, -1, -1, .. romData, rig.Vcc, rig.Gnd]);
        rig.Add(MemoryData(), new Memory(isRom: false, 55), [.. address[..7], address[7], read, clock, .. ramData, rig.Vcc, rig.Gnd]);
        return (rig, processor, address, data);
    }

    private static ElectricalData MemoryData() => TestParts.Chip(10, 8);
}
