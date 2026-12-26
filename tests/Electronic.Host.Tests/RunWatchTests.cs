using Electronic.Contract;
using Electronic.Host.Logic;

namespace Electronic.Host.Tests;

/// <summary>How a mod watches parts through its context: when it may, when the watch starts and ends, and what a throw does.</summary>
public sealed class RunWatchTests
{
    private const int Cell = 1, Lamp = 2;

    private static readonly TimeSpan LongEnoughToBurn = TimeSpan.FromMilliseconds(200);

    private sealed record Look;

    /// <summary>A mode whose calls run what a test gives it.</summary>
    private sealed class Watcher : IGameMode
    {
        public IPlaythroughContext Context { get; private set; } = null!;

        public Action PoweredOn { get; set; } = () => { };

        public Action PoweredOff { get; set; } = () => { };

        public Action Changed { get; set; } = () => { };

        public Action Exchanged { get; set; } = () => { };

        public Action Handled { get; set; } = () => { };

        public List<string> Calls { get; } = [];

        public AvailableParts Left { get; set; } = AvailableParts.NoLimit;

        /// <summary>How often the host asked what is left.</summary>
        public int Asked { get; private set; }

        public AvailableParts Available
        {
            get
            {
                Asked++;
                return Left;
            }
        }

        public void Begin(IPlaythroughContext context)
        {
            Context = context;
            context.Handle<Look>(_ =>
            {
                Handled();
                return null;
            });
        }

        public Message? Exchange(CopyExchange exchange)
        {
            Exchanged();
            return null;
        }

        public void BuildChanged() => Changed();

        public void PowerChanged(bool on)
        {
            Calls.Add($"power {on}");
            (on ? PoweredOn : PoweredOff)();
        }
    }

    private delegate void Seen(in ObservedParts parts);

    private sealed class Observer(List<string>? calls = null, string name = "watch") : IRunObserver
    {
        public Seen? OnBegin { get; set; }

        public Seen? OnObserve { get; set; }

        public Action? OnRaised { get; set; }

        public int Begins { get; private set; }

        public int Observes { get; private set; }

        public int Raises { get; private set; }

        public void Begin(in ObservedParts parts)
        {
            Begins++;
            calls?.Add($"{name} begin");
            OnBegin?.Invoke(parts);
        }

        public void Observe(in ObservedParts parts)
        {
            Observes++;
            OnObserve?.Invoke(parts);
        }

        public void Raised()
        {
            Raises++;
            calls?.Add($"{name} raised");
            OnRaised?.Invoke();
        }
    }

    private static void Raise(in ObservedParts parts) => parts.Raise();

    private static void RaiseTwice(in ObservedParts parts)
    {
        parts.Raise();
        parts.Raise();
    }

    /// <summary>A cell (1) feeding a lamp (2), the wires being 3 and 4.</summary>
    private static (PoweredBuild Bench, Watcher Mode) Lit(string lamp = "lamp")
    {
        var mode = new Watcher();
        var bench = new PoweredBuild(mode);
        bench.Fed(lamp);
        bench.Driver.Slice();
        bench.Driver.Events();
        return (bench, mode);
    }

    /// <summary>A cell (1), a switch (2), open, and a lamp (3) in series.</summary>
    private static (PoweredBuild Bench, Watcher Mode) Switched()
    {
        var mode = new Watcher();
        var bench = new PoweredBuild(mode);
        bench.Place("cell");
        bench.Place("switch");
        bench.Place("lamp");
        bench.Wire(1, 1, 2, 1);
        bench.Wire(2, 2, 3, 1);
        bench.Wire(1, 2, 3, 2);
        return (bench, mode);
    }

    private static void Ask(PoweredBuild bench)
    {
        bench.Driver.Send(n => new ModCommand(n, new Look()));
        bench.Driver.RunSlice();
    }

    [Fact]
    public void A_watch_asked_as_the_power_comes_on_begins_once_the_circuit_is_settled()
    {
        var (bench, mode) = Lit();
        var amperes = 0.0;
        var observer = new Observer(mode.Calls) { OnBegin = (in ObservedParts parts) => amperes = parts.Amperes(0, 0) };
        mode.PoweredOn = () =>
        {
            mode.Context.Watch(observer, [Lamp]);
            mode.Calls.Add("asked");
        };

        bench.Driver.Switch(true);
        bench.Driver.RunSlice();

        Assert.Equal(["power True", "asked", "watch begin"], mode.Calls);
        Assert.True(amperes > 0.005);
    }

