using Electronic.Contract;
using Electronic.Contract.Electrical;
using Electronic.Host.Mods;

namespace Electronic.Host.Tests;

/// <summary>The electrical fields and the controls of a part, through the points of the host.</summary>
public sealed class ElectricalDataTests : IDisposable
{
    private const string Chip =
        """
        {
          "package": { "kind": "module", "pins": 4 }, "price": 1,
          "pins": [ { "name": "VCC", "kind": "power" }, { "name": "GND", "kind": "ground" }, { "name": "IN", "kind": "input" },
                    { "name": "OUT", "kind": "output" } ],
          "power": { "min": 4.5, "max": 5.5 },
          "controls": {
            "speed": { "kind": "selector", "positions": 4, "bounds": { "x": 0, "y": -10, "width": 100, "height": 50 } },
            "lever": { "kind": "switch", "bounds": { "x": 0, "y": 0, "width": 10, "height": 10 } },
            "push": { "kind": "push-button", "bounds": { "x": 0, "y": 0, "width": 10, "height": 10 } }
          },
          "contacts": { "push": { "pins": [1, 3], "control": "push" }, "off": { "pins": [1, 4], "control": "lever", "closedAt": 0 },
                        "legs": { "pins": [3, 4] } },
          "resistors": { "pull": { "pins": [3, 2], "ohms": 10000 } },
          "oneWayElements": { "led": { "anode": 4, "cathode": 2, "thresholdVolts": 2, "ohms": 25, "maxAmperes": 0.03,
                                       "light": { "litAmperes": 0.001, "fullAmperes": 0.01 } } },
          "supplies": { "out": { "plus": 1, "minus": 2, "volts": 5 } },
          "grades": { "slow": { "positions": { "speed": 2 } }, "fast": {} }
        }
        """;

    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    private void Part(string mod, string json)
    {
        _mods.Mod(mod);
        _mods.Write(mod, "parts/x.json", json);
    }

    private PartData Read()
    {
        var loaded = _mods.Load(new HostRegistration());
        Assert.Empty(loaded.Refused);
        return Assert.Single(loaded.Items(HostPoints.Parts)).Item;
    }

    [Fact]
    public void Each_field_is_read()
    {
        Part("alpha", Chip);

        var part = Read();

        var electrical = part.Electrical;
        Assert.Equal(["VCC", "GND", "IN", "OUT"], part.Pins.Select(pin => pin.Name));
        Assert.Equal([PinKind.Power, PinKind.Ground, PinKind.Input, PinKind.Output], electrical.Pins.Select(pin => pin.Kind));
        Assert.Equal(new ChipPowerData(4.5, 5.5), electrical.Power);
        Assert.Equal([new ResistorData(3, 2, 10000)], electrical.Resistors);
        Assert.Equal(["led"], part.ElementIds);
        Assert.Equal(["out"], part.SupplyIds);
        Assert.Equal(
            [new OneWayElementData(4, 2, 2, 25) { MaxAmperes = 0.03, Light = new(0.001, 0.01) }], electrical.OneWayElements);
        Assert.Equal([new SupplyData(1, 2, 5)], electrical.Supplies);
        Assert.Equal(["speed", "lever", "push"], part.Controls.Select(control => control.Id));
        Assert.Equal(
            [ControlKind.Selector, ControlKind.Switch, ControlKind.PushButton], part.Controls.Select(control => control.Kind));
        Assert.Equal(new PaintRectangle(0, -10, 100, 50), part.Controls[0].Bounds);
        Assert.Equal(3, electrical.ControlCount);
        Assert.Equal([new ContactData(1, 3, 2), new ContactData(1, 4, 1, 0)], electrical.Contacts);
        Assert.Equal([new JoinedPins(3, 4)], part.Joined);
        Assert.Equal((2, 4), (part.OpenPositions(0, "slow"), part.OpenPositions(0, "fast")));
    }

    [Fact]
    public void A_part_that_says_nothing_of_them_has_passive_pins_and_the_defaults()
    {
        Part("alpha", """{ "package": { "kind": "two-lead" }, "pins": ["1", "2"], "price": 1 }""");

        var part = Read();

        Assert.All(part.Electrical.Pins, pin => Assert.Equal((PinKind.Passive, 50), (pin.Kind, pin.OutputOhms)));
        Assert.Null(part.Electrical.Power);
        Assert.Equal(Thresholds.Cmos, part.Electrical.Thresholds);
        Assert.Empty(part.Controls);
        Assert.Empty(part.Joined);
    }

    [Fact]
    public void An_output_and_the_thresholds_may_be_given()
    {
        Part("alpha", """
            { "package": { "kind": "module", "pins": 1 }, "pins": [ { "name": "Q", "kind": "output", "ohms": 80 } ], "price": 1,
              "thresholds": { "low": 0.8, "high": 2 } }
            """);

        var part = Read();

        Assert.Equal(80, part.Electrical.Pins[0].OutputOhms);
        Assert.Equal(new Thresholds(0.8, 2), part.Electrical.Thresholds);
    }

    [Fact]
    public void A_mod_changes_one_named_element_or_takes_one_out()
    {
        Part("alpha", Chip);
        Part("bravo", """{ "resistors": { "pull": { "ohms": 4700 } }, "supplies": { "out": null }, "contacts": { "off": null } }""");

        var electrical = Read().Electrical;

        Assert.Equal([new ResistorData(3, 2, 4700)], electrical.Resistors);
        Assert.Empty(electrical.Supplies);
        Assert.Single(electrical.Contacts);
    }

