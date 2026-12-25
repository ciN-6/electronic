using Electronic.Contract.Electrical;

namespace Electronic.Simulation.Tests;

/// <summary>The solver against values worked out by hand (ADR-0028). The LED of the tests is 2 V behind 10 Ω.</summary>
public sealed class SolverTests
{
    private const double Exact = 1e-9;

    [Fact]
    public void A_large_circuit_with_one_supply_makes_a_matrix_for_its_solved_nets_only()
    {
        var rig = new Rig();
        for (var i = 0; i < 3; i++)
        {
            var anode = rig.Net();
            rig.Resistor(220, rig.Vcc, anode);
            rig.Led(anode, rig.Gnd);
        }
        rig.Nets(2000);
        var circuit = rig.Build();
        new SimulationEngine(seed: 1).Load(circuit); // what is allocated once for all engines
        var engine = new SimulationEngine(seed: 1);

        var before = GC.GetAllocatedBytesForCurrentThread();
        engine.Load(circuit);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        // A matrix of all the nets would take 32 MB by itself.
        Assert.True(allocated < 8_000_000, $"{allocated} bytes allocated.");
    }

    [Fact]
    public void A_divider()
    {
        var rig = new Rig();
        var (top, bottom) = (rig.Net(), rig.Net());
        var first = rig.Resistor(1000, rig.Vcc, top);
        rig.Resistor(1000, top, bottom);
        rig.Resistor(3000, bottom, rig.Gnd);

        var engine = rig.Load();

        Assert.True(engine.IsSolved(top));
        Assert.Equal(4, engine.Read(top).Volts, Exact);
        Assert.Equal(3, engine.Read(bottom).Volts, Exact);
        Assert.Equal(0.001, engine.ResistorCurrent(first, 0), Exact);
    }

    [Fact]
    public void An_LED_behind_220_ohms()
    {
        var rig = new Rig();
        var anode = rig.Net();
        var resistor = rig.Resistor(220, rig.Vcc, anode);
        var led = rig.Led(anode, rig.Gnd);

        var engine = rig.Load();

        var current = 3.0 / 230;
        Assert.Equal(current, engine.Current(led, 0), Exact);
        Assert.Equal(current, engine.ResistorCurrent(resistor, 0), Exact);
        Assert.Equal(2 + 10 * current, engine.Read(anode).Volts, 1e-8);
        Assert.Equal(current / 0.02, engine.Brightness(led, 0), Exact);
    }

    [Fact]
    public void Two_LEDs_in_series()
    {
        var rig = new Rig();
        var (anode, middle) = (rig.Net(), rig.Net());
        rig.Resistor(100, rig.Vcc, anode);
        var first = rig.Led(anode, middle);
        var second = rig.Led(middle, rig.Gnd);

        var engine = rig.Load();

        Assert.Equal(1.0 / 120, engine.Current(first, 0), Exact);
        Assert.Equal(1.0 / 120, engine.Current(second, 0), Exact);
    }

    [Fact]
    public void Two_LEDs_in_parallel_share_the_current_of_their_resistor()
    {
        var rig = new Rig();
        var anode = rig.Net();
        rig.Resistor(220, rig.Vcc, anode);
        var first = rig.Led(anode, rig.Gnd);
        var second = rig.Led(anode, rig.Gnd);

        var engine = rig.Load();

        // Thévenin: 3 V above the threshold behind 220 Ω, into two 10 Ω side by side.
        Assert.Equal(3.0 / 225 / 2, engine.Current(first, 0), Exact);
        Assert.Equal(engine.Current(first, 0), engine.Current(second, 0), Exact);
    }

    [Fact]
    public void Two_LEDs_back_to_back_only_one_conducts()
    {
        var rig = new Rig();
        var anode = rig.Net();
        rig.Resistor(220, rig.Vcc, anode);
        var forward = rig.Led(anode, rig.Gnd);
        var backward = rig.Led(rig.Gnd, anode);

        var engine = rig.Load();

        Assert.Equal(3.0 / 230, engine.Current(forward, 0), Exact);
        Assert.Equal(0, engine.Current(backward, 0));
    }

