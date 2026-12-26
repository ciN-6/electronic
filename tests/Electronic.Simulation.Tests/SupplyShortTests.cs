using Electronic.Contract.Chips;

namespace Electronic.Simulation.Tests;

/// <summary>
/// Supplies joined so that they cannot all hold their voltage hold nothing while it lasts, and burn out after 0.5 s of
/// simulated time (ADR-0017). V1's scenarios.
/// </summary>
public sealed class SupplyShortTests
{
    private const long Second = 1_000_000_000;
    private const long HalfSecond = Second / 2;

    [Fact]
    public void A_supply_whose_terminals_are_joined_burns_out_after_half_a_second_to_the_nanosecond()
    {
        var rig = new Rig(powered: false);
        var supply = rig.Add(TestParts.Supply(5), null, rig.Gnd, rig.Gnd);
        var engine = rig.Load();

        engine.Advance(HalfSecond - 1);
        Assert.False(engine.IsSupplyBurnt(supply, 0));
        Assert.True(engine.SupplyOverload(supply, 0) is > 0.99 and < 1);

        engine.Advance(1);

        Assert.True(engine.IsSupplyBurnt(supply, 0));
        Assert.Equal(1, engine.SupplyOverload(supply, 0));
        Assert.Equal([new SimulationReport(SimulationReportKind.SupplyBurnOut, supply, 0, HalfSecond)], engine.Reports.ToArray());
    }

    [Fact]
    public void A_burnt_supply_holds_nothing_and_says_so_once()
    {
        var rig = new Rig(powered: false);
        rig.Add(TestParts.Supply(5), null, rig.Gnd, rig.Gnd);
        var engine = rig.Load();
        engine.Advance(HalfSecond);
        Assert.True(engine.Read(rig.Gnd).IsFloating);

        engine.ClearReports();
        engine.Advance(10 * Second);

        Assert.Empty(engine.Reports.ToArray());
        Assert.False(engine.IsStopped);
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(9, false)]
    public void Two_supplies_that_cannot_both_hold_their_voltage_burn_out_together(double volts, bool reversed)
    {
        var rig = new Rig();
        var other = reversed
            ? rig.Add(TestParts.Supply(volts), null, rig.Gnd, rig.Vcc)
            : rig.Add(TestParts.Supply(volts), null, rig.Vcc, rig.Gnd);
        var engine = rig.Load();

        engine.Advance(HalfSecond - 1);
        Assert.False(engine.IsSupplyBurnt(rig.Supply, 0) || engine.IsSupplyBurnt(other, 0));
        Assert.True(engine.Read(rig.Vcc).IsFloating);
        engine.Advance(1);

        Assert.True(engine.IsSupplyBurnt(rig.Supply, 0) && engine.IsSupplyBurnt(other, 0));
        Assert.Equal(2, engine.Reports.Length);
    }

    [Fact]
    public void Supplies_that_agree_share_their_nets_and_supplies_in_series_add_up()
    {
        var rig = new Rig();
        var top = rig.Net();
        rig.Add(TestParts.Supply(5), null, rig.Vcc, rig.Gnd);
        rig.Add(TestParts.Supply(9), null, top, rig.Vcc);

        var engine = rig.Load();
        engine.Advance(30 * Second);

        Assert.Empty(engine.Reports.ToArray());
        Assert.Equal(5, engine.Read(rig.Vcc).Volts);
        Assert.Equal(14, engine.Read(top).Volts);
        Assert.Equal(0, engine.Read(rig.Gnd).Volts);
    }

    [Fact]
    public void A_loop_of_three_supplies_that_does_not_add_up_is_one_short()
    {
        var rig = new Rig();
        var top = rig.Net();
        var second = rig.Add(TestParts.Supply(5), null, top, rig.Vcc);
        var third = rig.Add(TestParts.Supply(9), null, top, rig.Gnd);
        var engine = rig.Load();

        engine.Advance(HalfSecond);

        Assert.All([rig.Supply, second, third], id => Assert.True(engine.IsSupplyBurnt(id, 0)));
    }