    [Fact]
    public void A_part_fed_by_a_supply_has_a_power_pin_and_a_ground_pin()
    {
        Part("alpha", """{ "package": { "kind": "module", "pins": 1 }, "pins": ["1"], "price": 1, "power": { "min": 4, "max": 6 } }""");

        var reason = _mods.Load(new HostRegistration()).Refusal("alpha", "refused-value").Reason;

        Assert.Equal(("power", "parts.no-power-pins"), (reason.Arg("field"), reason.Arg("reason")));
    }

    [Fact]
    public void A_mod_that_takes_out_the_supply_voltage_of_a_chip_is_refused()
    {
        _mods.Mod("alpha", TestMods.Code("alpha"));
        _mods.CompileClass("alpha", "alpha", members: """
            public sealed class Chipped : IPart
            {
                public void Draw(IPainter p) { }
                public Electronic.Contract.Chips.IChip CreateChip() => new Idle();
            }
            public sealed class Idle : Electronic.Contract.Chips.IChip
            {
                public void Declare(Electronic.Contract.Chips.IPinDeclarations pins) { }
                public void Wake(in Electronic.Contract.Chips.Pins pins) { }
            }
            """);
        _mods.Write("alpha", "parts/x.json", Chip.Replace("\"price\": 1,", "\"price\": 1, \"class\": \"Test.Mod+Chipped\",", StringComparison.Ordinal));
        Part("bravo", """{ "power": null }""");

        var reason = _mods.Load(new HostRegistration()).Refusal("bravo", "refused-value").Reason;

        Assert.Equal(("power", "parts.no-power"), (reason.Arg("field"), reason.Arg("reason")));
    }

    [Theory]
    [InlineData("""{ "pins": [ { "name": "", "kind": "input" }, "2", "3", "4" ] }""", "pins.0.name", "empty-name")]
    [InlineData("""{ "pins": [ { "name": "1", "kind": "clock" }, "2", "3", "4" ] }""", "pins.0.kind", "bad-pin-kind")]
    [InlineData("""{ "pins": [ { "name": "1", "kind": "output", "ohms": 0 }, "2", "3", "4" ] }""", "pins.0.ohms", "not-positive")]
    [InlineData("""{ "power": { "min": 0 } }""", "power.min", "not-positive")]
    [InlineData("""{ "power": { "max": 4 } }""", "power.max", "bad-range")]
    [InlineData("""{ "thresholds": { "low": 2, "high": 2 } }""", "thresholds.high", "bad-range")]
    [InlineData("""{ "resistors": { "pull": { "pins": [1] } } }""", "resistors.pull.pins", "not-two-pins")]
    [InlineData("""{ "resistors": { "pull": { "pins": [1, 1] } } }""", "resistors.pull.pins", "not-two-pins")]
    [InlineData("""{ "resistors": { "pull": { "pins": [1, 9] } } }""", "resistors.pull.pins.1", "unknown-pin")]
    [InlineData("""{ "resistors": { "pull": { "ohms": -1 } } }""", "resistors.pull.ohms", "not-positive")]
    [InlineData("""{ "oneWayElements": { "led": { "anode": 0 } } }""", "oneWayElements.led.anode", "unknown-pin")]
    [InlineData("""{ "oneWayElements": { "led": { "cathode": 4 } } }""", "oneWayElements.led.cathode", "not-two-pins")]
    [InlineData("""{ "oneWayElements": { "led": { "maxAmperes": 0 } } }""", "oneWayElements.led.maxAmperes", "not-positive")]
    [InlineData("""{ "oneWayElements": { "led": { "light": { "fullAmperes": 0.0001 } } } }""", "oneWayElements.led.light.fullAmperes", "bad-range")]
    [InlineData("""{ "supplies": { "out": { "volts": 0 } } }""", "supplies.out.volts", "not-positive")]
    [InlineData("""{ "supplies": { "out": { "minus": 7 } } }""", "supplies.out.minus", "unknown-pin")]
    [InlineData("""{ "contacts": { "push": { "control": "knob" } } }""", "contacts.push.control", "unknown-control")]
    [InlineData("""{ "contacts": { "push": { "closedAt": 2 } } }""", "contacts.push.closedAt", "bad-control-position")]
    [InlineData("""{ "controls": { "A b": { "kind": "switch" } } }""", "controls.A b", "bad-control-id")]
    [InlineData("""{ "controls": { "speed": { "kind": "knob" } } }""", "controls.speed.kind", "bad-control-kind")]
    [InlineData("""{ "controls": { "speed": { "positions": 1 } } }""", "controls.speed.positions", "bad-positions")]
    [InlineData("""{ "controls": { "speed": { "bounds": { "width": 0 } } } }""", "controls.speed.bounds.width", "not-positive")]
    [InlineData("""{ "controls": { "speed": { "bounds": { "height": -1 } } } }""", "controls.speed.bounds.height", "not-positive")]
    [InlineData("""{ "controls": { "speed": { "bounds": { "x": 2000000000 } } } }""", "controls.speed.bounds.x", "bad-position")]
    [InlineData("""{ "grades": { "slow": { "positions": { "speed": 5 } } } }""", "grades.slow.positions.speed", "bad-open-positions")]
    public void A_wrong_value_refuses_the_mod_that_gave_it(string change, string field, string why)
    {
        Part("alpha", Chip);
        Part("bravo", change);

        var reason = _mods.Load(new HostRegistration()).Refusal("bravo", "refused-value").Reason;

        Assert.Equal((field, "parts." + why), (reason.Arg("field"), reason.Arg("reason")));
    }
}
