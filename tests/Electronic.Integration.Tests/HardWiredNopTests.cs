using Electronic.Host.Logic;

namespace Electronic.Integration.Tests;

/// <summary>The W65C02S reading <c>NOP</c>, with the real <c>core</c> and <c>sandbox</c>, placed by commands.</summary>
/// <remarks>After HardWiredNopTests.cs, ClockTests.cs and ResetTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class HardWiredNopTests
{
    private const int Frequency = 0, StepMode = 1, Step = 2, Press = 0;
    private const int TenHertz = 3;

    [Fact]
    public void Three_LEDs_count_from_0_to_7_and_start_again_twice_over()
    {
        var run = new NopRun(NopBuild.ClockModule);
        run.Set("clock", Frequency, TenHertz);
        run.Switch(on: true);

        // An address lasts two cycles, so 200 ms: two laps after the first 0, with some left.
        var shown = new List<int>();
        for (var look = 0; look < 270; look++)
        {
            run.Advance(TimeSpan.FromMilliseconds(20));
            var count = run.Count();
            if (shown.Count == 0 || shown[^1] != count)
                shown.Add(count);
        }

        int[] lap = [0, 1, 2, 3, 4, 5, 6, 7];
        Assert.Equal([.. lap, .. lap, 0], shown.SkipWhile(count => count != 0).Take(17));
        Assert.DoesNotContain(run.Events(), each => each is not CommandDone);
    }

    [Fact]
    public void In_step_mode_two_presses_of_the_step_button_count_one()
    {
        var run = new NopRun(NopBuild.ClockModule);
        run.Set("clock", StepMode, 1);
        run.Switch(on: true);
        run.Advance(TimeSpan.FromMilliseconds(100));
        Press();
        var before = Look();
        for (var pair = 1; pair <= 3; pair++)
        {
            Press();
            Press();
            Assert.Equal((before + pair) & 7, Look());
        }

        void Press()
        {
            run.Set("clock", Step, 1);
            run.Advance(TimeSpan.FromMilliseconds(40));
            run.Set("clock", Step, 0);
            run.Advance(TimeSpan.FromMilliseconds(40));
        }

        int Look()
        {
            run.Look();
            run.Advance(TimeSpan.FromMilliseconds(8));
            return run.Count();
        }
    }

    [Fact]
    public void Held_in_reset_the_count_stops_and_let_go_it_goes_on()
    {
        var run = new NopRun(NopBuild.ClockModule);
        run.Set("clock", Frequency, TenHertz);
        run.Switch(on: true);
        run.Set("reset", Press, 1);
        run.Advance(TimeSpan.FromMilliseconds(500));

        Assert.Single(Counts(run, 1500));

        run.Set("reset", Press, 0);
        // The seven cycles of the reset sequence first.
        run.Advance(TimeSpan.FromMilliseconds(1000));
        Assert.True(Counts(run, 1500).Count > 5);
    }

    [Fact]
    public void An_LED_straight_on_A0_burns_out_and_the_two_others_go_on()
    {
        var run = new NopRun(NopBuild.ClockModule, bareA0: true);
        run.Set("clock", Frequency, 8);
        run.Switch(on: true);

        // Lit half the time: 1.5 s lit is 3 s.
        run.Advance(TimeSpan.FromSeconds(2.9));
        Assert.Empty(run.Events().OfType<PartBurntOut>());
        run.Advance(TimeSpan.FromSeconds(0.2));

        var burnt = Assert.Single(run.Events().OfType<PartBurntOut>());
        Assert.Equal(run.IdOf("led-a0"), burnt.Id);
        var led = run.Look().Build.Parts.Single(part => part.Id == burnt.Id);
        Assert.True(led.IsBurntOut);

        run.Advance(TimeSpan.FromMilliseconds(500));
        var elements = run.Look().Run!.Elements;
        Assert.Equal(0, elements[run.IdOf("led-a0")][0].Brightness);
        Assert.InRange(elements[run.IdOf("led-a1")][0].Brightness, 0.4, 0.6);
    }

    [Fact]
    public void Behind_220_ohms_it_never_does()
    {
        var run = new NopRun(NopBuild.ClockModule);
        run.Set("clock", Frequency, 8);
        run.Switch(on: true);

        run.Advance(TimeSpan.FromSeconds(60));

        Assert.All(run.Look().Run!.Elements.Values, elements => Assert.Equal(0, elements[0].Overload));
        Assert.DoesNotContain(run.Events(), each => each is not CommandDone);
    }

    [Fact]
    public void A_wire_added_while_it_runs_does_not_reset_the_processor()
    {
        var run = new NopRun(NopBuild.ClockModule);
        run.Set("clock", StepMode, 1);
        run.Switch(on: true);
        run.Advance(TimeSpan.FromMilliseconds(100));
        run.Look();
        run.Advance(TimeSpan.FromMilliseconds(8));
        var before = run.Count();

        run.Do(new AddWire(1, new("wire", "standard"), Host.Builds.PlugPoint.AtHole(1, "a60"), Host.Builds.PlugPoint.AtHole(1, "a61")));
        run.Advance(TimeSpan.FromMilliseconds(100));
        run.Look();
        run.Advance(TimeSpan.FromMilliseconds(8));

        Assert.Equal(before, run.Count());
    }

    private static HashSet<int> Counts(NopRun run, int milliseconds)
    {
        var counts = new HashSet<int>();
        run.Look();
        for (var i = 0; i < milliseconds / 20; i++)
        {
            run.Advance(TimeSpan.FromMilliseconds(20));
            counts.Add(run.Count());
        }

        return counts;
    }
}
