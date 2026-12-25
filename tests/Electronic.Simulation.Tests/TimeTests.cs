using Electronic.Contract.Chips;

namespace Electronic.Simulation.Tests;

/// <summary>Simulated time stops short of <see cref="long.MaxValue"/>, which stands for "never".</summary>
public sealed class TimeTests
{
    [Theory]
    [InlineData(long.MaxValue)]
    [InlineData(long.MaxValue - 1)]
    public void A_wake_or_a_write_too_far_to_count_never_comes(long far)
    {
        var rig = new Rig();
        var net = rig.Net();
        var lever = rig.Lever(net, position: 0);
        var wakes = new List<(long, bool)>();
        PinGroup output = default;
        var chip = new TestChip(
            pins => output = pins.Group([1]),
            (in Pins pins) =>
            {
                wakes.Add((pins.Now, pins.TimeIsUp));
                if (pins.Now == 0) return;
                pins.WakeIn(far);
                pins.Write(output, 1, after: int.MaxValue);
            });
        var id = rig.Chip(chip, [], [rig.Net()]);
        rig.With(id, part => part with { Controls = [0] });
        var engine = rig.Load();
        engine.Advance(10);
        engine.SetControl(id, 0, 1);

        engine.Advance(long.MaxValue);
        engine.Advance(long.MaxValue);
        engine.SetControl(lever, 0, 1);

        Assert.Equal([(0L, false), (10, false)], wakes);
        Assert.Equal(long.MaxValue - 1, engine.Now);
        Assert.False(engine.IsStopped);
    }

    [Fact]
    public void A_delay_that_would_pass_the_end_of_time_never_does()
    {
        var rig = new Rig();
        var net = rig.Net();
        var lever = rig.Lever(net, position: 0);
        var probe = rig.Probe(net, delay: 100);
        var engine = rig.Load();
        engine.Advance(long.MaxValue - 50);
        probe.Seen.Clear();

        engine.SetControl(lever, 0, 1);
        engine.Advance(1000);

        Assert.Empty(probe.Seen);
    }

    [Fact]
    public void Late_in_time_a_net_keeps_its_voltage_for_5_microseconds_all_the_same_and_one_never_driven_stays_undefined()
    {
        var rig = new Rig();
        var (net, never) = (rig.Net(), rig.Net());
        var lever = rig.Lever(net, position: 1);
        rig.Probe(never);
        var engine = rig.Load();
        engine.Advance(long.MaxValue / 2 + long.MaxValue / 4);

        Assert.Equal(Level.Undefined, engine.Read(never).Level);
        engine.SetControl(lever, 0, 2);
        engine.Advance(4000);
        Assert.Equal(Level.High, engine.Read(net).Level);
        engine.Advance(1001);
        Assert.Equal(Level.Undefined, engine.Read(net).Level);
    }
}
