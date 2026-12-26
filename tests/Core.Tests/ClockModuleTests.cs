using Core.Parts.ClockModule;
using Electronic.Contract;
using Electronic.Contract.Electrical;
using Electronic.Contract.Testing;
using Electronic.Simulation;

namespace Core.Tests;

/// <summary>The clock module on the part test bench, and powered or not in a circuit.</summary>
/// <remarks>Brought over from ClockModuleTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class ClockModuleTests
{
    private const long Millisecond = 1_000_000;
    private const int Clk = 3;

    private static PartData Data => CoreParts.Data("clock-module");

    [Fact]
    public void The_clock_module_is_equipment_and_the_power_module_is_not()
    {
        Assert.True(Data.IsEquipment);
        Assert.False(CoreParts.Data("power-module").IsEquipment);
    }

    [Fact]
    public void The_clock_module_has_three_pins_three_controls_and_two_grades()
    {
        Assert.Equal(["GND", "+5V", "CLK"], Data.Pins.Select(pin => pin.Name));
        Assert.Equal([PinKind.Ground, PinKind.Power, PinKind.Output], Data.Electrical.Pins.Select(pin => pin.Kind));
        Assert.Equal(new ChipPowerData(4.5, 5.5), Data.Electrical.Power);
        Assert.Equal(new ModulePackage(3), Data.Package);
        Assert.Equal(
            [("frequency", ControlKind.Selector, 9, ClockModule.KnobBounds), ("step-mode", ControlKind.Switch, 2, ClockModule.SwitchBounds),
                ("step", ControlKind.PushButton, 2, ClockModule.ButtonBounds)],
            Data.Controls.Select(control => (control.Id, control.Kind, control.Positions, control.Bounds)));
        Assert.Equal([("slow", 10.00m), ("fast", 30.00m)], Data.Grades.Select(grade => (grade.Id, grade.Price)));
        Assert.Equal([1, 2, 5, 10, 20, 50, 100, 200, 500], ClockModuleChip.Frequencies);
    }

    [Fact]
    public void The_slow_grade_opens_the_selector_up_to_10_Hz_and_the_fast_one_all_of_it()
    {
        Assert.Equal(4, Data.OpenPositions(0, "slow"));
        Assert.Equal(10, ClockModuleChip.Frequencies[4 - 1]);
        Assert.Equal(9, Data.OpenPositions(0, "fast"));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 5)]
    [InlineData(3, 10)]
    [InlineData(6, 100)]
    [InlineData(8, 500)]
    public void Powered_in_run_mode_it_ticks_at_the_frequency_its_selector_shows_half_the_time_high(int position, int hertz)
    {
        var bench = Bench(position);
        var period = 1_000_000_000L / hertz;

        var (rises, timeHigh) = Watch(bench, 4 * period);

        Assert.Equal(4, rises);
        Assert.Equal(2 * period, timeHigh);
    }

    [Fact]
    public void A_new_frequency_starts_anew()
    {
        var bench = Bench(position: 0);
        bench.Advance(400 * Millisecond);

        bench.SetControl(ClockModuleChip.Frequency, 3);

        bench.Advance(50 * Millisecond);
        Assert.Equal(PinLevel.Low, bench.Level(Clk));
        bench.Advance(1);
        Assert.Equal(PinLevel.High, bench.Level(Clk));
        Assert.Equal(10, Watch(bench, 1_000 * Millisecond).Rises);
    }

    [Fact]
    public void In_step_mode_each_press_gives_one_clean_pulse_however_long_it_is_held()
    {
        var bench = Bench(position: 3, stepMode: 1);
        bench.Advance(1);
        Assert.Equal(PinLevel.Low, bench.Level(Clk));
        Assert.Equal(0, Watch(bench, 2_000 * Millisecond).Rises);

        var rises = 0;
        for (var press = 0; press < 3; press++)
        {
            bench.SetControl(ClockModuleChip.Step, 1);
            bench.Advance(1);
            rises += bench.Level(Clk) == PinLevel.High ? 1 : 0;
            rises += Watch(bench, 300 * Millisecond).Rises;
            bench.SetControl(ClockModuleChip.Step, 0);
            bench.Advance(1);
            Assert.Equal(PinLevel.Low, bench.Level(Clk));
            rises += Watch(bench, 300 * Millisecond).Rises;
        }

        Assert.Equal(3, rises);
    }

    [Fact]
    public void A_pulse_lasts_its_own_length_even_when_the_button_is_let_go_at_once()
    {
        var bench = Bench(position: 3, stepMode: 1);

        bench.SetControl(ClockModuleChip.Step, 1);
        bench.SetControl(ClockModuleChip.Step, 0);
        bench.Advance(1);
        Assert.Equal(PinLevel.High, bench.Level(Clk));
        bench.Advance(ClockModuleChip.PulseNanoseconds - 1);
        Assert.Equal(PinLevel.High, bench.Level(Clk));
        bench.Advance(1);
        Assert.Equal(PinLevel.Low, bench.Level(Clk));
    }

    [Fact]
    public void In_run_mode_the_step_button_does_nothing_and_switching_to_step_stops_the_clock_low()
    {
        var bench = Bench(position: 3);
        bench.Advance(50 * Millisecond + 1);
        Assert.Equal(PinLevel.High, bench.Level(Clk));

        bench.SetControl(ClockModuleChip.Step, 1);
        bench.SetControl(ClockModuleChip.Step, 0);
        bench.SetControl(ClockModuleChip.StepMode, 1);
        bench.Advance(1);

        Assert.Equal(PinLevel.Low, bench.Level(Clk));
        Assert.Equal((0, 0L), Watch(bench, 1_000 * Millisecond));
    }

    [Fact]
    public void Back_in_run_mode_it_ticks_again()
    {
        var bench = Bench(position: 3, stepMode: 1);

        bench.SetControl(ClockModuleChip.StepMode, 0);

        Assert.Equal(10, Watch(bench, 1_000 * Millisecond).Rises);
    }

    [Fact]
    public void Without_power_CLK_floats()
    {
        var bench = new TestCircuit();
        var (vcc, gnd, clk, unfed) = (bench.Net(), bench.Net(), bench.Net(), bench.Net());
        bench.Supply(vcc, gnd);
        var fed = bench.Add("clock-module", new ClockModuleChip(), (1, gnd), (2, vcc), (3, clk));
        var off = bench.Add("clock-module", new ClockModuleChip(), (1, gnd), (3, unfed));
        var engine = bench.Load();

        engine.Advance(1_000 * Millisecond);

        Assert.Equal((true, false), (engine.IsPowered(fed), engine.IsPowered(off)));
        Assert.False(engine.Read(clk).IsFloating);
        Assert.Equal((true, Level.Undefined), (engine.Read(unfed).IsFloating, engine.Read(unfed).Level));
    }

    [Fact]
    public void It_draws_its_controls_as_the_build_holds_them_and_the_frequency_it_runs_at()
    {
        var stepping = Drawn("slow", 8, 1, 1);
        var running = Drawn("slow", 0, 0, 0);
        var fast = Drawn("fast", 8, 0, 0);

        // Past what its grade opens, the knob stands at the last position open.
        Assert.Contains(stepping.OfType<TextCall>(), call => call.Text.Marking == "10 Hz");
        Assert.Contains(fast.OfType<TextCall>(), call => call.Text.Marking == "500 Hz");
        Assert.Equal(["GND", "+5V", "CLK"], stepping.OfType<TextCall>().Where(call => call.At.Y == -120).Select(call => call.Text.Marking));
        Assert.NotEqual(stepping, running);
        Assert.All(stepping.OfType<EllipseCall>(), call => Assert.Contains(Data.Controls, control => control.Bounds.Contains(call.Centre)));
    }

    private static List<PaintCall> Drawn(string grade, params int[] controls)
    {
        var painter = new RecordingPainter
        {
            Controls = controls,
            OpenPositions = [.. controls.Select((_, control) => Data.OpenPositions(control, grade))],
        };
        new ClockModule().Draw(painter);
        return painter.Calls;
    }

    private static ChipTestBench Bench(int position, int stepMode = 0) =>
        new(new ClockModuleChip(), Data.Electrical, seed: 1, position, stepMode, 0);

    /// <summary>Advances the bench by a duration, 0.5 ms at a time, counting CLK's rising edges and how long it stayed high.</summary>
    private static (int Rises, long TimeHigh) Watch(ChipTestBench bench, long duration)
    {
        const long step = 500_000;
        var (rises, timeHigh) = (0, 0L);
        var wasHigh = bench.Level(Clk) == PinLevel.High;
        for (var elapsed = 0L; elapsed < duration; elapsed += step)
        {
            bench.Advance(step);
            var high = bench.Level(Clk) == PinLevel.High;
            if (high && !wasHigh) rises++;
            if (high) timeHigh += step;
            wasHigh = high;
        }

        return (rises, timeHigh);
    }
}
