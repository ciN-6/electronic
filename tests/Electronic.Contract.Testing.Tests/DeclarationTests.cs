using Electronic.Contract.Chips;
using Electronic.Contract.Electrical;

namespace Electronic.Contract.Testing.Tests;

public sealed class DeclarationTests
{
    private static readonly ElectricalData Data =
        TestData.Of(PinKind.Input, PinKind.Output, PinKind.Passive, PinKind.Power, PinKind.Ground);

    private static void Declare(Action<IPinDeclarations> declare) => _ = new ChipTestBench(new LambdaChip(declare), Data);

    [Theory]
    [InlineData(new int[0])]
    [InlineData(new[] { 9 })]
    [InlineData(new[] { 3 })]
    [InlineData(new[] { 4 })]
    [InlineData(new[] { 5 })]
    [InlineData(new[] { 1, 1 })]
    public void A_group_takes_known_inputs_and_outputs_once(int[] numbers)
    {
        Assert.Throws<ArgumentException>(() => Declare(pins => pins.Group(numbers)));
    }

    [Fact]
    public void A_group_has_31_pins_at_most()
    {
        var data = TestData.Of([.. Enumerable.Repeat(PinKind.Input, 32)]);
        var numbers = Enumerable.Range(1, 32).ToArray();

        Assert.Throws<ArgumentException>(
            () => new ChipTestBench(new LambdaChip(pins => pins.Group(numbers)), data));
        _ = new ChipTestBench(new LambdaChip(pins => pins.Group(numbers.AsSpan(1))), data);
    }

    [Fact]
    public void A_pin_is_in_one_group_at_most()
    {
        Assert.Throws<ArgumentException>(() => Declare(pins =>
        {
            pins.Group([1]);
            pins.Group([2, 1]);
        }));
    }

    [Theory]
    [InlineData(WakeOn.Rise)]
    [InlineData(WakeOn.Fall)]
    [InlineData(WakeOn.Edge)]
    public void Edges_are_those_of_one_pin(WakeOn wake)
    {
        Assert.Throws<ArgumentException>(() => Declare(pins => pins.Group([1, 2], wake)));
    }

    [Theory]
    [InlineData(WakeOn.Never, 1)]
    [InlineData(WakeOn.Rise, 1)]
    [InlineData(WakeOn.Change, -1)]
    public void A_delay_goes_with_change_and_is_not_negative(WakeOn wake, int delay)
    {
        Assert.Throws<ArgumentException>(() => Declare(pins => pins.Group([1], wake, delay)));
    }

    [Fact]
    public void Declaring_outside_Declare_is_refused()
    {
        IPinDeclarations? kept = null;
        Declare(pins => kept = pins);

        Assert.Throws<InvalidOperationException>(() => kept!.Group([1]));
    }

    [Fact]
    public void Writing_to_an_input_is_refused_only_for_the_pins_driven()
    {
        PinGroup both = default;
        var data = TestData.Of(PinKind.Output, PinKind.Input);
        ChipTestBench Bench(Probe wake) => new(new LambdaChip(pins => both = pins.Group([1, 2]), wake), data);

        _ = Bench((in Pins pins) => pins.WriteOnly(both, 3, 0b01));
        _ = Bench((in Pins pins) => pins.Release(both));
        Assert.Throws<InvalidOperationException>(() => Bench((in Pins pins) => pins.Write(both, 0)));
        Assert.Throws<InvalidOperationException>(() => Bench((in Pins pins) => pins.WriteOnly(both, 0, 0b10)));
    }

    [Fact]
    public void A_delay_or_a_time_asked_for_is_at_least_1_ns()
    {
        PinGroup y = default;
        ChipTestBench Bench(Probe wake) => new(new LambdaChip(pins => y = pins.Group([3]), wake), TestData.Gate);

        Assert.Throws<ArgumentOutOfRangeException>(() => Bench((in Pins pins) => pins.Write(y, 1, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Bench((in Pins pins) => pins.WakeIn(0)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void A_control_the_part_does_not_have_is_refused(int control)
    {
        var data = TestData.Gate with { ControlCount = 1 };
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ChipTestBench(new LambdaChip(_ => { }, (in Pins pins) => pins.Control(control)), data));
        var bench = new ChipTestBench(new Nand(), data);
        Assert.Throws<ArgumentOutOfRangeException>(() => bench.SetControl(control, 1));
    }

    [Fact]
    public void The_part_has_the_controls_its_data_says_at_0_when_none_is_given()
    {
        var read = -1;
        var data = TestData.Gate with { ControlCount = 2 };

        _ = new ChipTestBench(new LambdaChip(_ => { }, (in Pins pins) => read = pins.Control(1)), data);

        Assert.Equal(0, read);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void A_value_is_given_for_each_control_or_none(int values)
    {
        var data = TestData.Gate with { ControlCount = 2 };

        Assert.Throws<ArgumentException>(() => new ChipTestBench(new Nand(), data, 1, new int[values]));
    }
}
