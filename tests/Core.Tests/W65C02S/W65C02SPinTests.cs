using Core.Parts.W65C02S;
using Electronic.Contract.Testing;

namespace Core.Tests.W65C02S;

/// <summary>The W65C02S on the part test bench, seen only through its pins.</summary>
/// <remarks>Brought over from Cpu/W65C02SPinTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class W65C02SPinTests
{
    private static readonly string[] Outputs =
    [
        "VPB", "PHI1O", "MLB", "SYNC", "RWB", "PHI2O",
        "A0", "A1", "A2", "A3", "A4", "A5", "A6", "A7", "A8", "A9", "A10", "A11", "A12", "A13", "A14", "A15",
        "D0", "D1", "D2", "D3", "D4", "D5", "D6", "D7",
    ];

    private static readonly string[] Buses =
    [
        "RWB",
        "A0", "A1", "A2", "A3", "A4", "A5", "A6", "A7", "A8", "A9", "A10", "A11", "A12", "A13", "A14", "A15",
        "D0", "D1", "D2", "D3", "D4", "D5", "D6", "D7",
    ];

    [Fact]
    public void Without_power_every_output_is_released()
    {
        var cpu = new CpuOnBench();
        foreach (var pin in (string[])["RDY", "IRQB", "NMIB", "BE", "SOB", "RESB"])
            cpu.Drive(pin, 1);

        cpu.Clock();
        cpu.Clock();

        Assert.All(Outputs, pin => Assert.False(cpu.IsDriven(pin), pin));
    }

    [Fact]
    public void Powered_off_again_every_output_is_released()
    {
        var cpu = new CpuOnBench().PowerOn();
        cpu.Clock();

        cpu.Bench.PowerOff();

        Assert.All(Outputs, pin => Assert.False(cpu.IsDriven(pin), pin));
    }

    [Fact]
    public void The_address_and_the_control_outputs_follow_the_falling_edge_of_PHI2_by_30_ns()
    {
        var cpu = NopsFrom(0x8000);
        cpu.Rise();
        Assert.Equal((0x8000, PinLevel.High), (cpu.AddressBus, cpu["SYNC"]));

        cpu.Drive("PHI2", 0);
        cpu.Bench.Advance(29);
        Assert.Equal((0x8000, PinLevel.High), (cpu.AddressBus, cpu["SYNC"]));
        cpu.Bench.Advance(1);
        Assert.Equal((0x8001, PinLevel.Low), (cpu.AddressBus, cpu["SYNC"]));
    }

    [Fact]
    public void A_write_drives_the_data_bus_25_ns_after_PHI2_rises_and_holds_it_10_ns_after_it_falls()
    {
        var cpu = Storing();

        cpu.Drive("PHI2", 1);
        cpu.Bench.Advance(24);
        Assert.False(cpu.IsDriven("D0"));
        cpu.Bench.Advance(1);
        Assert.Equal(0x5A, cpu.DataBus);

        cpu.Bench.Advance(475);
        cpu.Drive("PHI2", 0);
        cpu.Bench.Advance(9);
        Assert.True(cpu.IsDriven("D0"));
        cpu.Bench.Advance(1);
        Assert.False(cpu.IsDriven("D0"));
    }

    [Fact]
    public void Powered_the_CPU_drives_the_address_bus_and_RWB()
    {
        var cpu = new CpuOnBench().PowerOn();

        Assert.All(Buses.Where(pin => !pin.StartsWith('D')), pin => Assert.True(cpu.IsDriven(pin), pin));
        Assert.Equal(PinLevel.High, cpu["RWB"]);
    }

    /// <summary>Scenarios, stage 1, step 10: hold reset, then single-step the seven-cycle reset sequence.</summary>
    [Fact]
    public void Released_from_reset_the_CPU_runs_seven_cycles_reads_its_vector_and_jumps_there()
    {
        var cpu = new CpuOnBench().PowerOn();
        cpu.Memory[0xFFFC] = 0x00;
        cpu.Memory[0xFFFD] = 0x80;
        cpu.Reset();

        var cycles = cpu.Cycles(8);

        Assert.All(cycles, cycle => Assert.False(cycle.Write));
        Assert.Equal(new BusCycle(0xFFFC, 0x00, false, Vector: true), cycles[5]);
        Assert.Equal(new BusCycle(0xFFFD, 0x80, false, Vector: true), cycles[6]);
        Assert.Equal(0x8000, cycles[7].Address);
        Assert.True(cycles[7].Sync);
        Assert.All(cycles.Take(5), cycle => Assert.False(cycle.Vector));
    }

    [Fact]
    public void Held_in_reset_the_CPU_does_not_run()
    {
        var cpu = new CpuOnBench().PowerOn();
        cpu.Reset();
        cpu.Drive("RESB", 0);

        var cycles = cpu.Cycles(20);

        Assert.All(cycles, cycle => Assert.Equal(cycles[0].Address, cycle.Address));
        Assert.All(cycles, cycle => Assert.False(cycle.Write));
    }

    /// <summary>
    /// Scenarios, stage 1, steps 9 to 11: with <c>$EA</c> on the data bus through resistors, the CPU reads
    /// its reset vector as <c>$EAEA</c>, jumps there, then runs NOP after NOP: an opcode fetch every two
    /// cycles, one address further each time.
    /// </summary>
    [Fact]
    public void With_EA_on_the_data_bus_the_CPU_fetches_NOP_at_every_address_from_EAEA()
    {
        var cpu = new CpuOnBench().PowerOn();
        cpu.DriveDataBus(0xEA);
        cpu.Reset();

        var reset = Enumerable.Range(0, 7).Select(_ => cpu.Watch()).ToList();
        var running = Enumerable.Range(0, 20).Select(_ => cpu.Watch()).ToList();

        Assert.Equal(new BusCycle(0xFFFC, 0xEA, false, Vector: true), reset[5]);
        Assert.Equal(new BusCycle(0xFFFD, 0xEA, false, Vector: true), reset[6]);
        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(new BusCycle(0xEAEA + i, 0xEA, false, Sync: true), running[2 * i]);
            Assert.Equal(new BusCycle(0xEAEB + i, 0xEA, false), running[2 * i + 1]);
        }
    }

    [Fact]
    public void RDY_low_halts_the_CPU_and_RDY_high_lets_it_go_on()
    {
        var cpu = NopsFrom(0x8000);
        cpu.Cycles(4);
        cpu.Drive("RDY", 0);

        var halted = cpu.Cycles(6);
        cpu.Drive("RDY", 1);
        var resumed = cpu.Cycles(2);

        Assert.All(halted, cycle => Assert.Equal(new BusCycle(0x8002, 0xEA, false, Sync: true), cycle));
        Assert.Equal([new BusCycle(0x8002, 0xEA, false, Sync: true), new BusCycle(0x8003, 0xEA, false)], resumed);
    }

    [Fact]
    public void BE_low_floats_the_address_bus_the_data_bus_and_RWB()
    {
        var cpu = new CpuOnBench().PowerOn();
        cpu.Memory[0xFFFC] = 0x00;
        cpu.Memory[0xFFFD] = 0x02;
        // STA $10 over and over: a write every third cycle.
        for (var address = 0x0200; address < 0x0300; address += 2)
        {
            cpu.Memory[address] = 0x85;
            cpu.Memory[address + 1] = 0x10;
        }
        cpu.Reset();
        cpu.Cycles(8);

        cpu.Drive("BE", 0);
        cpu.Bench.Advance(30);
        for (var i = 0; i < 3; i++)
        {
            cpu.Rise();
            Assert.All(Buses, pin => Assert.False(cpu.IsDriven(pin), pin));
            cpu.Fall();
            Assert.All(Buses, pin => Assert.False(cpu.IsDriven(pin), pin));
        }
        Assert.True(cpu.IsDriven("SYNC"));

        cpu.Drive("BE", 1);
        cpu.Bench.Advance(30);
        Assert.All(Buses.Where(pin => !pin.StartsWith('D')), pin => Assert.True(cpu.IsDriven(pin), pin));
    }

    [Fact]
    public void A_write_puts_the_byte_on_the_data_bus_while_PHI2_is_high()
    {
        var cpu = Storing();

        Assert.Equal(0x1234, cpu.AddressBus);
        Assert.Equal(PinLevel.Low, cpu["RWB"]);
        Assert.All(Buses.Where(pin => pin.StartsWith('D')), pin => Assert.False(cpu.IsDriven(pin), pin));

        cpu.Rise();
        Assert.Equal(0x5A, cpu.DataBus);

        cpu.Fall();
        Assert.All(Buses.Where(pin => pin.StartsWith('D')), pin => Assert.False(cpu.IsDriven(pin), pin));
        Assert.Equal(PinLevel.High, cpu["RWB"]);
    }

    [Fact]
    public void The_clock_comes_out_on_PHI1O_inverted_and_PHI2O()
    {
        var cpu = new CpuOnBench().PowerOn();

        Assert.Equal((PinLevel.High, PinLevel.Low), (cpu["PHI1O"], cpu["PHI2O"]));
        cpu.Rise();
        Assert.Equal((PinLevel.Low, PinLevel.High), (cpu["PHI1O"], cpu["PHI2O"]));
    }

    [Fact]
    public void MLB_is_low_during_a_read_modify_write()
    {
        var cpu = new CpuOnBench().PowerOn();
        cpu.Memory[0xFFFC] = 0x00;
        cpu.Memory[0xFFFD] = 0x02;
        cpu.Memory[0x0200] = 0xE6; // INC $10
        cpu.Memory[0x0201] = 0x10;
        cpu.Reset();
        cpu.Cycles(7);

        var locked = new List<bool>();
        for (var i = 0; i < 5; i++)
        {
            cpu.Rise();
            locked.Add(cpu["MLB"] == PinLevel.Low);
            cpu.Cycle();
        }

        Assert.Equal([false, false, true, true, true], locked);
    }

    [Fact]
    public void IRQB_low_with_interrupts_enabled_runs_the_handler_at_the_IRQ_vector()
    {
        var cpu = NopsFrom(0x8000);
        cpu.Memory[0x8000] = 0x58; // CLI
        cpu.Memory[0xFFFE] = 0x00;
        cpu.Memory[0xFFFF] = 0x90;
        cpu.Cycles(4);

        cpu.Drive("IRQB", 0);
        var cycles = cpu.Cycles(10);

        var vector = cycles.FindIndex(cycle => cycle.Vector);
        Assert.True(vector >= 0, "no vector fetch");
        Assert.Equal(0xFFFE, cycles[vector].Address);
        Assert.Equal(0xFFFF, cycles[vector + 1].Address);
        Assert.Equal(new BusCycle(0x9000, 0xEA, false, Sync: true), cycles[vector + 2]);
        Assert.Equal(3, cycles.Count(cycle => cycle.Write));
    }

    [Fact]
    public void IRQB_low_with_interrupts_disabled_changes_nothing()
    {
        var cpu = NopsFrom(0x8000);
        cpu.Cycles(2);

        cpu.Drive("IRQB", 0);
        var cycles = cpu.Cycles(10);

        Assert.DoesNotContain(cycles, cycle => cycle.Vector || cycle.Write);
    }

    [Fact]
    public void A_falling_edge_on_NMIB_runs_the_handler_at_the_NMI_vector_once()
    {
        var cpu = NopsFrom(0x8000);
        cpu.Memory[0xFFFA] = 0x00;
        cpu.Memory[0xFFFB] = 0xA0;
        cpu.Memory[0xA000] = 0xEA;
        cpu.Cycles(2);

        cpu.Drive("NMIB", 0);
        var cycles = cpu.Cycles(30);

        Assert.Equal([0xFFFA, 0xFFFB], cycles.Where(cycle => cycle.Vector).Select(cycle => cycle.Address));
    }

    [Fact]
    public void A_falling_edge_on_SOB_sets_the_overflow_flag()
    {
        var cpu = NopsFrom(0x8000);
        cpu.Memory[0x8000] = 0xB8; // CLV
        cpu.Cycles(4);
        Assert.Equal(0, cpu.Cpu.Registers.P & 0x40);

        cpu.Drive("SOB", 0);
        cpu.Cycles(1);

        Assert.Equal(0x40, cpu.Cpu.Registers.P & 0x40);
    }

    [Fact]
    public void STP_stops_the_CPU_until_a_reset()
    {
        var cpu = NopsFrom(0x8000);
        cpu.Memory[0x8000] = 0xDB; // STP

        var stopped = cpu.Cycles(20);
        cpu.Drive("IRQB", 0);
        cpu.Drive("NMIB", 0);
        stopped.AddRange(cpu.Cycles(20));
        cpu.Drive("IRQB", 1);
        cpu.Drive("NMIB", 1);
        cpu.Reset();
        var reset = cpu.Cycles(8);

        Assert.Equal(new BusCycle(0x8000, 0xDB, false, Sync: true), stopped[0]);
        Assert.All(stopped.Skip(1), cycle => Assert.Equal(new BusCycle(0x8001, 0xEA, false), cycle));
        Assert.Equal(new BusCycle(0x8000, 0xDB, false, Sync: true), reset[7]);
    }

    [Fact]
    public void WAI_waits_for_an_interrupt()
    {
        var cpu = NopsFrom(0x8000);
        cpu.Memory[0x8000] = 0x58; // CLI
        cpu.Memory[0x8001] = 0xCB; // WAI
        cpu.Memory[0xFFFE] = 0x00;
        cpu.Memory[0xFFFF] = 0x90;

        var waiting = cpu.Cycles(2 + 20);
        cpu.Drive("IRQB", 0);
        var woken = cpu.Cycles(10);

        Assert.Equal(new BusCycle(0x8001, 0xCB, false, Sync: true), waiting[2]);
        Assert.All(waiting.Skip(3), cycle => Assert.Equal(new BusCycle(0x8002, 0xEA, false), cycle));
        Assert.Contains(new BusCycle(0x9000, 0xEA, false, Sync: true), woken);
    }

    [Fact]
    public void At_power_on_the_registers_come_from_the_seed()
    {
        var first = new CpuOnBench(seed: 42).PowerOn().Cpu.Registers;
        var again = new CpuOnBench(seed: 42).PowerOn().Cpu.Registers;
        var other = new CpuOnBench(seed: 43).PowerOn().Cpu.Registers;

        Assert.Equal(first, again);
        Assert.NotEqual(first, other);
    }

    /// <summary>
    /// The data bus floats, so every byte the CPU reads is the noise it is given: the run still replays
    /// exactly from the seed.
    /// </summary>
    [Fact]
    public void The_same_seed_gives_the_same_state_after_N_cycles_from_power_on()
    {
        static (W65C02SRegisters, List<BusCycle>) Run(ulong seed)
        {
            var cpu = new CpuOnBench(seed).PowerOn();
            var cycles = new List<BusCycle>();
            for (var i = 0; i < 2000; i++)
            {
                cpu.Rise();
                cycles.Add(new BusCycle(cpu.AddressBus, 0, cpu["RWB"] == PinLevel.Low, cpu["SYNC"] == PinLevel.High));
                cpu.Fall();
            }
            return (cpu.Cpu.Registers, cycles);
        }

        var (registers, cycles) = Run(7);
        var (registersAgain, cyclesAgain) = Run(7);
        var (otherRegisters, otherCycles) = Run(8);

        Assert.Equal(registers, registersAgain);
        Assert.Equal(cycles, cyclesAgain);
        Assert.False(registers == otherRegisters && cycles.SequenceEqual(otherCycles));
    }

    /// <summary>A CPU that ran <c>LDA #$5A</c> and is on the write cycle of <c>STA $1234</c>, PHI2 still low.</summary>
    private static CpuOnBench Storing()
    {
        var cpu = new CpuOnBench().PowerOn();
        cpu.Memory[0xFFFC] = 0x00;
        cpu.Memory[0xFFFD] = 0x02;
        new byte[] { 0xA9, 0x5A, 0x8D, 0x34, 0x12 }.CopyTo(cpu.Memory, 0x0200);
        cpu.Reset();
        cpu.Cycles(7 + 2 + 3);
        return cpu;
    }

    /// <summary>A powered CPU reset into a memory full of NOPs, the reset vector pointing at <paramref name="start"/>.</summary>
    private static CpuOnBench NopsFrom(int start)
    {
        var cpu = new CpuOnBench().PowerOn();
        Array.Fill(cpu.Memory, (byte)0xEA);
        cpu.Memory[0xFFFC] = (byte)start;
        cpu.Memory[0xFFFD] = (byte)(start >> 8);
        cpu.Reset();
        cpu.Cycles(7);
        return cpu;
    }
}
