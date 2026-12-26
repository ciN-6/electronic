using Electronic.Host.Logic;

namespace Electronic.Host.Tests;

/// <summary>What a snapshot shows of the one-way elements: their brightness averaged since the last one taken.</summary>
public sealed class BrightnessTests
{
    private readonly PoweredBuild _build = new();

    public BrightnessTests()
    {
        _build.Place("cell");
        _build.Place("switch");
        _build.Place("lamp");
        _build.Wire(1, 1, 2, 1);
        _build.Wire(2, 2, 3, 1);
        _build.Wire(3, 2, 1, 2);
    }

    private LogicDriver Driver => _build.Driver;

    private double Seen() => Driver.Slice().Run!.Elements[3][0].Brightness;

    // A control moves between two slices: the slice that applies it must not publish.
    private void Lever(bool closed)
    {
        _build.Set(2, 0, closed ? 1 : 0);
        Driver.RunSlice();
    }

    [Fact]
    public void It_is_the_average_since_the_last_snapshot()
    {
        Driver.Switch(true);
        Assert.Equal(0, Seen());

        Lever(closed: true);
        Driver.Wait(TimeSpan.FromMilliseconds(28));
        Lever(closed: false);
        Driver.Wait(TimeSpan.FromMilliseconds(12));

        Assert.Equal(0.35, Seen(), 3);
        Driver.Wait(TimeSpan.FromMilliseconds(8));
        Assert.Equal(0, Seen(), 3);
    }

    [Fact]
    public void It_is_the_one_of_the_instant_when_no_time_passed()
    {
        Driver.Switch(true);
        Assert.Equal(0, Seen());

        Lever(closed: true);

        Assert.Equal(0.5, Seen(), 3);
    }

    [Fact]
    public void A_part_just_placed_is_averaged_from_then_on()
    {
        Driver.Switch(true);
        Lever(closed: true);
        Driver.Slice();
        Driver.Wait(TimeSpan.FromMilliseconds(40));
        _build.Place("lamp");
        _build.Wire(2, 2, 7, 1);
        _build.Wire(7, 2, 1, 2);
        Driver.Wait(TimeSpan.FromMilliseconds(8));

        var run = Driver.Slice().Run!;

        Assert.Equal(0.5, run.Elements[7][0].Brightness, 3);
        Assert.Equal(0.5, run.Elements[3][0].Brightness, 3);
        Assert.Equal([3, 7], run.Elements.Keys.Order());
    }
}
