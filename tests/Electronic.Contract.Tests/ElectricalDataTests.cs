using Electronic.Contract.Electrical;

namespace Electronic.Contract.Tests;

public sealed class ElectricalDataTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_pin_number_starts_at_1(int number)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PinData(number, PinKind.Input));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-50)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void An_output_resistance_is_more_than_0_and_finite(double ohms)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PinData(1, PinKind.Output) { OutputOhms = ohms });
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(4.5, double.PositiveInfinity)]
    [InlineData(5.5, 4.5)]
    public void A_supply_range_is_positive_and_in_order(double min, double max)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChipPowerData(min, max));
    }

    [Theory]
    [InlineData(0, 3.5)]
    [InlineData(1.5, double.NaN)]
    [InlineData(2.5, 2.5)]
    [InlineData(3.5, 1.5)]
    public void The_low_threshold_is_under_the_high_one(double low, double high)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Thresholds(low, high));
    }

    [Theory]
    [InlineData(0, 2, 100)]
    [InlineData(1, 0, 100)]
    [InlineData(1, 2, 0)]
    public void A_resistor_needs_two_pins_and_ohms(int first, int second, double ohms)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ResistorData(first, second, ohms));
    }

    [Fact]
    public void Two_ends_cannot_be_the_same_pin()
    {
        Assert.Throws<ArgumentException>(() => new ResistorData(1, 1, 100));
        Assert.Throws<ArgumentException>(() => new OneWayElementData(1, 1, 2, 100));
        Assert.Throws<ArgumentException>(() => new ContactData(1, 1, control: 0));
        Assert.Throws<ArgumentException>(() => new SupplyData(1, 1, 5));
    }

    [Theory]
    [InlineData(0, 2, 2, 100)]
    [InlineData(1, 0, 2, 100)]
    [InlineData(1, 2, 0, 100)]
    [InlineData(1, 2, 2, 0)]
    public void A_one_way_element_needs_two_pins_a_threshold_and_ohms(int anode, int cathode, double volts, double ohms)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new OneWayElementData(anode, cathode, volts, ohms));
    }

    [Fact]
    public void A_current_limit_is_none_or_more_than_0()
    {
        Assert.Null(new OneWayElementData(1, 2, 2, 100) { MaxAmperes = null }.MaxAmperes);
        Assert.Throws<ArgumentOutOfRangeException>(() => new OneWayElementData(1, 2, 2, 100) { MaxAmperes = 0 });
    }

    [Theory]
    [InlineData(0, 0.01)]
    [InlineData(0.001, double.PositiveInfinity)]
    [InlineData(0.01, 0.001)]
    public void Light_needs_positive_currents_in_order(double lit, double full)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LightData(lit, full));
    }

    [Theory]
    [InlineData(-0.01, 0)]
    [InlineData(0, 0)]
    [InlineData(0.0009, 0)]
    [InlineData(0.001, 0.1)]
    [InlineData(0.005, 0.5)]
    [InlineData(0.01, 1)]
    [InlineData(0.05, 1)]
    public void Brightness_follows_the_current_once_lit_and_stops_at_full(double amperes, double brightness)
    {
        Assert.Equal(brightness, new LightData(0.001, 0.01).BrightnessAt(amperes), 12);
    }

    [Fact]
    public void A_part_has_no_negative_number_of_controls()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ElectricalData { Pins = [], ControlCount = -1 });
    }

    [Theory]
    [InlineData(0, 2, 0)]
    [InlineData(1, 0, 0)]
    [InlineData(1, 2, -1)]
    public void A_contact_needs_two_pins_and_a_control(int first, int second, int control)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ContactData(first, second, control));
    }

    [Theory]
    [InlineData(0, 2, 5)]
    [InlineData(1, 0, 5)]
    [InlineData(1, 2, 0)]
    public void A_supply_needs_two_pins_and_volts(int plus, int minus, double volts)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SupplyData(plus, minus, volts));
    }
}
