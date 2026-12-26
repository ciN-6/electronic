using Electronic.Contract;
using Electronic.Contract.Chips;
using Electronic.Simulation;

namespace Core.Tests;

/// <summary>A small circuit for the engine, made of parts of <c>core</c> wired pin by pin.</summary>
internal sealed class TestCircuit
{
    private readonly List<CircuitPart> _parts = [];
    private int _nets;

    public int Net() => _nets++;

    public int[] Nets(int count) => [.. Enumerable.Range(0, count).Select(_ => Net())];

    /// <summary>Places a part, its pins on these nets by their numbers. A pin left out is joined to nothing.</summary>
    public int Add(string part, IChip? chip, params (int Pin, int Net)[] wiring) => Add(CoreParts.Data(part), chip, wiring);

    public int Add(PartData data, IChip? chip, params (int Pin, int Net)[] wiring)
    {
        var id = _parts.Count + 1;
        _parts.Add(new CircuitPart(id, data.Electrical, chip, wiring.ToDictionary(x => x.Pin, x => x.Net)));
        return id;
    }

    /// <summary>A power module between two nets.</summary>
    public int Supply(int plus, int ground) => Add("power-module", null, (1, plus), (2, ground));

    public int Resistor(string part, int first, int second) => Add(part, null, (1, first), (2, second));

    public SimulationEngine Load(ulong seed = 1)
    {
        var engine = new SimulationEngine(seed);
        engine.Load(new Circuit(_nets, [.. _parts]));
        return engine;
    }
}