    [Fact]
    public void Raised_is_called_once_after_the_settle_that_raised_it_however_often_it_did()
    {
        var (bench, mode) = Switched();
        var observer = new Observer { OnObserve = RaiseTwice };
        mode.PoweredOn = () => mode.Context.Watch(observer, [3]);
        bench.Driver.Switch(true);
        bench.Driver.Slice();

        bench.Set(2, 0, 1);
        bench.Driver.RunSlice();

        Assert.True(observer.Observes > 0);
        Assert.Equal(1, observer.Raises);
    }

    [Fact]
    public void Raised_is_called_after_the_slice_that_raised_it()
    {
        var (bench, mode) = Lit("weak-lamp");
        var observer = new Observer { OnObserve = Raise };
        mode.PoweredOn = () => mode.Context.Watch(observer, [Lamp]);
        bench.Driver.Switch(true);
        bench.Driver.Slice();
        Assert.Equal(0, observer.Raises);

        bench.Driver.Wait(LongEnoughToBurn);

        Assert.Equal((1, 1), (observer.Observes, observer.Raises));
    }

    [Fact]
    public void A_handler_watches_at_once_and_is_heard_after_it()
    {
        var (bench, mode) = Lit();
        var observer = new Observer { OnBegin = Raise };
        mode.Handled = () =>
        {
            mode.Context.Watch(observer, [Lamp]);
            Assert.Equal(1, observer.Begins);
        };
        bench.Driver.Switch(true);
        bench.Driver.Slice();

        Ask(bench);

        Assert.Equal((1, 1), (observer.Begins, observer.Raises));
        Assert.DoesNotContain(bench.Driver.Events(), each => each is LogicFailed or PowerCut);
    }

    [Fact]
    public void What_a_watch_started_from_Raised_raised_is_heard_before_the_build_changes()
    {
        var (bench, mode) = Lit();
        var second = new Observer(mode.Calls, "second") { OnBegin = Raise };
        var first = new Observer(mode.Calls, "first") { OnBegin = Raise };
        first.OnRaised = () => mode.Context.Watch(second, [Lamp]);
        mode.PoweredOn = () => mode.Context.Watch(first, [Lamp]);
        mode.Changed = () => mode.Calls.Add("changed");
        // Both applied in one turn, with no slice between them.
        bench.Driver.Switch(true);
        bench.Driver.Send(n => new RemoveItem(n, 4));
        bench.Driver.RunSlice();

        Assert.Equal(
            ["power True", "first begin", "first raised", "second begin", "second raised", "changed"], mode.Calls);
    }

    [Fact]
    public void A_change_of_the_build_drops_the_watches_and_those_asked_then_start_on_the_new_circuit()
    {
        var (bench, mode) = Lit();
        var before = new Observer(mode.Calls, "before") { OnObserve = Raise };
        var after = new Observer(mode.Calls, "after");
        var amperes = 1.0;
        after.OnBegin = (in ObservedParts parts) => amperes = parts.Amperes(0, 0);
        mode.PoweredOn = () => mode.Context.Watch(before, [Lamp]);
        mode.Changed = () =>
        {
            mode.Context.Watch(after, [Lamp]);
            mode.Calls.Add("changed");
        };
        bench.Driver.Switch(true);
        bench.Driver.Slice();
        mode.Calls.Clear();

        // The wire that feeds the lamp.
        bench.Driver.Send(n => new RemoveItem(n, 3));
        bench.Driver.RunSlice();

        Assert.Equal(["changed", "after begin"], mode.Calls);
        Assert.Equal(0, amperes, 6);
        Assert.Equal((0, 0), (before.Observes, before.Raises));
    }

