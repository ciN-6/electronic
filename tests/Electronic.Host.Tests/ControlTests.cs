using Electronic.Contract;
using Electronic.Host.Logic;
using static Electronic.Host.Tests.TestParts;

namespace Electronic.Host.Tests;

/// <summary>Operating a control: no change of the build, which the mode is neither asked nor told.</summary>
public sealed class ControlTests
{
    [Fact]
    public void A_part_is_placed_with_each_control_at_0_and_keeps_where_it_is_set()
    {
        var bench = new PoweredBuild();
        bench.Place("ticker");
        var placed = bench.Driver.Slice().Build;

        bench.Set(1, 0, 3);
        var set = bench.Driver.Slice().Build;
        bench.Driver.Send(n => new MovePart(n, 1, new(500, 0), []));

        Assert.Equal([0], placed.Parts[0].Controls);
        Assert.Equal([3], set.Parts[0].Controls);
        Assert.True(set.Version > placed.Version);
        Assert.Equal([3], bench.Driver.Slice().Build.Parts[0].Controls);
    }

    [Fact]
    public void The_mode_is_neither_asked_nor_told()
    {
        var mode = new RecordingMode();
        var bench = new PoweredBuild(mode);
        bench.Place("switch");
        bench.Driver.Slice();
        mode.Calls.Clear();

        bench.Set(1, 0, 1);
        bench.Driver.Slice();

        Assert.Empty(mode.Calls);
    }

    [Theory]
    [InlineData(9, 0, 1, "standard", "no-such-item")]
    [InlineData(1, 1, 1, "standard", "no-such-control")]
    [InlineData(1, -1, 1, "standard", "no-such-control")]
    [InlineData(1, 0, 4, "standard", "closed-position")]
    [InlineData(1, 0, -1, "standard", "closed-position")]
    [InlineData(1, 0, 2, "slow", "closed-position")]
    public void What_cannot_be_set_is_refused(int id, int control, int value, string grade, string why)
    {
        var bench = new PoweredBuild();
        bench.Place("ticker", grade);
        var before = bench.Driver.Slice().Build;
        bench.Driver.Events();

        bench.Set(id, control, value);

        Assert.Same(before, bench.Driver.Slice().Build);
        var refused = Assert.IsType<CommandRefused>(Assert.Single(bench.Driver.Events()));
        Assert.Equal("build.refused." + why, refused.Reason.Key);
    }

    [Fact]
    public void A_running_chip_sees_the_control_move_and_is_not_reset()
    {
        var bench = new PoweredBuild();
        bench.Fed("ticker", grade: "slow");
        bench.Driver.Switch(true);
        bench.Driver.Wait(TimeSpan.FromMilliseconds(4));

        bench.Set(2, 0, 1);
        bench.Driver.Slice();

        var chip = Assert.Single(bench.Chips);
        Assert.Equal((1, 1), (chip.Speed, chip.PowerOns));
    }

    [Fact]
    public void A_switch_closed_while_running_lights_the_lamp()
    {
        var bench = new PoweredBuild();
        bench.Place("cell");
        bench.Place("switch");
        bench.Place("lamp");
        bench.Wire(1, 1, 2, 1);
        bench.Wire(2, 2, 3, 1);
        bench.Wire(3, 2, 1, 2);
        bench.Driver.Switch(true);
        bench.Driver.Wait(TimeSpan.FromMilliseconds(4));
        var dark = Light(bench);

        bench.Set(2, 0, 1);
        bench.Driver.Slice();
        bench.Driver.Wait(TimeSpan.FromMilliseconds(4));

        Assert.Equal(0, dark);
        Assert.Equal(0.5, Light(bench), 3);

        static double Light(PoweredBuild bench) => bench.Driver.Slice().Run!.Elements[3][0].Brightness;
    }
}
