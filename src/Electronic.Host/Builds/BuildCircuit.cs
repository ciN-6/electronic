using Electronic.Contract;
using Electronic.Contract.Chips;
using Electronic.Simulation;

namespace Electronic.Host.Builds;

/// <summary>
/// The circuit a build makes: union-find over the holes that are one piece of metal, the pins planted in them, the wires
/// and the pins a part joins inside itself. Contacts, resistors and elements join nothing: the engine sees to them. A part
/// with no pin, such as a board or a wire, is no part of the circuit.
/// </summary>
/// <remarks>Brought over from CompiledCircuit.cs in V1 (6502-builder, c25b817).</remarks>
internal static class BuildCircuit
{
    private const int NoNet = -1;

    /// <param name="parts">The data of the parts, by id.</param>
    /// <param name="chip">The chip of a placed part that has pins, by its id.</param>
    public static Circuit From(BuildState build, IReadOnlyDictionary<string, PartData> parts, Func<int, IChip?> chip)
    {
        var data = build.Parts.ToDictionary(part => part.Id, part => parts[part.PartId]);
        var nodes = new Nodes();

        foreach (var part in build.Parts)
        {
            foreach (var pin in part.Pins)
                nodes.Union(Pin(part.Id, pin.Pin), Hole(pin.HolderId, pin.Hole));
            foreach (var pair in data[part.Id].Joined)
                nodes.Union(Pin(part.Id, pair.First), Pin(part.Id, pair.Second));
        }

        foreach (var wire in build.Wires)
            nodes.Union(Plug(wire.From), Plug(wire.To));

        // Numbered in the order of parts and pins, so that the same build always gives the same nets; only a pin makes one.
        var nets = new Dictionary<int, int>();
        var circuit = new List<CircuitPart>(build.Parts.Count);
        foreach (var part in build.Parts)
        {
            var own = data[part.Id];
            if (own.Pins.Count == 0)
                continue;

            var netOfPin = new Dictionary<int, int>(own.Pins.Count);
            foreach (var pin in own.Pins)
            {
                var root = nodes.Find(Pin(part.Id, pin.Number));
                if (!nets.TryGetValue(root, out var net))
                    nets.Add(root, net = nets.Count);
                netOfPin.Add(pin.Number, net);
            }

            circuit.Add(new(part.Id, own.Electrical, chip(part.Id), netOfPin)
            {
                Controls = part.Controls,
                BurntElements = part.BurntElements,
                BurntSupplies = part.BurntSupplies,
                IsChipBurnt = part.IsChipBurnt,
            });
        }

        return new(nets.Count, circuit);

        Node Plug(PlugPoint plug) => plug.Hole is { } hole ? Hole(plug.PartId, hole) : Pin(plug.PartId, plug.Pin);

        // A hole stands for the piece of metal of its group.
        Node Hole(int partId, string hole) => new(partId, data[partId].FindHole(hole)!.Group, IsPin: false);

        static Node Pin(int partId, int pin) => new(partId, pin, IsPin: true);
    }

    /// <summary>A pin, or a piece of metal of a board.</summary>
    private readonly record struct Node(int PartId, int Number, bool IsPin);

    /// <summary>Union-find over the nodes met.</summary>
    private sealed class Nodes
    {
        private readonly Dictionary<Node, int> _index = [];
        private readonly List<int> _parent = [];

        public int Find(Node node)
        {
            if (!_index.TryGetValue(node, out var i))
            {
                _index.Add(node, i = _parent.Count);
                _parent.Add(NoNet);
            }

            return Root(i);
        }

        public void Union(Node first, Node second)
        {
            var (a, b) = (Find(first), Find(second));
            if (a != b)
                _parent[b] = a;
        }

        private int Root(int i)
        {
            while (_parent[i] != NoNet)
            {
                // Halves the path on the way.
                if (_parent[_parent[i]] != NoNet)
                    _parent[i] = _parent[_parent[i]];
                i = _parent[i];
            }

            return i;
        }
    }
}
