using Electronic.Contract;
using Electronic.Host.Logic;
using static Electronic.Host.Tests.TestParts;

namespace Electronic.Host.Tests;

/// <summary>What the host asks of a game mode, and what it tells it (ADR-0026).</summary>
public sealed class GameModeTests : IDisposable
{
    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    [Fact]
    public void The_mode_is_asked_last_and_once_then_told()
    {
        var mode = new CountingMode(10);
        var driver = new LogicDriver(mode);

        driver.Send(n => Place(n, "board"));
        driver.Send(n => new MovePart(n, 1, new(100, 0), []));
        driver.Send(n => new RemoveItem(n, 1));
        driver.Slice();

        Assert.Equal(["exchange", "changed", "changed", "exchange", "changed"], mode.Calls);
        Assert.Equal([Copy("board")], mode.Exchanges[0].Taken);
        Assert.Empty(mode.Exchanges[0].GivenBack);
        Assert.Empty(mode.Exchanges[1].Taken);
        Assert.Equal([new ReturnedCopy(Copy("board"), CopyCondition.Intact)], mode.Exchanges[1].GivenBack);
    }

    [Fact]
    public void A_refused_exchange_changes_nothing()
    {
        var driver = new LogicDriver(new CountingMode(1));
        driver.Send(n => Place(n, "board"));
        var before = driver.Slice();
        driver.Events();

        var number = driver.Send(n => Place(n, "board", new(2000, 0)));
        var after = driver.Slice();

        Assert.Equal(new CommandRefused(number, CountingMode.NoneLeft), Assert.Single(driver.Events()));
        Assert.Same(before.Build, after.Build);
        Assert.Equal(0, after.Available.Left(Copy("board")));
        Assert.Equal(1, after.Available.Left(Copy("led")));

        driver.Send(n => new RemoveItem(n, 1));
        Assert.Equal(1, driver.Slice().Available.Left(Copy("board")));
    }

    [Fact]
    public void The_same_commands_make_the_same_build_in_the_test_mode_and_in_the_default_one()
    {
        var counted = new LogicDriver(new CountingMode(10));
        var free = new LogicDriver();
        counted.PlaceCircuit();
        free.PlaceCircuit();

        var (a, b) = (counted.Slice(), free.Slice());

        Assert.Equal(counted.Events(), free.Events());
        Assert.Equal(a.Build.Wires, b.Build.Wires);
        Assert.Equal(a.Build.Parts.Select(part => (part.Id, part.PartId)), b.Build.Parts.Select(part => (part.Id, part.PartId)));
        Assert.True(a.Available.HasLimit);
        Assert.False(b.Available.HasLimit);
    }

    [Theory]
    [InlineData(nameof(IGameMode.Exchange))]
    [InlineData(nameof(IGameMode.BuildChanged))]
    [InlineData(nameof(IGameMode.Available))]
    public void A_mode_that_throws_ends_the_logic_with_the_build_as_it_was(string where)
    {
        var mode = new ThrowingMode();
        var driver = new LogicDriver(mode);
        var before = driver.Slice().Build;
        mode.Throws = where;

        driver.Send(n => Place(n, "board"));
        driver.Send(n => Place(n, "board"));
        var after = driver.Slice();

        var failed = Assert.IsType<LogicFailed>(Assert.Single(driver.Events()));
        Assert.Equal(
            new Message("logic.failed", MessageArgument.Raw("type", "InvalidOperationException"), MessageArgument.Raw("message", "boom")),
            failed.Reason);
        Assert.Same(before, after.Build);
    }

    [Fact]
    public void A_mode_that_throws_is_said_to_be_of_the_mod_that_gave_its_class()
    {
        _mods.Mod("alpha", TestMods.Code("alpha"));
        _mods.Compile("alpha", "alpha", """
            namespace Test
            {
                public sealed class Mod : IModClass { public void Register(IModRegistry registry) { } }
                public sealed class Bad : IGameMode
                {
                    public AvailableParts Available => AvailableParts.NoLimit;
                    public Message? Exchange(CopyExchange exchange) => throw new InvalidOperationException("boom");
                    public void BuildChanged() { }
                    public void PowerChanged(bool on) { }
                }
            }
            """);
        _mods.Write("alpha", "modes/bad.json", """{ "class": "Test.Bad" }""");
        _mods.Write("alpha", "parts/board.json", """{ "package": { "kind": "board" }, "price": 1 }""");
        // It changes the mode's data, not its class.
        _mods.Mod("bravo", TestMods.After("alpha"));
        _mods.Write("bravo", "modes/bad.json", "{ }");
        var driver = new LogicDriver(Playthrough.From(_mods.Load(new HostRegistration())));

        driver.Send(n => Place(n, "board"));
        driver.Slice();

        Assert.Equal(
            new Message(
                "logic.mode-failed", MessageArgument.Raw("mod", "alpha"),
                MessageArgument.Raw("type", "InvalidOperationException"), MessageArgument.Raw("message", "boom")),
            Assert.IsType<LogicFailed>(Assert.Single(driver.Events())).Reason);
    }

    [Fact]
    public void A_playthrough_is_ruled_by_the_default_mode_when_no_mod_brings_one()
    {
        var playthrough = Playthrough.From(_mods.Load(new HostRegistration()));

        Assert.IsType<DefaultMode>(playthrough.Mode);
        Assert.Empty(playthrough.Parts);
    }

    [Fact]
    public void A_mode_given_by_a_data_file_rules_the_playthrough_the_first_in_load_order_if_several()
    {
        ModeMod("alpha");
        ModeMod("bravo");
        _mods.Write("alpha", "parts/wire.json", """{ "package": { "kind": "wire" }, "price": 1 }""");

        var playthrough = Playthrough.From(_mods.Load(new HostRegistration()));
        var driver = new LogicDriver(playthrough);
        driver.Send(n => Wire(n, Hole(1, "a1"), Hole(1, "a2")));

        Assert.Equal("wire", Assert.Single(playthrough.Parts).Id);
        Assert.Equal("alpha", playthrough.Mode.GetType().Assembly.GetName().Name);
        Assert.False(driver.Slice().Available.HasLimit);
    }

    /// <summary>A mod whose class registers nothing: its game mode comes from <c>modes/</c>.</summary>
    private void ModeMod(string id)
    {
        _mods.Mod(id, TestMods.Code(id));
        _mods.Compile(id, id, """
            namespace Test
            {
                public sealed class Mod : IModClass { public void Register(IModRegistry registry) { } }
                public sealed class Free : IGameMode
                {
                    public AvailableParts Available => AvailableParts.NoLimit;
                    public Message? Exchange(CopyExchange exchange) => null;
                    public void BuildChanged() { }
                    public void PowerChanged(bool on) { }
                }
            }
            """);
        _mods.Write(id, $"modes/{id}.json", """{ "class": "Test.Free" }""");
    }

    private sealed class ThrowingMode : IGameMode
    {
        public string? Throws { get; set; }

        public AvailableParts Available => Try(nameof(IGameMode.Available), AvailableParts.NoLimit);

        public Message? Exchange(CopyExchange exchange) => Try<Message?>(nameof(IGameMode.Exchange), null);

        public void BuildChanged() => Try(nameof(IGameMode.BuildChanged), 0);

        public void PowerChanged(bool on)
        {
        }

        private T Try<T>(string member, T answer) => Throws == member ? throw new InvalidOperationException("boom") : answer;
    }
}
