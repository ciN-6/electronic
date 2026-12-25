namespace Electronic.Simulation.Tests;

/// <summary>An LED burns out from too much current: when, and what is left after (ADR-0028). V1's scenarios.</summary>
public sealed class BurnOutTests
{
    private const long Millisecond = 1_000_000, Second = 1_000 * Millisecond;

    private static void AssertBurnsAt(SimulationEngine engine, int led, double seconds)
    {
        var at = (long)Math.Ceiling(seconds * Second - 0.01);
        engine.Advance(at - 1 - engine.Now);
        Assert.False(engine.IsElementBurnt(led, 0));
        Assert.True(engine.Overload(led, 0) is > 0.999 and < 1);
        engine.Advance(1);
        Assert.True(engine.IsElementBurnt(led, 0));
        Assert.Equal(1, engine.Overload(led, 0));
        Assert.Equal(new SimulationReport(SimulationReportKind.ElementBurnOut, led, 0, at), engine.Reports[^1]);
    }

    [Fact]
    public void An_LED_straight_on_an_output_of_50_ohms_burns_out_after_one_second_and_a_half_lit()
    {
        var rig = new Rig();
        var net = rig.Net();
        rig.Drive(new Driver(1), net);
        var led = rig.Led(net, rig.Gnd);
        var engine = rig.Load();
        engine.Advance(1);
        Assert.Equal(0.050, engine.Current(led, 0), 1e-9);

        AssertBurnsAt(engine, led, 1.5 + 1e-9);
    }

    [Fact]
    public void An_LED_between_the_rails_burns_out_after_a_ninth_of_a_second_and_goes_dark()
    {
        var rig = new Rig();
        var led = rig.Led(rig.Vcc, rig.Gnd);
        var engine = rig.Load();
        Assert.Equal(0.3, engine.Current(led, 0), 1e-9);
        Assert.Equal(1, engine.Brightness(led, 0));

        AssertBurnsAt(engine, led, 1 / 9.0);

        Assert.Equal((0, 0), (engine.Current(led, 0), engine.Brightness(led, 0)));
        engine.Advance(Second);
        Assert.Equal(Math.Ceiling(Second / 9.0), engine.BrightnessSum(led, 0), 1.0);
        Assert.Single(engine.Reports.ToArray());
    }

    [Fact]
    public void An_LED_behind_220_ohms_never_burns()
    {
        var rig = new Rig();
        var net = rig.Net();
        rig.Drive(new Driver(1), net);
        var anode = rig.Net();
        rig.Resistor(220, net, anode);
        var led = rig.Led(anode, rig.Gnd);
        var engine = rig.Load();

        engine.Advance(3600 * Second);

        Assert.Empty(engine.Reports.ToArray());
        Assert.False(engine.IsElementBurnt(led, 0));
        Assert.Equal(0, engine.Overload(led, 0));
        Assert.True(engine.Current(led, 0) > 0.01);
    }

    [Fact]
    public void An_LED_that_blinks_burns_out_after_the_same_time_lit_and_is_as_bright_as_its_time_lit()
    {
        var rig = new Rig();
        var net = rig.Net();
        rig.Drive(new Clock(110 * Millisecond), net);
        var led = rig.Led(net, rig.Gnd);
        var engine = rig.Load();
        engine.Advance(250 * Millisecond);
        var dark = engine.Overload(led, 0);
        Assert.Equal(0.11 / 1.5, dark, 1e-6);
        engine.Advance(40 * Millisecond);
        Assert.Equal(dark, engine.Overload(led, 0));
        Assert.Equal(0.11 * Second, engine.BrightnessSum(led, 0), 1.0);

        // Lit from 110 ms + 1 ns, 110 ms in every 220: 70 ms into the fourteenth time it reaches 1.5 s.
        AssertBurnsAt(engine, led, 3.04 + 1e-9);
    }

    [Fact]
    public void It_burns_at_the_same_nanosecond_however_time_is_cut()
    {
        static (long, ulong) Run(long step)
        {
            var rig = new Rig();
            var net = rig.Net();
            rig.Drive(new Clock(7_777_777), net);
            rig.Led(net, rig.Gnd);
            var engine = rig.Load();
            while (engine.Now < 4 * Second)
                engine.Advance(step);
            return (Assert.Single(engine.Reports.ToArray()).Time, engine.StateFingerprint());
        }

        var once = Run(4 * Second);

        Assert.Equal(once, Run(4 * Millisecond));
        Assert.Equal(once, Run(Second));
    }

    [Fact]
    public void Two_LEDs_side_by_side_burn_at_the_same_instant_and_are_each_reported()
    {
        var rig = new Rig();
        var first = rig.Led(rig.Vcc, rig.Gnd);
        var second = rig.Led(rig.Vcc, rig.Gnd);
        var engine = rig.Load();

        engine.Advance(Second);

        var reports = engine.Reports.ToArray();
        Assert.Equal([first, second], reports.Select(report => report.PartId));
        Assert.Equal(reports[0].Time, reports[1].Time);
    }

    [Fact]
    public void A_burnt_LED_is_open_and_the_net_behind_its_resistor_follows()
    {
        var rig = new Rig();
        var anode = rig.Net();
        rig.Resistor(40, rig.Vcc, anode); // 60 mA, and 2.6 V on the anode
        var led = rig.Led(anode, rig.Gnd);
        var probe = rig.Probe(anode);
        var engine = rig.Load();
        Assert.Equal(Level.Undefined, engine.Read(anode).Level);

        engine.Advance(Second);

        Assert.True(engine.IsElementBurnt(led, 0));
        Assert.Equal(5, engine.Read(anode).Volts, 1e-8);
        Assert.Equal(1, probe.Last);
    }

    [Fact]
    public void An_LED_that_comes_in_burnt_is_open_and_never_burns_again()
    {
        var rig = new Rig();
        var led = rig.Led(rig.Vcc, rig.Gnd);
        rig.With(led, part => part with { BurntElements = [0] });
        var engine = rig.Load();

        engine.Advance(10 * Second);

        Assert.Empty(engine.Reports.ToArray());
        Assert.True(engine.IsElementBurnt(led, 0));
        Assert.Equal((0, 1), (engine.Current(led, 0), engine.Overload(led, 0)));
    }

    [Fact]
    public void The_next_burn_out_is_looked_for_again_only_when_one_has_moved()
    {
        var rig = new Rig();
        var (lit, blinking, anode) = (rig.Net(), rig.Net(), rig.Net());
        rig.Drive(new Driver(1), lit);
        var led = rig.Led(lit, rig.Gnd);
        rig.Drive(new Clock(1000), blinking);
        rig.Resistor(220, blinking, anode);
        rig.Led(anode, rig.Gnd);
        var engine = rig.Load();
        engine.Advance(10_000);
        var looked = engine.BurnScans;

        engine.Advance(Millisecond);
        Assert.Equal(looked, engine.BurnScans);

        AssertBurnsAt(engine, led, 1.5 + 1e-9);
        Assert.Equal(looked + 1, engine.BurnScans);
    }
}
