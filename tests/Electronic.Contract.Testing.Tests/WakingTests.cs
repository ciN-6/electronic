using Electronic.Contract.Chips;
using Electronic.Contract.Electrical;

namespace Electronic.Contract.Testing.Tests;

public sealed class WakingTests
{
    private readonly List<string> _wakes = [];
    private PinGroup _a, _b;

    private ChipTestBench Watch(WakeOn a, int delayA = 0, WakeOn b = WakeOn.Never, int delayB = 0) =>
        new(new LambdaChip(
            pins =>
            {
                _a = pins.Group([1], a, delayA);
                _b = pins.Group([2], b, delayB);
            },
            wake: (in Pins pins) =>
            {
                var told = a is WakeOn.Rise or WakeOn.Fall or WakeOn.Edge;
                var edge = told && pins.Rose(_a) ? " rose" : told && pins.Fell(_a) ? " fell" : "";
                _wakes.Add($"{pins.Now}{edge}{(pins.TimeIsUp ? " time" : "")}");
            }),
            TestData.Gate, 1, 0);

    [Theory]
    [InlineData(WakeOn.Never)]
    [InlineData(WakeOn.Change)]
    public void Rose_and_Fell_are_refused_on_a_group_not_declared_with_an_edge(WakeOn wake)
    {
        PinGroup group = default;
        _ = new ChipTestBench(
            new LambdaChip(pins => group = pins.Group([1], wake), (in Pins pins) =>
            {
                // A ref struct cannot be caught by a lambda, so each call has its own try.
                Exception? rose = null, fell = null;
                try { pins.Rose(group); } catch (InvalidOperationException e) { rose = e; }
                try { pins.Fell(group); } catch (InvalidOperationException e) { fell = e; }
                Assert.NotNull(rose);
                Assert.NotNull(fell);
            }),
            TestData.Gate);
    }

    [Fact]
    public void Change_wakes_on_the_first_level_and_on_every_other_one()
    {
        var bench = Watch(WakeOn.Change);

        bench.Drive(1, 0);
        bench.Drive(1, 0);
        bench.Drive(1, 1);

        // Power-on, the first level and one change; a Change group is told no edge.
        Assert.Equal(["0", "0", "0"], _wakes);
    }

    [Fact]
    public void Going_to_an_undefined_level_wakes_nothing()
    {
        var bench = Watch(WakeOn.Change);
        bench.Drive(1, 1);
        _wakes.Clear();

        bench.Release(1);
        bench.Advance(10_000);
        Assert.Empty(_wakes);

        bench.Drive(1, 1);
        Assert.Equal(["10000"], _wakes);
    }

    [Fact]
    public void A_level_kept_and_driven_again_is_no_change()
    {
        var bench = Watch(WakeOn.Change);
        bench.Drive(1, 1);
        bench.Release(1);
        bench.Advance(4999);
        _wakes.Clear();

        bench.Drive(1, 1);

        Assert.Empty(_wakes);
    }

    [Theory]
    [InlineData(1, new string[0])]
    [InlineData(0, new[] { "20000 fell" })]
    public void An_edge_joins_two_defined_levels(int after, string[] expected)
    {
        var bench = Watch(WakeOn.Edge);
        bench.Drive(1, 1);
        bench.Release(1);
        bench.Advance(20_000);
        _wakes.Clear();

        bench.Drive(1, after);

        // 1, undefined, 1 is not an edge: the chip is not woken at all.
        Assert.Equal(expected, _wakes);
    }

    [Fact]
    public void Rise_and_Fall_wake_on_their_own_edge_and_not_on_the_first_level()
    {
        var bench = Watch(WakeOn.Rise);
        bench.Drive(1, 1);
        _wakes.Clear();

        bench.Drive(1, 0);
        bench.Drive(1, 1);
        Assert.Equal(["0 rose"], _wakes);

        _wakes.Clear();
        bench = Watch(WakeOn.Fall);
        bench.Drive(1, 0);
        bench.Drive(1, 1);
        bench.Drive(1, 0);
        Assert.Equal(["0", "0 fell"], _wakes);
    }

    [Fact]
    public void An_edge_is_told_in_the_wake_at_its_instant_only_once()
    {
        var bench = Watch(WakeOn.Rise);
        bench.Drive(1, 0);
        bench.Drive(1, 1);
        bench.SetControl(0, 1);

        Assert.Equal(["0", "0 rose", "0"], _wakes);
    }

    [Fact]
    public void Several_pins_driven_together_wake_the_chip_once()
    {
        var bench = Watch(WakeOn.Change, b: WakeOn.Change);
        _wakes.Clear();

        bench.Drive([1, 2], 3);

        Assert.Equal(["0"], _wakes);
    }

    [Fact]
    public void The_chip_is_woken_once_every_group_has_held_for_its_delay()
    {
        var bench = Watch(WakeOn.Change, 100, WakeOn.Change, 10);
        _wakes.Clear();

        bench.Drive(1, 1);
        bench.Advance(50);
        bench.Drive(2, 1);
        bench.Advance(49);
        Assert.Empty(_wakes);
        bench.Advance(1);
        Assert.Equal(["100"], _wakes);

        // Group a still holds, so b alone waits its own delay.
        bench.Advance(100);
        bench.Drive(2, 0);
        bench.Advance(10);
        Assert.Equal(["100", "210"], _wakes);
    }

