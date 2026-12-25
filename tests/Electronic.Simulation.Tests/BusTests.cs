namespace Electronic.Simulation.Tests;

/// <summary>
/// The same bus cycles come out with the nets grouped, not grouped and every net solved, on right and wrong wirings, and the
/// order of the events of one instant changes nothing.
/// </summary>
public sealed class BusTests
{
    private const long Cycles = 3000, Cycle = 1000;

    private static (Processor Processor, ulong Fingerprint) Run(Wiring wiring, EngineOptions options, long cycles = Cycles)
    {
        var (rig, processor, _, _) = BusRig.Build(wiring);
        var engine = rig.Load(seed: 5, options);
        engine.Advance(cycles * Cycle);
        Assert.Null(engine.Fault);
        return (processor, engine.StateFingerprint());
    }

    [Theory]
    [InlineData(Wiring.Right)]
    [InlineData(Wiring.Crossed)]
    [InlineData(Wiring.InTheAir)]
    [InlineData(Wiring.Opposed)]
    [InlineData(Wiring.WithLeds)]
    public void Grouping_solving_and_the_order_of_ties_change_no_bus_cycle(Wiring wiring)
    {
        var (grouped, fingerprint) = Run(wiring, new EngineOptions());

        Assert.True(grouped.Cycles.Count >= Cycles - 1);
        foreach (var options in new EngineOptions[] { new() { GroupNets = false }, new() { SolveEveryNet = true }, new() { ReverseTies = true } })
        {
            var (other, print) = Run(wiring, options);
            Assert.Equal(grouped.Cycles, other.Cycles);
            Assert.Equal(fingerprint, print);
        }
    }

    [Fact]
    public void On_a_right_wiring_the_processor_reads_the_ROM_and_what_it_wrote_to_the_RAM()
    {
        var (processor, _) = Run(Wiring.Right, new EngineOptions());

        var written = new Dictionary<int, int>();
        var checkedReads = 0;
        foreach (var (_, address, data, read) in processor.Cycles.Skip(1))
        {
            if (!read) written[address] = data;
            else if (address >= 0x80) Assert.Equal(Memory.RomByte(address - 0x80), data);
            else if (written.TryGetValue(address, out var stored))
            {
                Assert.Equal(stored, data);
                checkedReads++;
            }
        }
        Assert.True(checkedReads > 100);
    }

    [Theory]
    [InlineData(Wiring.Crossed)]
    [InlineData(Wiring.InTheAir)]
    [InlineData(Wiring.Opposed)]
    public void A_wrong_wiring_gives_other_bytes(Wiring wiring)
    {
        var right = Run(Wiring.Right, new EngineOptions(), 300).Processor.Cycles;

        Assert.NotEqual(right, Run(wiring, new EngineOptions(), 300).Processor.Cycles);
    }

    [Fact]
    public void A_memory_slower_than_the_clock_allows_gives_a_wrong_byte()
    {
        static int Wrong(int delay)
        {
            var (rig, processor, _, _) = BusRig.Build(Wiring.Right, romDelay: delay);
            rig.Load().Advance(200 * Cycle);
            return processor.Cycles.Skip(1).Count(c => c.Read && c.Address >= 0x80 && c.Data != Memory.RomByte(c.Address - 0x80));
        }

        Assert.Equal(0, Wrong(900));
        Assert.True(Wrong(1100) > 20);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(1000)]
    public void How_time_is_cut_changes_nothing(long slice)
    {
        static (List<(long, int, int, bool)>, ulong) Run(long slice)
        {
            var (rig, processor, _, _) = BusRig.Build(Wiring.InTheAir);
            var engine = rig.Load(seed: 5);
            while (engine.Now < 100 * Cycle && !engine.IsStopped)
                engine.Advance(Math.Min(slice, 100 * Cycle - engine.Now));
            Assert.Null(engine.Fault);
            return (processor.Cycles, engine.StateFingerprint());
        }

        var (cycles, fingerprint) = Run(100 * Cycle);
        var (sliced, print) = Run(slice);

        Assert.Equal(cycles, sliced);
        Assert.Equal(fingerprint, print);
    }

    [Fact]
    public void The_same_seed_gives_the_same_run_and_another_seed_another_noise()
    {
        static (List<(long, int, int, bool)>, ulong) Run(ulong seed)
        {
            var (rig, processor, _, _) = BusRig.Build(Wiring.InTheAir);
            var engine = rig.Load(seed);
            engine.Advance(200 * Cycle);
            return (processor.Cycles, engine.StateFingerprint());
        }

        Assert.Equal(Run(5).Item1, Run(5).Item1);
        Assert.Equal(Run(5).Item2, Run(5).Item2);
        Assert.NotEqual(Run(5).Item1, Run(6).Item1);
    }

    /// <summary>
    /// Frozen: it changes only when the engine's behaviour does (the order of an instant, the noise, the solver), and then
    /// every replay changes too.
    /// </summary>
    [Fact]
    public void The_same_circuit_and_seed_give_a_frozen_state_fingerprint()
    {
        var (rig, _, _, _) = BusRig.Build(Wiring.InTheAir);
        var engine = rig.Load(seed: 0x6502);

        engine.Advance(200 * Cycle + 123);

        Assert.Equal(13_900_388_484_348_196_193UL, engine.StateFingerprint());
    }

    [Fact]
    public void A_net_in_contention_has_the_voltage_the_solver_gives_it()
    {
        static double[] Run(EngineOptions options)
        {
            var (rig, _, _, data) = BusRig.Build(Wiring.Opposed);
            var engine = rig.Load(seed: 5, options);
            var volts = new List<double>();
            for (var i = 0; i < 200; i++)
            {
                engine.Advance(333);
                volts.AddRange(data.Select(net => engine.Read(net).Volts));
            }
            return [.. volts];
        }

        var digital = Run(new EngineOptions());

        Assert.Equal(digital, Run(new EngineOptions { SolveEveryNet = true }));
        Assert.Contains(digital, v => v is > 0.1 and < 4.9);
    }
}