    [Theory]
    [InlineData(1000, 1000, 0)]
    [InlineData(1000, 3000, -1)]
    [InlineData(3000, 1000, 1)]
    public void A_bridge(double upper, double lower, int way)
    {
        var rig = new Rig();
        var (left, right) = (rig.Net(), rig.Net());
        rig.Resistor(1000, rig.Vcc, left);
        rig.Resistor(1000, left, rig.Gnd);
        rig.Resistor(upper, rig.Vcc, right);
        rig.Resistor(lower, right, rig.Gnd);
        var across = rig.Resistor(1000, left, right);

        var engine = rig.Load();

        // Thévenin from each side of the bridge: 2.5 V behind 500 Ω against its own divider.
        var volts = 5 * lower / (upper + lower);
        var ohms = upper * lower / (upper + lower);
        Assert.Equal((2.5 - volts) / (500 + 1000 + ohms), engine.ResistorCurrent(across, 0), Exact);
        Assert.Equal(way, Math.Sign(Math.Round(engine.ResistorCurrent(across, 0), 9)));
    }

    [Fact]
    public void A_battery_whose_terminals_are_on_no_rail_drives_its_own_loop()
    {
        var rig = new Rig();
        var (plus, minus, anode) = (rig.Net(), rig.Net(), rig.Net());
        rig.Add(TestParts.Supply(9), null, plus, minus);
        rig.Resistor(680, plus, anode);
        var led = rig.Led(anode, minus);

        var engine = rig.Load();

        Assert.Equal(7.0 / 690, engine.Current(led, 0), Exact);
        Assert.True(engine.Read(anode).IsFloating); // from the main supply's ground
    }

    [Fact]
    public void Two_supplies_in_series()
    {
        var rig = new Rig();
        var (top, anode) = (rig.Net(), rig.Net());
        rig.Add(TestParts.Supply(9), null, top, rig.Vcc);
        rig.Resistor(1000, top, anode);
        var led = rig.Led(anode, rig.Gnd);

        var engine = rig.Load();

        Assert.Equal(12.0 / 1010, engine.Current(led, 0), Exact);
    }

    [Fact]
    public void Two_boards_joined_by_two_resistors_share_their_current()
    {
        var rig = new Rig();
        var (plus, minus) = (rig.Net(), rig.Net());
        rig.Add(TestParts.Supply(9), null, plus, minus);
        var there = rig.Resistor(1000, plus, rig.Vcc);
        rig.Resistor(1000, rig.Gnd, minus);

        var engine = rig.Load();

        Assert.Equal((9 - 5) / 2000.0, engine.ResistorCurrent(there, 0), Exact);
        Assert.Equal(-2, engine.Read(minus).Volts, 1e-8);
    }

    [Fact]
    public void An_output_drives_an_LED_behind_its_own_ohms()
    {
        var rig = new Rig();
        var net = rig.Net();
        var lever = rig.Lever(net, position: 0);
        var led = rig.Led(net, rig.Gnd);
        var engine = rig.Load();
        engine.Advance(10);
        Assert.Equal(0, engine.Current(led, 0));

        engine.SetControl(lever, 0, 1);
        engine.Advance(1);

        Assert.Equal(3.0 / 60, engine.Current(led, 0), Exact);
        Assert.Equal(Level.Undefined, engine.Read(net).Level); // 2.5 V
    }

