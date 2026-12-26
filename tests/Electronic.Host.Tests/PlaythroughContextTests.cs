using Electronic.Contract;
using Electronic.Host.Builds;
using Electronic.Host.Logic;
using static Electronic.Host.Tests.TestParts;

namespace Electronic.Host.Tests;

/// <summary>How a mod takes part in a playthrough: commands, published states, the build it reads.</summary>
public sealed class PlaythroughContextTests
{
    private sealed record Add(int Amount);

    private sealed record Unknown;

    private sealed record Total(int Value);

    private sealed class Counter : IGameMode
    {
        public IPlaythroughContext Context { get; private set; } = null!;

        public bool Greets { get; set; }

        public int Begun { get; private set; }

        public int Total { get; private set; }

        public int Stock { get; private set; }

        public List<BuildSummary> Seen { get; } = [];

        public List<string> Calls { get; } = [];

        public AvailableParts Available => AvailableParts.Counted([new(Copy("board"), Stock)]);

        public void Begin(IPlaythroughContext context)
        {
            Begun++;
            Context = context;
            context.Publish(new Total(0));
            context.Publish<Unknown>(null);
            context.Handle<Add>(Handle);
            if (Greets)
                context.Announce(new("test.begun"));
        }

        private Message? Handle(Add add)
        {
            if (add.Amount == 0)
                return new("test.nothing");
            if (add.Amount < 0)
                throw new InvalidOperationException("negative");
            if (add.Amount == 99)
                Context.Handle<string>(_ => null);
            if (add.Amount == 98)
                Context.Publish("late");
            if (add.Amount == 7)
                Context.Announce(new("test.seven"));
            Total += add.Amount;
            Stock += add.Amount;
            Context.Publish(new Total(Total));
            return null;
        }

        public Message? Exchange(CopyExchange exchange) => null;

        public void BuildChanged()
        {
            Calls.Add("changed");
            Seen.Add(Context.Build);
        }

        public void PowerChanged(bool on)
        {
        }
    }

    private readonly Counter _mode = new();
    private readonly LogicDriver _driver;

    public PlaythroughContextTests() => _driver = new(_mode);

    [Fact]
    public void What_a_mod_announces_reaches_the_view_said_as_it_starts_or_later()
    {
        var driver = new LogicDriver(new Counter { Greets = true });
        driver.Slice();
        Assert.Equal([new Announced(new("test.begun"))], driver.Events().OfType<Announced>());
        _driver.Slice();

        _driver.Send(n => new ModCommand(n, new Add(7)));
        _driver.Slice();

        Assert.Equal([new Announced(new("test.seven"))], _driver.Events().OfType<Announced>());
    }

    [Fact]
    public void A_mode_begins_once_before_the_logic()
    {
        _driver.Slice();
        _driver.Slice();

        Assert.Equal(1, _mode.Begun);
        Assert.Same(_mode, _mode.Context.Mode);
        Assert.Empty(_mode.Context.Items(HostPoints.Parts));
    }

    [Fact]
    public void A_command_reaches_its_handler_and_the_snapshot_has_the_state()
    {
        var before = _driver.Slice();
        var number = _driver.Send(n => new ModCommand(n, new Add(2)));
        var after = _driver.Slice();

        Assert.Equal(new CommandDone(number, null), Assert.Single(_driver.Events()));
        Assert.Equal(new Total(2), after.States.Find<Total>());
        Assert.True(after.States.VersionOf<Total>() > before.States.VersionOf<Total>());
        Assert.Equal(new Total(0), before.States.Find<Total>());
        // What the mode has left is asked again.
        Assert.Equal(2, after.Available.Left(Copy("board")));
    }

