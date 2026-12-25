using Electronic.Contract.Chips;
using Electronic.Contract.Electrical;

namespace Electronic.Contract.Testing.Tests;

public sealed class DrivingTests
{
    [Fact]
    public void A_gate_answers_once_its_inputs_have_held_for_its_delay()
    {
        var bench = new ChipTestBench(new Nand(), TestData.Gate);
        bench.Drive([1, 2], 0);
        bench.Advance(100);
        bench.Drive([1, 2], 0b11);

        // The delay of the datasheet, then the 1 ns of the write.
        bench.Advance(Nand.DelayNs);
        Assert.Equal(PinLevel.High, bench.Level(3));

        bench.Advance(1);
        Assert.Equal(PinLevel.Low, bench.Level(3));
        Assert.Equal(100 + Nand.DelayNs + 1, bench.Now);
    }

    [Fact]
    public void A_chip_is_powered_on_and_woken_at_time_0()
    {
        var calls = new List<string>();
        var bench = new ChipTestBench(
            new LambdaChip(_ => calls.Add("declare"),
                wake: (in Pins pins) => calls.Add($"wake {pins.Now}"),
                powerOn: (in Pins pins) => calls.Add($"power on {pins.Now}")),
            TestData.Gate);

        Assert.Equal(["declare", "power on 0", "wake 0"], calls);
        Assert.Equal(0, bench.Now);
    }

    [Fact]
    public void A_flip_flop_latches_on_the_rise_of_its_clock()
    {
        var bench = new ChipTestBench(new FlipFlop(), TestData.Gate);
        bench.Drive(2, 0);
        bench.Drive(1, 1);
        bench.Drive(2, 1);
        bench.Drive(1, 0);
        bench.Advance(FlipFlop.DelayNs);

        Assert.Equal(1, bench.Read(3));
    }

    [Fact]
    public void A_divider_toggles_each_time_its_time_is_up()
    {
        var bench = new ChipTestBench(new Divider(), TestData.Of(PinKind.Output));
        var seen = new List<int>();

        for (var i = 0; i < 4; i++)
        {
            bench.Advance(Divider.HalfPeriodNs);
            seen.Add(bench.Read(1));
        }

        // The write lands 1 ns after the wake.
        Assert.Equal([0, 1, 0, 1], seen);
    }

    [Fact]
    public void A_port_drives_the_pins_its_direction_selects_and_lets_the_others_go()
    {
        var bench = new ChipTestBench(new Port(), Port.Data);
        bench.Drive([1, 2, 3, 4], 0b1010);
        bench.Drive([5, 6, 7, 8], 0b0011);
        bench.Advance(1);

        Assert.True(bench.IsDriven(9));
        Assert.True(bench.IsDriven(10));
        Assert.False(bench.IsDriven(11));
        Assert.False(bench.IsDriven(12));
        Assert.Equal(0b10, bench.Read(9, 10));

        bench.Drive([11, 12], 0b11);
        Assert.Equal(0b1110, bench.Read(9, 10, 11, 12));
    }

    [Fact]
    public void The_bench_wins_over_the_chip_on_a_pin_both_drive()
    {
        var bench = new ChipTestBench(new Nand(), TestData.Gate);
        bench.Drive([1, 2], 0);
        bench.Advance(100);

        bench.Drive(3, 0);
        Assert.Equal(0, bench.Read(3));
        Assert.True(bench.IsDriven(3));

        bench.Release(3);
        Assert.Equal(1, bench.Read(3));
    }

    [Fact]
    public void A_chip_reads_the_level_of_its_pin_its_own_output_included()
    {
        var read = -1;
        PinGroup y = default;
        var bench = new ChipTestBench(
            new LambdaChip(
                pins => y = pins.Group([3]),
                wake: (in Pins pins) => read = pins.Read(y),
                powerOn: (in Pins pins) => pins.Write(y, 1)),
            TestData.Gate, 1, 0);
        bench.Advance(1);

        bench.SetControl(0, 1);
        Assert.Equal(1, read);

        bench.Drive(3, 0);
        bench.SetControl(0, 0);
        Assert.Equal(0, read);
    }

    [Fact]
    public void A_pin_let_go_keeps_its_level_for_5_microseconds()
    {
        var bench = new ChipTestBench(new Nand(), TestData.Gate);
        bench.Drive(1, 1);
        bench.Release(1);

        bench.Advance(4999);
        Assert.Equal(PinLevel.High, bench.Level(1));

        bench.Advance(1);
        Assert.Equal(PinLevel.Undefined, bench.Level(1));
    }

