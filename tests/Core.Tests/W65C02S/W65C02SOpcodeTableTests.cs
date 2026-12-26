using Core.Parts.W65C02S;

namespace Core.Tests.W65C02S;

/// <summary>The opcode table says what the CPU does on its pins.</summary>
/// <remarks>Brought over from Cpu/W65C02SOpcodeTableTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class W65C02SOpcodeTableTests
{
    private const int Start = 0x0200;

    /// <summary>Every opcode but WAI and STP, which halt rather than go on to the next instruction.</summary>
    public static TheoryData<int> Opcodes => new(Enumerable.Range(0, 256).Where(opcode => opcode is not (0xCB or 0xDB)));

    private static readonly string[] JumpsAndReturns = ["BRK", "JSR", "JMP", "RTS", "RTI"];

    /// <summary>
    /// The fewest cycles from one opcode fetch to the next, over operands and flags that cross no page and
    /// take no branch, in binary mode, are the table's; past an instruction that does not jump, the next
    /// fetch is the table's bytes further on.
    /// </summary>
    [Theory]
    [MemberData(nameof(Opcodes))]
    public void Cycles_and_bytes_match_what_the_CPU_does(int opcode)
    {
        var entry = W65C02SOpcodes.Table[opcode];
        var runs = new List<(int Cycles, int Next)>();
        foreach (var fill in new byte[] { 0x00, 0xFF })
        {
            // Flags all clear, or all set but D: one of the two leaves each conditional branch untaken.
            foreach (var status in new byte[] { 0x20, 0xE7 })
                runs.Add(Run(opcode, fill, status));
        }

        Assert.Equal(entry.Cycles, runs.Min(run => run.Cycles));
        if (!JumpsAndReturns.Contains(entry.Mnemonic) && entry.Mode is not (AddressingMode.Relative or AddressingMode.ZeroPageRelative))
            Assert.All(runs, run => Assert.Equal(Start + entry.Bytes, run.Next));
        if (entry.Mode is AddressingMode.Relative or AddressingMode.ZeroPageRelative && entry.Mnemonic != "BRA")
            Assert.Contains(runs, run => run.Next == Start + entry.Bytes);
    }

    /// <summary>
    /// A page crossed, and a branch taken, add the cycles the table says: indexed instructions run with an index that carries
    /// into the next page against one that does not, branches taken to the same page and to another against not taken.
    /// </summary>
    [Theory]
    [MemberData(nameof(Opcodes))]
    public void Added_cycles_match_what_the_CPU_does(int opcode)
    {
        var entry = W65C02SOpcodes.Table[opcode];
        if (entry.Mnemonic is null)
        {
            Assert.Equal((0, 0), (entry.PageCrossedCycles, entry.BranchTakenCycles));
            return;
        }

        if (entry.Mode is AddressingMode.Relative or AddressingMode.ZeroPageRelative)
        {
            // Code near the end of a page: an offset of +0x7F reaches the next page, −1 stays in this one.
            const int Near = 0x02F0;
            var runs = new List<int>();
            var zeroPage = entry.Mode == AddressingMode.ZeroPageRelative;
            foreach (var offset in new byte[] { 0x7F, 0xFF })
            {
                foreach (var status in new byte[] { 0x20, 0xE7 })
                {
                    // BBR and BBS test a byte of page zero ($40): clear, then set, so that one of the two is taken.
                    foreach (var tested in zeroPage ? new byte[] { 0x00, 0xFF } : [(byte)0])
                    {
                        runs.Add(Run(opcode, offset, status, Near, setup: memory =>
                        {
                            if (!zeroPage)
                                return;
                            memory[Near + 1] = 0x40;
                            memory[Near + 2] = offset;
                            memory[0x40] = tested;
                        }).Cycles);
                    }
                }
            }

            Assert.Equal(entry.Cycles, runs.Min());
            Assert.Equal(entry.Cycles + entry.BranchTakenCycles + entry.PageCrossedCycles, runs.Max());
            return;
        }

        var indexed = entry.Mode is AddressingMode.AbsoluteX or AddressingMode.AbsoluteY or AddressingMode.ZeroPageIndirectY;
        if (!indexed)
        {
            Assert.Equal(0, entry.PageCrossedCycles);
            return;
        }

        // The operand bytes and the pointer all read 0x7F: an index of 0xFF carries into the next page, an index of 0 does not.
        var crossing = Run(opcode, 0x7F, 0x20, Start, index: 0xFF);
        var staying = Run(opcode, 0x7F, 0x20, Start, index: 0x00);
        Assert.Equal(entry.Cycles, staying.Cycles);
        Assert.Equal(entry.Cycles + entry.PageCrossedCycles, crossing.Cycles);
    }

    /// <summary>The cycles until the next opcode fetch, and its address.</summary>
    private static (int Cycles, int Next) Run(int opcode, byte fill, byte status, int start = Start, byte index = 0, Action<byte[]>? setup = null)
    {
        var bus = new CpuOnBus();
        Array.Fill(bus.Memory, fill);
        bus.Memory[start] = (byte)opcode;
        setup?.Invoke(bus.Memory);
        bus.Cpu.Load(new W65C02SRegisters((ushort)start, 0xFF, 0, index, index, status));

        Assert.Equal(start | 0x10000, bus.Cycle());
        for (var cycles = 1; cycles < 20; cycles++)
        {
            var seen = bus.Cycle();
            if (seen >= 0x10000)
                return (cycles, seen & 0xFFFF);
        }

        throw new InvalidOperationException($"Opcode ${opcode:X2} did not reach another opcode fetch.");
    }
}