    [Fact]
    public void A_net_behind_an_LED_that_blocks_floats_and_keeps_its_voltage_for_a_while()
    {
        var rig = new Rig();
        var (anode, cathode) = (rig.Net(), rig.Net());
        var lever = rig.Lever(anode, position: 1);
        rig.Led(anode, cathode);
        var switched = rig.Button(cathode, rig.Gnd);
        var engine = rig.Load();
        engine.SetControl(switched, 0, 1);
        engine.Advance(10);
        engine.SetControl(switched, 0, 0);

        Assert.Equal(5, engine.Read(cathode).Volts, 5.1);
        Assert.True(engine.Read(cathode).IsFloating);
        Assert.False(engine.Read(anode).IsFloating);

        engine.SetControl(lever, 0, 2);
        engine.Advance(1);
        Assert.True(engine.Read(anode).IsFloating);
        Assert.Equal(Level.High, engine.Read(anode).Level);
        engine.Advance(5000);
        Assert.Equal(Level.Undefined, engine.Read(anode).Level);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void On_random_circuits_current_in_is_current_out_and_every_element_is_on_the_right_side(int series)
    {
        var random = new Random(series);
        for (var circuit = 0; circuit < 100; circuit++)
        {
            var rig = new Rig();
            int[] nets = [rig.Gnd, rig.Vcc, .. rig.Nets(random.Next(2, 9))];
            int Pick() => nets[random.Next(nets.Length)];
            var resistors = new List<(int Id, int A, int B, double Ohms)>();
            var elements = new List<(int Id, int A, int C, double Threshold, double Ohms)>();
            var battery = random.Next(3) == 0;
            if (battery) rig.Add(TestParts.Supply(9), null, rig.Net(), nets[^1]);
            for (var i = random.Next(1, 9); i > 0; i--)
            {
                var (a, b, ohms) = (Pick(), Pick(), Math.Pow(10, random.Next(1, 6)));
                if (a != b) resistors.Add((rig.Resistor(ohms, a, b), a, b, ohms));
            }
            for (var i = random.Next(1, 7); i > 0; i--)
            {
                var (a, c) = (Pick(), Pick());
                var (threshold, ohms) = (0.3 + random.NextDouble() * 3, 1 + random.Next(100));
                var data = TestParts.Led() with { OneWayElements = [new(1, 2, threshold, ohms)] };
                if (a != c) elements.Add((rig.Add(data, null, a, c), a, c, threshold, ohms));
            }

            var engine = rig.Load();

            var volts = nets.Select(net => engine.Read(net)).ToArray();
            double Volts(int net) => volts[Array.IndexOf(nets, net)].Volts;
            bool Held(int net) => !volts[Array.IndexOf(nets, net)].IsFloating;
            var leaving = new double[nets.Length + 2];
            void Flow(int from, int to, double amperes)
            {
                leaving[from] += amperes;
                leaving[to] -= amperes;
            }

            foreach (var (id, a, b, ohms) in resistors)
            {
                var current = engine.ResistorCurrent(id, 0);
                Flow(a, b, current);
                if (Held(a) && Held(b)) Assert.Equal((Volts(a) - Volts(b)) / ohms, current, 1e-9);
            }
            foreach (var (id, a, c, threshold, ohms) in elements)
            {
                var current = engine.Current(id, 0);
                Assert.True(current >= 0);
                Flow(a, c, current);
                if (!Held(a) || !Held(c)) continue;
                var over = Volts(a) - Volts(c) - threshold;
                if (current > 1e-9) Assert.Equal(over / ohms, current, 1e-8);
                else Assert.True(over < 1e-6, $"Circuit {series}/{circuit}: {over} V over the threshold and off.");
            }
            // The rails take what they are given: every other net gives back all it gets.
            foreach (var net in nets.Skip(2))
                Assert.True(Math.Abs(leaving[net]) < 1e-9, $"Circuit {series}/{circuit}, net {net}: {leaving[net]} A.");
        }
    }

    [Theory]
    [InlineData(8)]
    [InlineData(0)]
    public void Where_flipping_every_wrong_element_at_once_would_go_round_one_at_a_time_ends(int passes)
    {
        var rig = new Rig();
        var (a, b, c) = (rig.Net(), rig.Net(), rig.Net());
        int Diode(int anode, int cathode, double volts, double ohms) =>
            rig.Add(TestParts.Led() with { OneWayElements = [new(1, 2, volts, ohms)] }, null, anode, cathode);
        int[] none = [Diode(rig.Vcc, a, 2, 100), Diode(b, a, 2, 100), Diode(c, b, 1, 1), Diode(a, b, 1, 10), Diode(rig.Vcc, c, 0.5, 1000)];

        var engine = rig.Load(options: new EngineOptions { PassesFlippingAll = passes });

        // Nothing leads from these three nets to the ground: no current anywhere, and no element forward of its threshold.
        Assert.All(none, diode => Assert.Equal(0, engine.Current(diode, 0), 1e-8));
    }
}
