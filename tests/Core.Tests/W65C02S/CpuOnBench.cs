using Core.Parts.W65C02S;
using Electronic.Contract.Testing;

namespace Core.Tests.W65C02S;

/// <summary>
/// A W65C02S on the part test bench, with the test playing the clock and, when asked, a 64 KB memory on the buses. Each
/// phase of the clock lasts 500 ns, so every delay of the CPU has passed when the test looks.
/// </summary>
/// <remarks>Brought over from Cpu/CpuOnBench.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class CpuOnBench
{
    public const long HalfCycle = 500;

    public CpuOnBench(ulong seed = 1)
    {
        var data = CoreParts.Data("w65c02s");
        Numbers = data.Pins.Where(pin => pin.Name != "NC").ToDictionary(pin => pin.Name, pin => pin.Number);
        Cpu = new W65C02SChip();
        Bench = new ChipTestBench(Cpu, data.Electrical, seed);
        Bench.PowerOff();
    }

    public ChipTestBench Bench { get; }

    public W65C02SChip Cpu { get; }

    public IReadOnlyDictionary<string, int> Numbers { get; }

    /// <summary>The 64 KB the test answers reads with and stores writes into.</summary>
    public byte[] Memory { get; } = new byte[0x10000];

    public PinLevel this[string pin] => Bench.Level(Numbers[pin]);

    public bool IsDriven(string pin) => Bench.IsDriven(Numbers[pin]);

    public void Drive(string pin, int level) => Bench.Drive(Numbers[pin], level);

    /// <summary>Ties RDY, IRQB, NMIB, BE, SOB and RESB high and the clock low, then powers the CPU.</summary>
    public CpuOnBench PowerOn()
    {
        foreach (var pin in (string[])["RDY", "IRQB", "NMIB", "BE", "SOB", "RESB"])
            Drive(pin, 1);
        Drive("PHI2", 0);
        Bench.PowerOn();
        Bench.Advance(HalfCycle);
        return this;
    }

    /// <summary>Holds RESB low for two cycles, then releases it: the next cycle starts the reset sequence.</summary>
    public void Reset()
    {
        Drive("RESB", 0);
        Clock();
        Clock();
        Drive("RESB", 1);
    }

    public void Rise()
    {
        Drive("PHI2", 1);
        Bench.Advance(HalfCycle);
    }

    public void Fall()
    {
        Drive("PHI2", 0);
        Bench.Advance(HalfCycle);
    }

    public void Clock()
    {
        Rise();
        Fall();
    }

    /// <summary>
    /// One bus cycle with the test playing memory: PHI2 rises, the test answers a read from <see cref="Memory"/> or stores
    /// a write into it, PHI2 falls and the test lets go of the data bus.
    /// </summary>
    public BusCycle Cycle()
    {
        Rise();
        var address = AddressBus;
        var write = this["RWB"] == PinLevel.Low;
        int data;
        if (write)
        {
            data = DataBus;
            Memory[address] = (byte)data;
        }
        else
        {
            data = Memory[address];
            DriveDataBus(data);
        }

        var cycle = new BusCycle(address, data, write, this["SYNC"] == PinLevel.High, this["VPB"] == PinLevel.Low);
        Fall();
        if (!write)
            ReleaseDataBus();
        return cycle;
    }

    public List<BusCycle> Cycles(int count)
    {
        var cycles = new List<BusCycle>(count);
        for (var i = 0; i < count; i++)
            cycles.Add(Cycle());
        return cycles;
    }

    /// <summary>One clock pulse with the test only watching: the bus cycle seen while PHI2 is high.</summary>
    public BusCycle Watch()
    {
        Rise();
        var cycle = new BusCycle(AddressBus, DataBus, this["RWB"] == PinLevel.Low, this["SYNC"] == PinLevel.High, this["VPB"] == PinLevel.Low);
        Fall();
        return cycle;
    }

    /// <summary>The address bus, A15–A0.</summary>
    public int AddressBus => Word("A", 16);

    /// <summary>The data bus, D7–D0.</summary>
    public int DataBus => Word("D", 8);

    public void DriveDataBus(int value)
    {
        for (var bit = 0; bit < 8; bit++)
            Drive("D" + bit, (value >> bit) & 1);
    }

    public void ReleaseDataBus()
    {
        for (var bit = 0; bit < 8; bit++)
            Bench.Release(Numbers["D" + bit]);
    }

    private int Word(string prefix, int bits)
    {
        var value = 0;
        for (var bit = 0; bit < bits; bit++)
            value |= Bench.Read(Numbers[prefix + bit]) << bit;
        return value;
    }
}