    [Fact]
    public void Two_boards_that_share_only_their_ground_do_not_fall_with_each_other()
    {
        var rig = new Rig();
        var other = rig.Net();
        var sound = rig.Add(TestParts.Supply(9), null, other, rig.Gnd);
        var bridge = rig.Button(rig.Vcc, rig.Gnd);
        var engine = rig.Load();

        engine.SetControl(bridge, 0, 1);
        engine.Advance(10 * Second);

        Assert.True(engine.IsSupplyBurnt(rig.Supply, 0));
        Assert.False(engine.IsSupplyBurnt(sound, 0));
        Assert.Equal(0, engine.SupplyOverload(sound, 0));
        Assert.Equal(9, engine.Read(other).Volts);
    }

    [Fact]
    public void The_chips_on_shorted_rails_lose_power_meanwhile_and_start_again_once_it_is_gone()
    {
        var rig = new Rig();
        var bridge = rig.Button(rig.Vcc, rig.Gnd);
        var net = rig.Net();
        var inverter = rig.Chip(new Inverter(), [rig.Gnd], [net]);
        var engine = rig.Load();
        engine.Advance(10);
        Assert.Equal(Level.High, engine.Read(net).Level);

        engine.SetControl(bridge, 0, 1);
        engine.Advance(HalfSecond / 2);
        Assert.False(engine.IsPowered(inverter));
        Assert.True(engine.Read(net).IsFloating);

        engine.SetControl(bridge, 0, 0);
        engine.Advance(10);

        Assert.Equal(Level.High, engine.Read(net).Level);
        Assert.False(engine.IsChipBurnt(inverter));
    }

    [Fact]
    public void The_overload_of_a_supply_never_goes_down()
    {
        var rig = new Rig();
        var bridge = rig.Button(rig.Vcc, rig.Gnd);
        var engine = rig.Load();
        engine.SetControl(bridge, 0, 1);
        engine.Advance(HalfSecond / 2);
        engine.SetControl(bridge, 0, 0);
        engine.Advance(Second);
        Assert.Equal(0.5, engine.SupplyOverload(rig.Supply, 0));

        engine.SetControl(bridge, 0, 1);
        engine.Advance(HalfSecond / 2 - 1);
        Assert.False(engine.IsSupplyBurnt(rig.Supply, 0));
        engine.Advance(1);

        Assert.True(engine.IsSupplyBurnt(rig.Supply, 0));
    }

    [Fact]
    public void A_supply_burnt_in_the_circuit_given_holds_nothing_from_the_start()
    {
        var rig = new Rig();
        rig.With(rig.Supply, part => part with { BurntSupplies = [0] });

        var engine = rig.Load();
        engine.Advance(Second);

        Assert.True(engine.Read(rig.Vcc).IsFloating);
        Assert.Equal(1, engine.SupplyOverload(rig.Supply, 0));
        Assert.Empty(engine.Reports.ToArray());
    }

    [Fact]
    public void Another_supply_holds_the_rails_of_a_burnt_one()
    {
        var rig = new Rig();
        rig.With(rig.Supply, part => part with { BurntSupplies = [0] });
        rig.Add(TestParts.Supply(5), null, rig.Vcc, rig.Gnd);

        var engine = rig.Load();

        Assert.Equal(5, engine.Read(rig.Vcc).Volts);
    }

    [Fact]
    public void A_resistor_to_a_dead_rail_is_open()
    {
        var rig = new Rig();
        var net = rig.Net();
        var pull = rig.Resistor(1000, net, rig.Vcc);
        rig.With(rig.Supply, part => part with { BurntSupplies = [0] });

        var engine = rig.Load();

        Assert.True(engine.Read(net).IsFloating);
        Assert.Equal(0, engine.ResistorCurrent(pull, 0));
    }

    [Fact]
    public void The_same_seed_and_circuit_burn_at_the_same_instant_and_the_same_fingerprint()
    {
        static (long, ulong) Run()
        {
            var rig = new Rig();
            rig.Chip(new Inverter(), [rig.Net()], [rig.Net()]);
            rig.Add(TestParts.Supply(5), null, rig.Gnd, rig.Vcc);
            var engine = rig.Load(seed: 7);
            engine.Advance(2 * Second);
            return (engine.Reports[^1].Time, engine.StateFingerprint());
        }

        Assert.Equal(Run(), Run());
        Assert.Equal(HalfSecond, Run().Item1);
    }
}
