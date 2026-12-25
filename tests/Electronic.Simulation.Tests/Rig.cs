using Electronic.Contract.Chips;
using Electronic.Contract.Electrical;

namespace Electronic.Simulation.Tests;

/// <summary>Wires a circuit part by part, pins by their nets. It starts with a 5 V supply between <see cref="Vcc"/> and <see cref="Gnd"/>.</summary>
internal sealed class Rig
{
    private int _nets;

    public Rig(bool powered = true)
    {
        Gnd = Net();
        Vcc = Net();
        if (powered) Supply = Add(TestParts.Supply(5), null, Vcc, Gnd);
    }

    public int Gnd { get; }
    public int Vcc { get; }
    public int Supply { get; }
    public List<CircuitPart> Parts { get; } = [];

    public int Net() => _nets++;

    public int[] Nets(int count) => [.. Enumerable.Range(0, count).Select(_ => Net())];

    /// <summary>A part whose pins 1, 2... are on these nets, −1 for a pin joined to nothing.</summary>
    public int Add(ElectricalData data, IChip? chip, params int[] nets)
    {
        var id = Parts.Count == 0 ? 1 : Parts.Max(part => part.Id) + 1;
        var netOfPin = nets.Select((net, i) => (Pin: i + 1, Net: net)).Where(x => x.Net >= 0).ToDictionary(x => x.Pin, x => x.Net);
        Parts.Add(new CircuitPart(id, data, chip, netOfPin));
        return id;
    }

    public int Resistor(double ohms, int first, int second) => Add(TestParts.Resistor(ohms), null, first, second);

    public int Led(int anode, int cathode) => Add(TestParts.Led(), null, anode, cathode);

    public int Button(int first, int second) => Add(TestParts.Button(), null, first, second);

    /// <summary>A chip on <paramref name="inputs"/> then <paramref name="outputs"/>, fed by the rig's supply.</summary>
    public int Chip(IChip chip, int[] inputs, int[] outputs, double outputOhms = 50, Thresholds? thresholds = null) =>
        Add(TestParts.Chip(inputs.Length, outputs.Length, outputOhms, thresholds), chip, [.. inputs, .. outputs, Vcc, Gnd]);

    /// <summary>A chip driving one net, as its only pin.</summary>
    public int Drive(IChip chip, int net, double outputOhms = 50) => Chip(chip, [], [net], outputOhms);

    /// <summary>A lever on a net: 0, 1, or 2 for released.</summary>
    public int Lever(int net, int position = 2, double outputOhms = 50)
    {
        var id = Drive(new Lever(), net, outputOhms);
        Controls(id, position);
        return id;
    }

    public Probe Probe(int net, WakeOn wake = WakeOn.Change, int delay = 0)
    {
        var probe = new Probe(1, wake, delay);
        Chip(probe, [net], []);
        return probe;
    }

    /// <summary>Gives a part this many controls, set so. Its data stays the same instance when it has that many already.</summary>
    public void Controls(int id, params int[] values) =>
        With(id, part => part with
        {
            Data = part.Data.ControlCount == values.Length ? part.Data : part.Data with { ControlCount = values.Length },
            Controls = values,
        });

    public void With(int id, Func<CircuitPart, CircuitPart> change)
    {
        var index = Parts.FindIndex(part => part.Id == id);
        Parts[index] = change(Parts[index]);
    }

    public void Remove(int id) => Parts.RemoveAll(part => part.Id == id);

    public Circuit Build() => new(_nets, [.. Parts]);

    public SimulationEngine Load(ulong seed = 1, EngineOptions? options = null)
    {
        var engine = new SimulationEngine(seed, options ?? new EngineOptions());
        engine.Load(Build());
        return engine;
    }
}
