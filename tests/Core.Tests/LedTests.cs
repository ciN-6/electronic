using Core.Parts.Led;
using Core.Parts.Resistor;
using Electronic.Contract;
using Electronic.Contract.Electrical;
using Electronic.Simulation;

namespace Core.Tests;

/// <summary>The LED in a circuit with the resistors: its current from the engine, its brightness from that current.</summary>
/// <remarks>Brought over from LedTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class LedTests
{
    private const int Anode = 1, Cathode = 2;

    [Fact]
    public void It_is_a_two_lead_part_anode_first_with_no_chip()
    {
        var data = CoreParts.Data("led-red");

        Assert.Equal(new TwoLeadPackage(maxSpan: 4), data.Package);
        Assert.Equal(["A", "K"], data.Pins.Select(pin => pin.Name));
        Assert.All(data.Electrical.Pins, pin => Assert.Equal(PinKind.Passive, pin.Kind));
        Assert.Null(data.Electrical.Power);
        Assert.Null(((IPart)new LedRed()).CreateChip());
    }

    [Fact]
    public void It_is_a_one_way_element_with_a_2_V_threshold_and_10_ohms_inside_that_stands_30_mA_lit_from_1_to_10_mA()
    {
        var element = Assert.Single(CoreParts.Data("led-red").Electrical.OneWayElements);

        Assert.Equal(
            new OneWayElementData(Anode, Cathode, 2, 10) { MaxAmperes = 0.030, Light = new(0.001, 0.010) },
            element);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Through_220_ohms_on_either_side_about_13_mA_flow_and_it_is_lit(bool onAnode)
    {
        var (engine, led, _) = Between("resistor-220", onAnode);

        Assert.InRange(engine.Current(led, 0), 0.0125, 0.0135);
        Assert.Equal(1, engine.Brightness(led, 0));
    }

    [Fact]
    public void With_1k_it_is_visibly_less_bright_than_with_220()
    {
        var (engine, led, _) = Between("resistor-1k", onAnode: true);

        Assert.InRange(engine.Brightness(led, 0), 0.2, 0.4);
    }

    [Fact]
    public void Under_1_mA_it_is_dark()
    {
        var bench = new TestCircuit();
        var (vcc, gnd, anode) = (bench.Net(), bench.Net(), bench.Net());
        bench.Supply(vcc, gnd);
        var weak = new PartData("weak", new TwoLeadPackage(), ["1", "2"], [new("standard", 1)],
            electrical: new ElectricalData { Pins = [new(1, PinKind.Passive), new(2, PinKind.Passive)], Resistors = [new(1, 2, 4700)] });
        bench.Add(weak, null, (1, vcc), (2, anode));
        var led = bench.Add("led-red", null, (Anode, anode), (Cathode, gnd));
        var engine = bench.Load();

        // (5 V - 2 V) / 4.71 kΩ: about 0.64 mA.
        Assert.InRange(engine.Current(led, 0), 0.0005, 0.00099);
        Assert.Equal(0, engine.Brightness(led, 0));
    }

    [Fact]
    public void The_wrong_way_round_it_is_dark()
    {
        var bench = new TestCircuit();
        var (vcc, gnd) = (bench.Net(), bench.Net());
        bench.Supply(vcc, gnd);
        var led = bench.Add("led-red", null, (Anode, gnd), (Cathode, vcc));
        var engine = bench.Load();

        Assert.Equal((0, 0), (engine.Current(led, 0), engine.Brightness(led, 0)));
    }

    [Fact]
    public void With_a_floating_cathode_no_current_goes_through_it_and_it_stays_dark()
    {
        var bench = new TestCircuit();
        var (vcc, gnd, cathode) = (bench.Net(), bench.Net(), bench.Net());
        bench.Supply(vcc, gnd);
        var led = bench.Add("led-red", null, (Anode, vcc), (Cathode, cathode));
        var engine = bench.Load();

        Assert.True(engine.Read(cathode).IsFloating);
        Assert.Equal((0, 0), (engine.Current(led, 0), engine.Brightness(led, 0)));
    }

    [Fact]
    public void Its_dome_lies_across_its_leads_and_its_glow_grows_with_its_brightness()
    {
        var dark = Drawn(part => part.Draw);
        var dome = dark.OfType<EllipseCall>().First();
        Assert.Equal((new PaintPoint(150, 0), LedRed.Radius, LedRed.Dome), (dome.Centre, dome.RadiusX, dome.Fill!.Value));

        Assert.Empty(Drawn(part => part.DrawLight, new ElementLight(0, 0)));
        Assert.Empty(Drawn(part => part.DrawLight));

        var half = Drawn(part => part.DrawLight, new ElementLight(0.5, 0));
        var full = Drawn(part => part.DrawLight, new ElementLight(1, 0));
        Assert.All(full.OfType<EllipseCall>(), glow => Assert.Equal(new PaintPoint(150, 0), glow.Centre));
        Assert.Equal(LedRed.Glow, Core(full).Fill!.Value);
        Assert.True(Core(half).Fill!.Value.A < 0xFF);
    }

    [Fact]
    public void An_overloaded_LED_shines_too_bright_more_and_more()
    {
        List<PaintCall> At(double overload) => Drawn(part => part.DrawLight, new ElementLight(1, overload));
        double Reach(List<PaintCall> calls) => calls.OfType<EllipseCall>().Max(call => call.RadiusX);

        var (normal, warm, hot) = (At(0), At(0.3), At(0.9));

        Assert.True(Reach(warm) > Reach(normal));
        Assert.True(Reach(hot) > Reach(warm));
        // The core goes from red toward white.
        Assert.True(Core(hot).Fill!.Value.G > Core(warm).Fill!.Value.G);
        Assert.True(Core(warm).Fill!.Value.G > Core(normal).Fill!.Value.G);
    }

    private static EllipseCall Core(List<PaintCall> calls) => calls.OfType<EllipseCall>().Single(call => call.RadiusX == LedRed.Radius);

    private static List<PaintCall> Drawn(Func<IPart, Action<IPainter>> layer, params ElementLight[] lights)
    {
        var painter = new RecordingPainter(new(0, 0), new(300, 0)) { Elements = lights };
        layer(new LedRed())(painter);
        return painter.Calls;
    }

    /// <summary>A resistor and the LED in series across the supply.</summary>
    private static (SimulationEngine Engine, int Led, int Resistor) Between(string resistor, bool onAnode)
    {
        var bench = new TestCircuit();
        var (vcc, gnd, middle) = (bench.Net(), bench.Net(), bench.Net());
        bench.Supply(vcc, gnd);
        var (anode, cathode) = onAnode ? (middle, gnd) : (vcc, middle);
        var series = bench.Resistor(resistor, onAnode ? vcc : middle, onAnode ? middle : gnd);
        var led = bench.Add("led-red", null, (Anode, anode), (Cathode, cathode));
        return (bench.Load(), led, series);
    }
}