    [Fact]
    public void A_pin_never_driven_is_undefined_and_cannot_be_read()
    {
        var bench = new ChipTestBench(new Nand(), TestData.Gate);

        Assert.Equal(PinLevel.Undefined, bench.Level(1));
        Assert.Throws<InvalidOperationException>(() => bench.Read(1));
    }

    [Fact]
    public void An_undefined_pin_reads_as_noise_that_only_the_seed_the_pin_and_the_instant_decide()
    {
        var first = Noise(seed: 1, readsPerInstant: 1);

        Assert.Equal(first, Noise(seed: 1, readsPerInstant: 3));
        Assert.NotEqual(first, Noise(seed: 2, readsPerInstant: 1));
        Assert.Contains(0, first.Select(value => value & 1));
        Assert.Contains(1, first.Select(value => value & 1));
        Assert.Contains(first, value => value is 1 or 2); // the two pins differ
    }

    private static List<int> Noise(ulong seed, int readsPerInstant)
    {
        PinGroup inputs = default;
        var reads = new List<int>();
        var bench = new ChipTestBench(
            new LambdaChip(
                pins => inputs = pins.Group([1, 2]),
                wake: (in Pins pins) =>
                {
                    var value = pins.Read(inputs);
                    for (var i = 1; i < readsPerInstant; i++)
                        Assert.Equal(value, pins.Read(inputs));
                    reads.Add(value);
                }),
            TestData.Gate, seed, 0);

        for (var i = 1; i <= 64; i++)
        {
            bench.Advance(1);
            bench.SetControl(0, i);
        }
        return reads;
    }

    [Fact]
    public void The_chip_draws_from_the_source_of_the_seed()
    {
        var drawn = 0UL;
        _ = new ChipTestBench(
            new LambdaChip(_ => { }, wake: (in Pins pins) => drawn = pins.Random.NextUInt64()), TestData.Gate, seed: 9);

        Assert.Equal(new SeededRandom(9).NextUInt64(), drawn);
    }

    [Theory]
    [InlineData(4, 0)]
    [InlineData(1, 2)]
    [InlineData(1, -1)]
    public void Driving_an_unknown_pin_or_a_level_other_than_0_or_1_is_refused(int pin, int level)
    {
        var bench = new ChipTestBench(new Nand(), TestData.Gate);

        Assert.ThrowsAny<ArgumentException>(() => bench.Drive(pin, level));
    }

    [Fact]
    public void Time_does_not_go_back()
    {
        var bench = new ChipTestBench(new Nand(), TestData.Gate);

        Assert.Throws<ArgumentOutOfRangeException>(() => bench.Advance(-1));
    }

    [Fact]
    public void An_exception_of_the_chip_comes_out_of_the_bench_call()
    {
        var bench = new ChipTestBench(
            new LambdaChip(_ => { }, wake: (in Pins pins) =>
            {
                if (pins.Control(0) == 1)
                    throw new NotSupportedException();
            }),
            TestData.Gate, 1, 0);

        Assert.Throws<NotSupportedException>(() => bench.SetControl(0, 1));
    }

    [Fact]
    public void Nothing_allocates_after_construction()
    {
        var bench = new ChipTestBench(new FlipFlop(), TestData.Gate, 1, 0);
        var port = new ChipTestBench(new Port(), Port.Data);
        var divider = new ChipTestBench(new Divider(), TestData.Of(PinKind.Output));
        Exercise(bench, port, divider);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
            Exercise(bench, port, divider);

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    // Lists of pins held in fields: written in place, a Debug build of the caller may allocate them.
    private static readonly int[] Values = [1, 2, 3, 4], Directions = [5, 6, 7, 8], PortPins = [9, 10, 11, 12], D = [1], Q = [3];

    private static void Exercise(ChipTestBench flipFlop, ChipTestBench port, ChipTestBench divider)
    {
        flipFlop.Drive(2, 0);
        flipFlop.Drive(1, 1);
        flipFlop.Drive(2, 1);
        flipFlop.Advance(6000);
        flipFlop.Release(D);
        _ = flipFlop.Read(Q);
        _ = flipFlop.IsDriven(3);
        flipFlop.SetControl(0, 1);
        flipFlop.SetControl(0, 0);
        flipFlop.PowerOff();
        flipFlop.PowerOn();
        port.Drive(Values, 5);
        port.Drive(Directions, 15);
        port.Advance(1);
        _ = port.Read(PortPins);
        _ = port.Level(9);
        divider.Advance(1000);
    }
}