    [Fact]
    public void The_states_are_the_same_instance_while_nothing_is_published()
    {
        var first = _driver.Slice();
        _driver.Send(n => Place(n, "board"));
        var second = _driver.Slice();

        Assert.Same(first.States, second.States);
        Assert.Null(second.States.Find<Unknown>());
        Assert.Null(second.States.Find<string>());
        Assert.Equal(0, second.States.VersionOf<string>());
        Assert.Equal(0, second.States.VersionOf<Unknown>());
    }

    [Fact]
    public void A_refused_command_changes_nothing()
    {
        var number = _driver.Send(n => new ModCommand(n, new Add(0)));
        _driver.RunSlice();

        Assert.Equal(new CommandRefused(number, new("test.nothing")), Assert.Single(_driver.Events()));
    }

    [Fact]
    public void A_command_nobody_handles_is_refused()
    {
        var number = _driver.Send(n => new ModCommand(n, new Unknown()));
        _driver.RunSlice();

        var refused = Assert.IsType<CommandRefused>(Assert.Single(_driver.Events()));
        Assert.Equal((number, "command.no-handler", "Unknown"), (refused.Number, refused.Reason.Key, refused.Reason.Arg("type")));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(99)]
    [InlineData(98)]
    public void A_handler_that_throws_closes_the_playthrough(int amount)
    {
        _driver.Send(n => new ModCommand(n, new Add(amount)));
        _driver.Send(n => Place(n, "board"));
        _driver.RunSlice();

        var failed = Assert.IsType<LogicFailed>(Assert.Single(_driver.Events()));
        Assert.Equal("logic.failed", failed.Reason.Key);
    }

    [Fact]
    public void The_build_is_read_with_wires_and_without_being_remade_by_controls()
    {
        var powered = new PoweredBuild(_mode);
        var driver = powered.Driver;
        powered.Place("switch");
        powered.Place("cell");
        powered.Wire(1, 1, 2, 1);
        var built = driver.Slice().Summary;

        Assert.Equal(
            [
                new(1, Copy("switch"), CopyCondition.Intact), new(2, Copy("cell"), CopyCondition.Intact),
                new(3, Copy("wire"), CopyCondition.Intact),
            ],
            built.Parts);
        // The mode already sees the new build while it is told.
        Assert.Same(built, _mode.Seen[^1]);
        Assert.Same(built, _mode.Context.Build);
        var changes = _mode.Calls.Count;

        powered.Set(1, 0, 1);
        var after = driver.Slice();

        Assert.Equal(1, after.Build.Parts[0].Controls[0]);
        Assert.Same(built, after.Summary);
        Assert.Equal(changes, _mode.Calls.Count);

        driver.Send(n => new RemoveItem(n, 3));
        var removed = driver.Slice().Summary;
        Assert.Equal([1, 2], removed.Parts.Select(part => part.Id));
        Assert.True(removed.Version > built.Version);
    }

    [Fact]
    public void A_burnt_part_is_told_as_such_in_the_build()
    {
        var powered = new PoweredBuild(_mode);
        powered.Fed("weak-lamp");
        powered.Driver.Switch(true);
        powered.Driver.RunSlice();
        for (var i = 0; i < 10; i++)
            powered.Driver.Wait(TimeSpan.FromMilliseconds(100));

        var summary = powered.Driver.Slice().Summary;

        Assert.Equal(CopyCondition.BurntOut, summary.Parts.Single(part => part.Id == 2).Condition);
    }

    [Fact]
    public void A_snapshot_gives_what_a_panel_reads()
    {
        _driver.Send(n => new ModCommand(n, new Add(1)));
        _driver.Send(n => Place(n, "board"));
        var off = _driver.Slice().ToState();
        _driver.Switch(true);
        var on = _driver.Slice().ToState();

        Assert.False(off.IsPowered);
        Assert.True(on.IsPowered);
        Assert.Equal(new Total(1), on.Find<Total>());
        Assert.True(on.VersionOf<Total>() > 0);
        Assert.Equal(1, on.Available.Left(Copy("board")));
        Assert.Equal([1], on.Build.Parts.Select(part => part.Id));
    }
}
