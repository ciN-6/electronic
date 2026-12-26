using Electronic.Contract;
using Electronic.Host.Logic;

namespace Electronic.Host.Tests;

/// <summary>A part that fails cuts the power, and only that: the playthrough goes on.</summary>
public sealed class PartFaultTests : IDisposable
{
    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    [Theory]
    [InlineData(nameof(IPart.CreateChip), "no chip")]
    [InlineData("Declare", "no pins")]
    [InlineData("Wake", "broken")]
    public void A_part_that_throws_cuts_the_power_and_it_can_be_switched_on_again(string where, string said)
    {
        var mode = new RecordingMode();
        var bench = new PoweredBuild(mode);
        bench.Fed("ticker");
        bench.Code.Throws = where;

        bench.Driver.Switch(true);
        var snapshot = bench.Driver.Slice();

        Assert.Null(snapshot.Run);
        Assert.Equal([true, false], mode.Power);
        var reason = Assert.Single(bench.Driver.Events().OfType<PowerCut>()).Reason;
        Assert.Equal("logic.part-failed", reason.Key);
        Assert.Equal(
            ["chips", "part.ticker", nameof(InvalidOperationException), said],
            new[] { "mod", "part", "type", "message" }.Select(reason.Arg));

        bench.Code.Throws = null;
        var made = bench.Chips.Count;
        bench.Driver.Switch(true);

        Assert.NotNull(bench.Driver.Slice().Run);
        Assert.Equal(made + 1, bench.Chips.Count);
        Assert.DoesNotContain(bench.Driver.Events(), each => each is PowerCut or LogicFailed);
    }

    [Fact]
    public void A_chip_that_throws_while_running_cuts_the_power_with_the_build_intact()
    {
        var bench = new PoweredBuild();
        bench.Fed("ticker");
        bench.Driver.Switch(true);
        var before = bench.Driver.Slice().Build;
        bench.Code.Throws = "Wake";

        bench.Driver.Wait(TimeSpan.FromMilliseconds(8));

        var snapshot = bench.Driver.Slice();
        Assert.Null(snapshot.Run);
        Assert.Same(before, snapshot.Build);
        Assert.Single(bench.Driver.Events().OfType<PowerCut>());
    }

    [Fact]
    public void A_part_placed_while_running_that_throws_cuts_the_power_after_it_is_placed()
    {
        var bench = new PoweredBuild();
        bench.Driver.Switch(true);
        bench.Code.Throws = nameof(IPart.CreateChip);

        bench.Place("ticker");
        var snapshot = bench.Driver.Slice();

        Assert.Null(snapshot.Run);
        Assert.Single(snapshot.Build.Parts);
        Assert.Collection(
            bench.Driver.Events(),
            each => Assert.IsType<CommandDone>(each),
            each => Assert.IsType<CommandDone>(each),
            each => Assert.IsType<PowerCut>(each));
    }

    [Theory]
    [InlineData("no-power", false)]
    [InlineData("ticker", true)]
    public void A_chip_that_cannot_run_is_the_fault_of_its_part(string part, bool twice)
    {
        var bench = new PoweredBuild(tickerMod: null);
        bench.Code.GivesTheSame = twice;
        bench.Place(part);
        if (twice)
            bench.Place(part);

        bench.Driver.Switch(true);
        bench.Driver.Slice();

        var reason = Assert.Single(bench.Driver.Events().OfType<PowerCut>()).Reason;
        Assert.Equal("logic.part-failed-unknown", reason.Key);
        Assert.Equal($"part.{part}", reason.Arg("part"));
    }

    [Fact]
    public void A_mode_that_throws_when_the_power_changes_ends_the_logic()
    {
        var mode = new RecordingMode { ThrowsOnPower = true };
        var bench = new PoweredBuild(mode);

        bench.Driver.Switch(true);

        Assert.Null(bench.Driver.Slice().Run);
        Assert.Equal("logic.failed", Assert.IsType<LogicFailed>(Assert.Single(bench.Driver.Events())).Reason.Key);
    }

    [Fact]
    public void A_playthrough_knows_the_mod_that_gave_the_class_of_each_part()
    {
        _mods.Mod("alpha", TestMods.Code("alpha"));
        _mods.CompileClass("alpha", "alpha", members: "public sealed class Lamp : IPart { public void Draw(IPainter p) { } }");
        _mods.Write("alpha", "parts/lamp.json", """{ "package": { "kind": "wire" }, "price": 1, "class": "Test.Mod+Lamp" }""");
        _mods.Write("alpha", "parts/bare.json", """{ "package": { "kind": "wire" }, "price": 1 }""");
        _mods.Mod("bravo");
        _mods.Write("bravo", "parts/lamp.json", """{ "price": 2 }""");

        var playthrough = Playthrough.From(_mods.Load(new HostRegistration()));

        Assert.Equal(("alpha", "alpha"), (playthrough.PartMods["lamp"], playthrough.PartMods["bare"]));
    }
}
