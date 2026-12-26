using Electronic.Contract;
using Electronic.Host.Logic;
using static Electronic.Host.Tests.TestParts;

namespace Electronic.Host.Tests;

/// <summary>The power switch, the pace of simulated time and what a build changed while it runs keeps.</summary>
public sealed class PowerTests
{
    private static readonly TimeSpan Slice = TimeSpan.FromMilliseconds(4);

    private readonly PoweredBuild _build = new();

    private LogicDriver Driver => _build.Driver;

    private RunState Run => Assert.IsType<RunState>(Driver.Slice().Run);

    [Fact]
    public void Nothing_runs_and_nothing_is_due_while_the_power_is_off()
    {
        _build.Fed("ticker");

        Driver.Wait(TimeSpan.FromSeconds(1));

        Assert.Equal(Timeout.InfiniteTimeSpan, Driver.RunSlice());
        Assert.Null(Driver.Slice().Run);
        Assert.Empty(_build.Chips);
    }

    [Fact]
    public void Switching_on_makes_the_chips_and_tells_the_mode_and_off_drops_them()
    {
        var mode = new RecordingMode();
        var bench = new PoweredBuild(mode);
        bench.Fed("ticker");

        var on = bench.Driver.Send(n => new SwitchPower(n, true));
        var run = bench.Driver.Slice().Run;
        var off = bench.Driver.Send(n => new SwitchPower(n, false));

        Assert.Equal(0, Assert.IsType<RunState>(run).Time);
        Assert.Null(bench.Driver.Slice().Run);
        Assert.Equal(1, Assert.Single(bench.Chips).PowerOns);
        Assert.Equal([true, false], mode.Power);
        var events = bench.Driver.Events();
        Assert.Contains(new CommandDone(on, null), events);
        Assert.Contains(new CommandDone(off, null), events);
    }

    [Fact]
    public void Switching_to_the_state_it_is_in_does_nothing()
    {
        var mode = new RecordingMode();
        var bench = new PoweredBuild(mode);

        var off = bench.Driver.Send(n => new SwitchPower(n, false));
        bench.Driver.Slice();
        Assert.Equal(new CommandDone(off, null), Assert.Single(bench.Driver.Events()));
        Assert.Empty(mode.Power);

        bench.Driver.Switch(true);
        bench.Driver.Switch(true);
        bench.Driver.Slice();

        Assert.Equal([true], mode.Power);
        Assert.Equal(1ul, bench.Driver.Seeds);
    }

    [Fact]
    public void Each_power_on_draws_a_seed_and_fresh_chips()
    {
        _build.Fed("ticker");
        Driver.Switch(true);
        Driver.Switch(false);
        Driver.Switch(true);
        Driver.Slice();

        Assert.Equal(2ul, Driver.Seeds);
        Assert.Equal(2, _build.Chips.Count);
        Assert.NotEqual(_build.Chips[0].FirstRandom, _build.Chips[1].FirstRandom);
    }

    [Fact]
    public void Simulated_time_keeps_pace_with_the_clock()
    {
        _build.Fed("ticker");
        Driver.Switch(true);
        Driver.Slice();

        Driver.Wait(TimeSpan.FromMilliseconds(100));

        Assert.Equal(100_000_000, Run.Time);
        Assert.Equal(100, _build.Chips[0].Ticks);
    }

    [Fact]
    public void A_slice_runs_4_ms_at_most_and_asks_for_the_next_one_while_time_is_owed()
    {
        Driver.Switch(true);
        Assert.Equal(Slice, Driver.RunSlice());
        Driver.Clock.Advance(TimeSpan.FromMilliseconds(10));

        Assert.Equal(TimeSpan.Zero, Driver.RunSlice());
        // Each look at the time runs a slice too.
        Assert.Equal(8_000_000, Run.Time);
    }

    [Fact]
    public void A_slice_that_owes_less_than_one_waits_for_the_rest()
    {
        Driver.Switch(true);
        Driver.RunSlice();
        Driver.Clock.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Equal(Slice, Driver.RunSlice());
        Assert.Equal(1_000_000, Run.Time);
    }

    [Fact]
    public void More_than_250_ms_behind_drops_what_is_owed()
    {
        Driver.Switch(true);
        Driver.Slice();

        Driver.Wait(TimeSpan.FromSeconds(10));
        Assert.Equal(4_000_000, Run.Time);

        // The pace starts again from there, the slice that was run included.
        Driver.Wait(TimeSpan.FromMilliseconds(12));
        Assert.Equal(12_000_000, Run.Time);
    }

    [Fact]
    public void A_build_changed_while_running_keeps_the_chips_and_their_state()
    {
        _build.Fed("ticker");
        Driver.Switch(true);
        Driver.Slice();
        Driver.Wait(TimeSpan.FromMilliseconds(10));

        // A board (5), a lamp (6) beside them, a wire to it (7) then taken off.
        Driver.Send(n => Place(n, "board"));
        _build.Place("lamp");
        _build.Wire(1, 1, 6, 1);
        Driver.Send(n => new RemoveItem(n, 7));
        Driver.Wait(TimeSpan.FromMilliseconds(10));

        var chip = Assert.Single(_build.Chips);
        Assert.Equal((1, 20), (chip.PowerOns, chip.Ticks));
    }

    [Fact]
    public void A_part_placed_while_running_gets_its_chip_and_a_removed_one_loses_it()
    {
        Driver.Switch(true);
        _build.Place("ticker");
        Driver.Wait(TimeSpan.FromMilliseconds(4));
        Driver.Send(n => new RemoveItem(n, 1));
        _build.Place("cell");
        _build.Place("ticker");
        _build.Wire(2, 1, 3, 1);
        _build.Wire(2, 2, 3, 2);
        Driver.Wait(TimeSpan.FromMilliseconds(8));

        Assert.Equal(2, _build.Chips.Count);
        // The first was never fed.
        Assert.Equal((0, 1), (_build.Chips[0].PowerOns, _build.Chips[1].PowerOns));
        Assert.Equal(8, _build.Chips[1].Ticks);
    }
}
