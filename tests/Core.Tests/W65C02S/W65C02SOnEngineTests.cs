using Core.Parts.ClockModule;
using Core.Parts.W65C02S;
using Electronic.Simulation;

namespace Core.Tests.W65C02S;

/// <summary>The processor wired on the engine with the other parts of <c>core</c>.</summary>
public sealed class W65C02SOnEngineTests
{
    private const long Millisecond = 1_000_000;

    [Fact]
    public void Without_ground_the_CPU_is_not_powered()
    {
        var bench = new TestCircuit();
        var (vcc, gnd, address) = (bench.Net(), bench.Net(), bench.Net());
        bench.Supply(vcc, gnd);
        var cpu = bench.Add("w65c02s", new W65C02SChip(), (8, vcc), (9, address));
        var engine = bench.Load();
        engine.Advance(Millisecond);

        Assert.False(engine.IsPowered(cpu));
        Assert.True(engine.Read(address).IsFloating);
    }

    /// <summary>
    /// Scenarios, stage 1: with <c>$EA</c> on the data bus through resistors, single-stepped by the clock module, the CPU
    /// reads its reset vector as <c>$EAEA</c>, jumps there, then runs NOP after NOP.
    /// </summary>
    [Fact]
    public void With_EA_on_the_data_bus_the_CPU_resets_and_fetches_NOP_after_NOP_from_EAEA()
    {
        var bench = new TestCircuit();
        var (vcc, gnd, clk, resb, sync) = (bench.Net(), bench.Net(), bench.Net(), bench.Net(), bench.Net());
        var address = bench.Nets(16);
        var data = bench.Nets(8);
        bench.Supply(vcc, gnd);
        var clock = bench.Add("clock-module", new ClockModuleChip(), (1, gnd), (2, vcc), (3, clk));
        for (var bit = 0; bit < 8; bit++)
            bench.Resistor("resistor-1k", data[bit], ((0xEA >> bit) & 1) != 0 ? vcc : gnd);
        bench.Resistor("resistor-1k", vcc, resb);
        var button = bench.Add("push-button", null, (1, resb), (4, resb), (2, gnd), (3, gnd));
        var wiring = new List<(int, int)>
        {
            (8, vcc), (21, gnd), (37, clk), (40, resb), (7, sync),
            (2, vcc), (4, vcc), (6, vcc), (36, vcc), (38, vcc),
        };
        wiring.AddRange(address.Select((net, bit) => (bit < 12 ? 9 + bit : 10 + bit, net)));
        wiring.AddRange(data.Select((net, bit) => (33 - bit, net)));
        bench.Add("w65c02s", new W65C02SChip(), [.. wiring]);
        var engine = bench.Load();
        engine.SetControl(clock, ClockModuleChip.StepMode, 1);

        engine.SetControl(button, 0, 1);
        Step();
        Step();
        engine.SetControl(button, 0, 0);
        var reset = Enumerable.Range(0, 7).Select(_ => Step()).ToList();
        var running = Enumerable.Range(0, 6).Select(_ => Step()).ToList();

        Assert.Equal([(0xFFFC, false), (0xFFFD, false)], reset.Skip(5));
        Assert.Equal(
            [(0xEAEA, true), (0xEAEB, false), (0xEAEB, true), (0xEAEC, false), (0xEAEC, true), (0xEAED, false)],
            running);

        // One press of the clock: the bus cycle seen while PHI2 is high.
        (int Address, bool Sync) Step()
        {
            engine.SetControl(clock, ClockModuleChip.Step, 1);
            engine.Advance(10 * Millisecond);
            var value = 0;
            for (var bit = 0; bit < 16; bit++)
                value |= engine.Read(address[bit]).Level == Level.High ? 1 << bit : 0;
            var seen = (value, engine.Read(sync).Level == Level.High);
            engine.SetControl(clock, ClockModuleChip.Step, 0);
            engine.Advance(20 * Millisecond);
            return seen;
        }
    }
}
