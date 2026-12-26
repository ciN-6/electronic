using Electronic.Contract;
using Electronic.Host.Logic;

namespace Electronic.Host.Tests;

/// <summary>What burns out stays burnt, with the build (ADR-0017).</summary>
public sealed class BurnOutTests
{
    private readonly RecordingMode _mode = new();
    private readonly PoweredBuild _build;

    public BurnOutTests() => _build = new(_mode);

    private LogicDriver Driver => _build.Driver;

    private void RunFor(int milliseconds)
    {
        for (var i = 0; i < milliseconds; i += 100)
            Driver.Wait(TimeSpan.FromMilliseconds(100));
    }

    [Theory]
    [InlineData("weak-lamp", "cell", "element", "weak-lamp")]
    [InlineData("ticker", "big-cell", "chip", "ticker")]
    public void What_burns_out_is_kept_in_the_build_and_said(string part, string cell, string why, string name)
    {
        _build.Fed(part, cell);
        Driver.Switch(true);
        Driver.Slice();
        Driver.Events();
        var told = _mode.Calls.Count;
        var before = Driver.Slice().Build;

        RunFor(1000);

        var after = Driver.Slice().Build;
        var burnt = after.Parts.Single(each => each.Id == 2);
        Assert.True(burnt.IsBurntOut);
        Assert.Equal(why == "chip", burnt.IsChipBurnt);
        Assert.Equal(why == "element" ? [0] : [], burnt.BurntElements);
        Assert.True(after.Version > before.Version);
        AssertBurnt(Assert.Single(Driver.Events()), 2, why, name);
        Assert.Equal(told, _mode.Calls.Count);
    }

    [Fact]
    public void A_short_circuit_burns_the_supplies()
    {
        _build.Place("cell");
        _build.Wire(1, 1, 1, 2);
        Driver.Switch(true);
        Driver.Slice();
        Driver.Events();

        RunFor(1000);

        Assert.Equal([0], Driver.Slice().Build.Parts[0].BurntSupplies);
        AssertBurnt(Assert.Single(Driver.Events()), 1, "supply", "cell");
    }

    [Fact]
    public void A_burnt_supply_leaves_the_other_one_of_its_part_working()
    {
        _build.Place("two-cells");
        _build.Place("lamp");
        _build.Wire(1, 1, 1, 2);
        _build.Wire(1, 3, 2, 1);
        _build.Wire(1, 4, 2, 2);
        Driver.Switch(true);
        RunFor(1000);
        Assert.Equal([0], Driver.Slice().Build.Parts[0].BurntSupplies);

        // A change to the build compiles it again.
        _build.Place("lamp");
        RunFor(100);
        Driver.Slice();
        RunFor(100);

        Assert.True(Driver.Slice().Run!.Elements[2][0].Brightness > 0);
    }

    [Fact]
    public void A_burnt_part_is_still_burnt_after_the_power_is_cycled()
    {
        _build.Fed("weak-lamp");
        Driver.Switch(true);
        RunFor(1000);
        Driver.Switch(false);
        Driver.Switch(true);
        Driver.Slice();
        Driver.Events();

        RunFor(1000);

        var run = Driver.Slice().Run!;
        Assert.Equal((0, 1), (run.Elements[2][0].Brightness, run.Elements[2][0].Overload));
        Assert.Empty(Driver.Events());
        Assert.Equal([0], Driver.Slice().Build.Parts[1].BurntElements);
    }

    [Fact]
    public void A_burnt_part_is_given_back_burnt_out_and_a_wire_intact()
    {
        _build.Fed("weak-lamp");
        Driver.Switch(true);
        RunFor(1000);
        _mode.Exchanges.Clear();

        Driver.Send(n => new RemoveItem(n, 3));
        Driver.Send(n => new RemoveItem(n, 4));
        Driver.Send(n => new RemoveItem(n, 2));
        Driver.Slice();

        Assert.Equal(
            [CopyCondition.Intact, CopyCondition.Intact, CopyCondition.BurntOut],
            _mode.Exchanges.Select(exchange => exchange.GivenBack.Single().Condition));
    }

    private static void AssertBurnt(LogicEvent logicEvent, int id, string why, string part)
    {
        var burnt = Assert.IsType<PartBurntOut>(logicEvent);
        Assert.Equal((id, "build.burnt." + why), (burnt.Id, burnt.Reason.Key));
        Assert.Equal($"part.{part}", burnt.Reason.Arg("part"));
    }
}