    [Fact]
    public void Operating_a_control_keeps_the_watch()
    {
        var (bench, mode) = Switched();
        var observer = new Observer();
        mode.PoweredOn = () => mode.Context.Watch(observer, [3]);
        bench.Driver.Switch(true);
        bench.Driver.Slice();

        bench.Set(2, 0, 1);
        bench.Set(2, 0, 0);
        bench.Driver.RunSlice();

        Assert.Equal((1, 2), (observer.Begins, observer.Observes));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_watch_dropped_by_its_mod_is_not_called_again(bool beforeItBegins)
    {
        var (bench, mode) = Switched();
        var observer = new Observer { OnObserve = Raise };
        IRunWatch? watch = null;
        mode.PoweredOn = () =>
        {
            watch = mode.Context.Watch(observer, [3]);
            if (beforeItBegins)
                watch.Drop();
        };
        bench.Driver.Switch(true);
        bench.Driver.Slice();
        watch!.Drop();

        bench.Set(2, 0, 1);
        bench.Driver.RunSlice();

        Assert.Equal((beforeItBegins ? 0 : 1, 0, 0), (observer.Begins, observer.Observes, observer.Raises));
    }

    [Fact]
    public void Switching_off_drops_the_watches()
    {
        var (bench, mode) = Switched();
        var observer = new Observer();
        mode.PoweredOn = () => mode.Context.Watch(observer, [3]);
        bench.Driver.Switch(true);
        bench.Driver.Slice();
        mode.PoweredOn = () => { };

        bench.Driver.Switch(false);
        bench.Driver.Switch(true);
        bench.Set(2, 0, 1);
        bench.Driver.RunSlice();

        Assert.Equal((1, 0), (observer.Begins, observer.Observes));
    }

    [Theory]
    [InlineData("playthrough start")]
    [InlineData("power off")]
    [InlineData("leaving")]
    [InlineData("build changed, power off")]
    [InlineData("exchange, power on")]
    [InlineData("handler, power off")]
    [InlineData("between calls")]
    public void A_watch_cannot_be_asked_at_any_other_time(string when)
    {
        var (bench, mode) = Lit();
        var asked = 0;
        void Refused()
        {
            Assert.Throws<InvalidOperationException>(() => mode.Context.Watch(new Observer(), [Lamp]));
            asked++;
        }

        switch (when)
        {
            case "playthrough start":
                Refused();
                break;
            case "power off":
                mode.PoweredOff = Refused;
                bench.Driver.Switch(true);
                bench.Driver.Switch(false);
                break;
            case "leaving":
                mode.PoweredOff = Refused;
                bench.Driver.Switch(true);
                bench.Driver.Send(n => new Leave(n, Save: false));
                break;
            case "build changed, power off":
                mode.Changed = Refused;
                bench.Place("lamp");
                break;
            case "exchange, power on":
                mode.Exchanged = Refused;
                bench.Driver.Switch(true);
                bench.Place("lamp");
                break;
            case "handler, power off":
                mode.Handled = Refused;
                Ask(bench);
                break;
            default:
                bench.Driver.Switch(true);
                bench.Driver.Slice();
                Refused();
                break;
        }

        bench.Driver.RunSlice();
        Assert.Equal(1, asked);
    }

    [Theory]
    [InlineData(99)]
    // A wire.
    [InlineData(3)]
    // A board, which has no pin.
    [InlineData(5)]
    public void Only_a_part_of_the_running_circuit_can_be_watched(int id)
    {
        var (bench, mode) = Lit();
        bench.Place("board");
        var observer = new Observer();
        var asked = false;
        mode.PoweredOn = () =>
        {
            Assert.Throws<ArgumentException>(() => mode.Context.Watch(observer, [Cell, id]));
            asked = true;
        };

        bench.Driver.Switch(true);
        bench.Driver.RunSlice();

        Assert.True(asked);
        Assert.Equal(0, observer.Begins);
        Assert.DoesNotContain(bench.Driver.Events(), each => each is LogicFailed or PowerCut);
    }

    [Theory]
    [InlineData(nameof(IRunObserver.Begin))]
    [InlineData(nameof(IRunObserver.Observe))]
    [InlineData(nameof(IRunObserver.Raised))]
    public void An_observer_that_throws_switches_the_workbench_off_with_the_build_intact(string where)
    {
        var (bench, mode) = Lit("weak-lamp");
        static void Throw() => throw new InvalidOperationException("boom");
        var observer = new Observer { OnObserve = Raise };
        if (where == nameof(IRunObserver.Begin))
            observer.OnBegin = (in ObservedParts _) => Throw();
        if (where == nameof(IRunObserver.Observe))
            observer.OnObserve = (in ObservedParts _) => Throw();
        if (where == nameof(IRunObserver.Raised))
            observer.OnRaised = Throw;
        mode.PoweredOn = () => mode.Context.Watch(observer, [Lamp]);

        bench.Driver.Switch(true);
        var parts = bench.Driver.Slice().Build.Parts.Select(part => part.Id);
        bench.Driver.Wait(LongEnoughToBurn);

        var snapshot = bench.Driver.Slice();
        Assert.Null(snapshot.Run);
        Assert.Equal(parts, snapshot.Build.Parts.Select(part => part.Id));
        Assert.Equal(["power True", "power False"], mode.Calls);
        var events = bench.Driver.Events();
        Assert.DoesNotContain(events, each => each is LogicFailed);
        var reason = Assert.Single(events.OfType<PowerCut>()).Reason;
        Assert.Equal("logic.observer-failed", reason.Key);
        Assert.Equal(
            ["host", nameof(InvalidOperationException), "boom"],
            new[] { "mod", "type", "message" }.Select(reason.Arg));

        mode.PoweredOn = () => { };
        bench.Driver.Switch(true);
        Assert.NotNull(bench.Driver.Slice().Run);
    }

    [Fact]
    public void The_message_names_the_mod_whose_watch_threw()
    {
        var mode = new Watcher();
        var bench = new PoweredBuild();
        var playthrough = new Playthrough(bench.Playthrough.Parts, mode, modeMod: "rules");
        var driver = new LogicDriver(playthrough);
        driver.Send(n => new PlacePart(n, TestParts.Copy("lamp"), new(0, 0), []));
        mode.PoweredOn = () => mode.Context.Watch(
            new Observer { OnBegin = (in ObservedParts _) => throw new InvalidOperationException("boom") }, [1]);

        driver.Switch(true);
        driver.RunSlice();

        Assert.Equal("rules", Assert.Single(driver.Events().OfType<PowerCut>()).Reason.Arg("mod"));
    }

    private static AvailableParts OneLamp => AvailableParts.Counted(
        new Dictionary<PartCopy, int> { [TestParts.Copy("lamp")] = 1 });

    [Fact]
    public void What_is_left_is_asked_again_after_a_Raised()
    {
        var (bench, mode) = Lit();
        var left = OneLamp;
        var observer = new Observer { OnBegin = Raise, OnRaised = () => mode.Left = left };
        mode.PoweredOn = () => mode.Context.Watch(observer, [Lamp]);

        bench.Driver.Switch(true);

        Assert.Same(left, bench.Driver.Slice().Available);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void What_is_left_is_asked_again_once_the_mode_is_told_of_the_power(bool on)
    {
        var (bench, mode) = Lit();
        var left = OneLamp;
        if (on)
        {
            mode.PoweredOn = () => mode.Left = left;
        }
        else
        {
            mode.PoweredOff = () => mode.Left = left;
            bench.Driver.Switch(true);
        }

        bench.Driver.Switch(on);

        Assert.Same(left, bench.Driver.Slice().Available);
    }

    [Fact]
    public void What_is_left_is_not_asked_for_in_a_slice_that_raised_nothing()
    {
        var (bench, mode) = Lit("weak-lamp");
        var observer = new Observer();
        mode.PoweredOn = () => mode.Context.Watch(observer, [Lamp]);
        bench.Driver.Switch(true);
        bench.Driver.Slice();
        var asked = mode.Asked;

        bench.Driver.Wait(LongEnoughToBurn);

        Assert.True(observer.Observes > 0);
        Assert.Equal(asked, mode.Asked);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_throw_in_the_code_of_another_mod_than_the_one_that_watches_names_that_mod(bool wrapped)
    {
        using var mods = new TestMods();
        var path = mods.Compile("judge", "Judge", """
            namespace Judge
            {
                public static class Thrower
                {
                    public static void Throw() => throw new InvalidOperationException("boom");
                    public static void Wrap()
                    {
                        try { Throw(); }
                        catch (Exception error) { throw new ArgumentException("wrapped", error); }
                    }
                }
            }
            """);
        var thrower = new System.Runtime.Loader.AssemblyLoadContext("mod:judge").LoadFromAssemblyPath(path)
            .GetType("Judge.Thrower")!.GetMethod(wrapped ? "Wrap" : "Throw")!.CreateDelegate<Action>();
        var mode = new Watcher();
        var driver = new LogicDriver(new Playthrough(new PoweredBuild().Playthrough.Parts, mode, modeMod: "rules"));
        driver.Send(n => new PlacePart(n, TestParts.Copy("lamp"), new(0, 0), []));
        mode.PoweredOn = () => mode.Context.Watch(new Observer { OnBegin = (in ObservedParts _) => thrower() }, [1]);

        driver.Switch(true);
        driver.RunSlice();

        Assert.Equal("judge", Assert.Single(driver.Events().OfType<PowerCut>()).Reason.Arg("mod"));
    }

    [Fact]
    public void A_mode_that_lets_a_refused_watch_out_fails_as_any_mode_that_throws()
    {
        var (bench, mode) = Lit();
        mode.PoweredOn = () => mode.Context.Watch(new Observer(), [99]);

        bench.Driver.Switch(true);
        bench.Driver.RunSlice();

        Assert.Single(bench.Driver.Events().OfType<LogicFailed>());
    }
}
