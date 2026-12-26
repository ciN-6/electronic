using Core.Parts.W65C02S;
using Electronic.Contract.Chips;

namespace Core.Tests.W65C02S;

/// <summary>
/// A W65C02S served straight by the test, which plays the clock and a 64 KB memory on its pin groups, with no bench and no
/// delay in between: fast enough for suites of a hundred million cycles.
/// </summary>
/// <remarks>Brought over from Cpu/CpuOnBus.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class CpuOnBus : IPinDeclarations, IPinAccess
{
    // RESB, RDY, IRQB, NMIB and SOB, by bit of their group.
    private const int AllHigh = 0b11111, Resb = 0b00001;

    private readonly List<int> _firstPins = [];

    /// <summary>What each group reads: what the chip wrote to an output, what the test puts on an input.</summary>
    private readonly int[] _groups = new int[16];

    // The groups, found by their first pin: A0, D0, RWB, RESB, PHI2 and BE.
    private readonly int _address, _data, _controls, _inputs, _phi2;

    private bool _rose, _fell;

    /// <summary>Powers the CPU with RDY, IRQB, NMIB, BE, SOB and RESB high and the clock low.</summary>
    public CpuOnBus(ulong seed = 1)
    {
        Random = new SeededRandom(seed);
        Cpu.Declare(this);
        _address = _firstPins.IndexOf(9);
        _data = _firstPins.IndexOf(33);
        _controls = _firstPins.IndexOf(34);
        _inputs = _firstPins.IndexOf(40);
        _phi2 = _firstPins.IndexOf(37);
        _groups[_inputs] = AllHigh;
        _groups[_firstPins.IndexOf(36)] = 1;
        var pins = new Pins(this);
        Cpu.PowerOn(in pins);
        Cpu.Wake(in pins);
    }

    public W65C02SChip Cpu { get; } = new();

    public byte[] Memory { get; } = new byte[0x10000];

    /// <summary>The last bus cycle.</summary>
    public BusCycle Last { get; private set; }

    public SeededRandom Random { get; }

    /// <summary>Holds RESB low for two cycles, then releases it.</summary>
    public void Reset()
    {
        _groups[_inputs] = AllHigh & ~Resb;
        Cycle();
        Cycle();
        _groups[_inputs] = AllHigh;
    }

    /// <summary>One bus cycle: PHI2 rises, memory answers the read or takes the write, PHI2 falls.</summary>
    /// <returns>The address of the cycle, with bit 16 set if it was an opcode fetch (SYNC high).</returns>
    public int Cycle()
    {
        var pins = new Pins(this);
        _groups[_phi2] = 1;
        _rose = true;
        Cpu.Wake(in pins);
        _rose = false;

        var address = _groups[_address];
        var controls = _groups[_controls];
        var write = (controls & 1) == 0;
        var sync = (controls & 2) != 0;
        if (write)
            Memory[address] = (byte)_groups[_data];
        else
            _groups[_data] = Memory[address];
        Last = new(address, _groups[_data], write, sync, (controls & 4) == 0);

        _groups[_phi2] = 0;
        _fell = true;
        Cpu.Wake(in pins);
        _fell = false;
        return sync ? address | 0x10000 : address;
    }

    public PinGroup Group(ReadOnlySpan<int> pins, WakeOn wake, int delay)
    {
        _firstPins.Add(pins[0]);
        return new(_firstPins.Count - 1);
    }

    long IPinAccess.Now => 0;

    bool IPinAccess.TimeIsUp => false;

    int IPinAccess.Read(int group) => _groups[group];

    bool IPinAccess.Rose(int group) => _rose && group == _phi2;

    bool IPinAccess.Fell(int group) => _fell && group == _phi2;

    void IPinAccess.Write(int group, int value, int driven, int after)
    {
        // A released data bus keeps what the test put there.
        if (driven != 0)
            _groups[group] = value & driven;
    }

    void IPinAccess.WakeIn(long nanoseconds) => throw new NotSupportedException("The W65C02S asks for no wake.");

    int IPinAccess.Control(int index) => throw new NotSupportedException("The W65C02S has no control.");
}
