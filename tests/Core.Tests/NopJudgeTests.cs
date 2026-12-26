using Core.Contract;
using Core.Validations;

namespace Core.Tests;

/// <summary>The judge of the trial tech, shown patterns written by hand.</summary>
/// <remarks>After NopJudgeTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class NopJudgeTests
{
    private readonly FakeObserved _leds = new();
    private readonly Said _said = new();
    private readonly IJudge _judge = new NopValidation().CreateJudge();

    [Fact]
    public void It_watches_every_LED_at_once_for_16_steps_of_the_count()
    {
        var validation = new NopValidation();

        Assert.Equal(("led-red", true, 16), (validation.InterfacePart, validation.WatchesEveryCopy, validation.TrialLength));
        Assert.Equal(["work-units-per-second"], validation.Metrics.Select(metric => metric.Id));
        Assert.Equal(4, validation.Metrics[0].Measure(new(16, 1_000_000_000, 5_000_000_000)));
    }

    [Theory]
    [InlineData(0, 1, 2)]
    [InlineData(0, 2, 1)]
    [InlineData(1, 0, 2)]
    [InlineData(1, 2, 0)]
    [InlineData(2, 0, 1)]
    [InlineData(2, 1, 0)]
    public void Each_step_of_the_count_is_a_work_unit_in_any_order_of_the_LEDs(int a0, int a1, int a2)
    {
        Begin();

        for (var step = 0; step <= 17; step++)
            Show((((step >> 0) & 1) << a0) | (((step >> 1) & 1) << a1) | (((step >> 2) & 1) << a2));
        Show(0);

        Assert.Equal(["start", .. Enumerable.Repeat("unit", 17)], _said.Lines);
    }

    [Fact]
    public void Lines_that_do_not_change_at_one_instant_count_once_they_held()
    {
        Begin();
        Show(1);
        Show(2);
        Show(3);
        // From 3 to 4, one line after the other, 5 ns apart.
        Show(2);
        Show(0, after: 5);
        Show(4, after: 5);
        Show(5);
        Show(6);

        Assert.Equal(["start", .. Enumerable.Repeat("unit", 5)], _said.Lines);
    }

    [Fact]
    public void A_pattern_held_less_than_100_ns_is_nothing()
    {
        Begin();
        Show(1);
        Show(2);
        // A glitch to 0 and back.
        Show(0);
        Show(2, after: 99);
        Show(3);
        Show(4);

        Assert.Equal(["start", "unit", "unit", "unit"], _said.Lines);
    }

    [Fact]
    public void A_wrong_step_breaks_the_trial_and_another_starts_from_there()
    {
        Begin();
        Show(1);
        Show(2);
        Show(5);
        Show(6);
        Show(7);

        Assert.Equal(["start", "unit", "unit", "break 3 5", "start", "unit"], _said.Lines);
    }

    [Theory]
    // All three on the clock.
    [InlineData(new[] { 0, 7, 0, 7, 0, 7, 0, 7, 0, 7, 0, 7, 0, 7, 0, 7, 0, 7, 0, 7 })]
    // One on the clock beside A0 and A1: an address of the processor reading NOP lasts two cycles.
    [InlineData(new[] { 0, 4, 0, 4, 1, 5, 1, 5, 2, 6, 2, 6, 3, 7, 3, 7 })]
    // Lines that do not follow each other.
    [InlineData(new[] { 0, 1, 0, 1, 2, 3, 2, 3, 4, 5, 4, 5, 6, 7, 6, 7, 0, 1, 0, 1 })]
    public void What_does_not_count_never_makes_8_steps_in_a_row(int[] patterns)
    {
        Begin();

        foreach (var pattern in patterns.Concat(patterns).Concat(patterns))
            Show(pattern);

        var run = 0;
        Assert.All(_said.Lines, line => Assert.True((run = line == "unit" ? run + 1 : 0) < 8));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void With_two_or_four_LEDs_no_trial_starts(int count)
    {
        var leds = new FakeObserved(count);
        _judge.Begin(leds.Parts, _said);

        for (var step = 0; step < 20; step++)
        {
            (leds.Now, leds.Lit) = (leds.Now + 1000, step & 7);
            _judge.Observe(leds.Parts, _said);
        }

        Assert.Empty(_said.Lines);
    }

    private void Begin() => _judge.Begin(_leds.Parts, _said);

    /// <summary>The pattern comes after the one before held this long.</summary>
    private void Show(int pattern, long after = 1000)
    {
        _leds.Now += after;
        _leds.Lit = pattern;
        _judge.Observe(_leds.Parts, _said);
    }

    private sealed class Said : IJudgeContext
    {
        public List<string> Lines { get; } = [];

        public void StartTrial() => Lines.Add("start");

        public void WorkUnit() => Lines.Add("unit");

        public void Break(long expected, long received) => Lines.Add($"break {expected} {received}");
    }
}