    [Fact]
    public void Each_change_re_arms_the_delay()
    {
        var bench = Watch(WakeOn.Change, 100);
        _wakes.Clear();

        bench.Drive(1, 1);
        bench.Advance(99);
        bench.Drive(1, 0);
        bench.Advance(99);
        Assert.Empty(_wakes);
        bench.Advance(1);

        Assert.Equal(["199"], _wakes);
    }

    [Fact]
    public void A_write_replaces_the_one_still_pending_to_its_group()
    {
        PinGroup y = default;
        var bench = new ChipTestBench(
            new LambdaChip(pins => y = pins.Group([3]), (in Pins pins) =>
            {
                if (pins.Control(0) == 1) pins.Write(y, 1, 100);
                if (pins.Control(0) == 2) pins.Write(y, 0, 200);
            }),
            TestData.Gate, 1, 0);

        bench.SetControl(0, 1);
        bench.SetControl(0, 2);
        bench.Advance(199);
        Assert.False(bench.IsDriven(3));
        bench.Advance(1);

        Assert.Equal(0, bench.Read(3));
    }

    [Fact]
    public void Writes_landing_at_an_instant_are_applied_before_the_chip_is_woken()
    {
        PinGroup y = default, z = default;
        var seen = new List<(long, int, int)>();
        var bench = new ChipTestBench(
            new LambdaChip(
                pins =>
                {
                    y = pins.Group([1], WakeOn.Change);
                    z = pins.Group([2], WakeOn.Change);
                },
                wake: (in Pins pins) => seen.Add((pins.Now, pins.Read(y), pins.Read(z))),
                powerOn: (in Pins pins) =>
                {
                    pins.Write(y, 1, 5);
                    pins.Write(z, 1, 5);
                }),
            TestData.Of(PinKind.Output, PinKind.Output));

        seen.Clear();
        bench.Advance(5);

        Assert.Equal([(5L, 1, 1)], seen);
    }

    [Fact]
    public void A_time_asked_for_replaces_the_pending_one_and_is_up_once()
    {
        var wakes = new List<(long, bool)>();
        var bench = new ChipTestBench(
            new LambdaChip(_ => { }, (in Pins pins) =>
            {
                wakes.Add((pins.Now, pins.TimeIsUp));
                if (pins.Control(0) == 1) pins.WakeIn(100);
                if (pins.Control(0) == 2) pins.WakeIn(30);
            }),
            TestData.Gate, 1, 0);
        bench.SetControl(0, 1);
        bench.SetControl(0, 2);
        bench.SetControl(0, 0);
        wakes.Clear();

        bench.Advance(30);
        bench.SetControl(0, 3);
        bench.Advance(1000);

        Assert.Equal([(30L, true), (30L, false)], wakes);
    }

    [Fact]
    public void What_is_too_far_to_count_never_comes()
    {
        var wakes = new List<(long, bool)>();
        var bench = new ChipTestBench(
            new LambdaChip(_ => { }, (in Pins pins) =>
            {
                wakes.Add((pins.Now, pins.TimeIsUp));
                if (pins.Control(0) == 1) pins.WakeIn(long.MaxValue);
            }),
            TestData.Gate, 1, 0);
        bench.SetControl(0, 1);
        wakes.Clear();

        bench.Advance(long.MaxValue);
        bench.SetControl(0, 2);

        Assert.Equal([(long.MaxValue - 1, false)], wakes);
        Assert.Equal(long.MaxValue - 1, bench.Now);
    }

    [Fact]
    public void A_control_wakes_the_chip_only_when_its_value_changes()
    {
        var bench = Watch(WakeOn.Never);
        _wakes.Clear();

        bench.SetControl(0, 0);
        Assert.Empty(_wakes);
        bench.SetControl(0, 1);
        Assert.Equal(["0"], _wakes);
    }

    [Fact]
    public void Power_off_releases_the_outputs_and_drops_what_was_pending()
    {
        var bench = new ChipTestBench(new Divider(), TestData.Of(PinKind.Output));
        bench.Advance(Divider.HalfPeriodNs + 1);
        Assert.Equal(1, bench.Read(1));

        bench.PowerOff();
        Assert.False(bench.IsDriven(1));
        bench.Advance(10_000);
        Assert.Equal(PinLevel.Undefined, bench.Level(1));

        bench.PowerOn();
        bench.Advance(1);
        Assert.Equal(0, bench.Read(1));
        bench.Advance(Divider.HalfPeriodNs);
        Assert.Equal(1, bench.Read(1));
    }

    [Fact]
    public void A_chip_with_no_power_is_not_woken_and_power_on_wakes_it_again()
    {
        var bench = Watch(WakeOn.Change, 100);
        bench.Drive(1, 0);
        bench.PowerOff();
        _wakes.Clear();

        bench.Drive(1, 1);
        bench.SetControl(0, 1);
        bench.Advance(1000);
        Assert.Empty(_wakes);

        bench.PowerOn();
        bench.PowerOn();
        Assert.Equal(["1000"], _wakes);
    }

    [Fact]
    public void The_first_level_after_power_on_from_an_undefined_pin_is_no_edge()
    {
        var bench = Watch(WakeOn.Edge);
        bench.Drive(1, 0);
        bench.Release(1);
        bench.PowerOff();
        bench.Advance(10_000);
        bench.PowerOn();
        _wakes.Clear();

        bench.Drive(1, 1);

        Assert.Empty(_wakes);
    }
}
