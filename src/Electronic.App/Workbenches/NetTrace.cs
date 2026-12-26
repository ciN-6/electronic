using System.Globalization;
using Electronic.Contract;
using Electronic.Host.Builds;

namespace Electronic.App.Workbenches;

/// <summary>A pin of the Net trace.</summary>
/// <param name="At">Where it is.</param>
/// <param name="Name">Its name on the datasheet, never translated; empty when its number says all.</param>
internal sealed record NetTracePin(PaintPoint At, string Name);

/// <summary>What the workbench shows of a Net, in thousandths of an inch.</summary>
/// <param name="Wires">The path of each wire of the Net, along its curve.</param>
/// <param name="Holes">Where each hole of the Net is.</param>
/// <param name="Pins">Each pin of the Net.</param>
internal sealed record NetTrace(
    IReadOnlyList<IReadOnlyList<PaintPoint>> Wires, IReadOnlyList<PaintPoint> Holes, IReadOnlyList<NetTracePin> Pins)
{
    public static NetTrace None { get; } = new([], [], []);

    public bool IsEmpty => Wires.Count == 0 && Holes.Count == 0 && Pins.Count == 0;
}

/// <summary>
/// The Nets of a build as it is laid out, power on or off: the holes of one piece of metal, the pins planted in them, the
/// wires, the pins a part joins inside itself and those a closed control joins. A resistor or an LED joins nothing. The
/// host's compiled circuit leaves the controls to the engine, which only runs with the power on: this is the view's own.
/// </summary>
/// <remarks>Brought over from WorkbenchViewModel.cs and CompiledCircuit.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class NetTopology
{
    private readonly Dictionary<Node, Node> _parent = [];
    private readonly HashSet<Node> _withPins = [];

    public NetTopology(WorkbenchLayout layout)
    {
        Layout = layout;
        foreach (var part in layout.Parts)
        {
            foreach (var pin in part.Part.Pins)
            {
                if (layout.Part(pin.HolderId)?.Data.FindHole(pin.Hole) is { } hole)
                    Union(Pin(part.Part.Id, pin.Pin), Metal(pin.HolderId, hole.Group));
            }

            foreach (var pair in part.Data.Joined)
                Union(Pin(part.Part.Id, pair.First), Pin(part.Part.Id, pair.Second));
            foreach (var contact in part.Data.Electrical.Contacts)
            {
                if (part.Controls[contact.Control] == contact.ClosedAt)
                    Union(Pin(part.Part.Id, contact.FirstPin), Pin(part.Part.Id, contact.SecondPin));
            }
        }

        foreach (var wire in layout.Wires)
            Union(Plug(wire.Wire.From), Plug(wire.Wire.To));

        foreach (var part in layout.Parts)
        {
            for (var pin = 1; pin <= part.Pins.Count; pin++)
                _withPins.Add(Root(Pin(part.Part.Id, pin)));
        }
    }

    public WorkbenchLayout Layout { get; }

    /// <summary>
    /// The Net of the wire, hole or pin at a point, a wire first as it is drawn over the holes. A body, bare table or a
    /// Net with no pin on it shows nothing.
    /// </summary>
    public NetTrace TraceAt(PaintPoint at)
    {
        if (NodeAt(at) is not { } node)
            return NetTrace.None;
        var net = Root(node);
        if (!_withPins.Contains(net))
            return NetTrace.None;

        List<IReadOnlyList<PaintPoint>> wires =
            [.. Layout.Wires.Where(wire => Root(Plug(wire.Wire.From)) == net).Select(wire => wire.Curve.Samples)];
        List<PaintPoint> holes =
            [.. Layout.Holes.Where(hole => Root(Metal(hole.HolderId, hole.Group)) == net).Select(hole => hole.At)];
        List<NetTracePin> pins = [];
        foreach (var part in Layout.Parts)
        {
            for (var pin = 1; pin <= part.Pins.Count; pin++)
            {
                if (Root(Pin(part.Part.Id, pin)) != net)
                    continue;
                // A pin known by its number alone, such as a resistor's, has no name worth writing.
                var name = part.Data.Pins[pin - 1].Name;
                pins.Add(new(part.Pins[pin - 1], name == pin.ToString(CultureInfo.InvariantCulture) ? "" : name));
            }
        }

        return new(wires, holes, pins);
    }

    private Node? NodeAt(PaintPoint at)
    {
        for (var i = Layout.Wires.Count - 1; i >= 0; i--)
        {
            if (Layout.Wires[i].Curve.DistanceTo(at) <= WorkbenchLayout.WireReachMils)
                return Plug(Layout.Wires[i].Wire.From);
        }

        return Layout.ConnectionAt(at) is { } connection ? Plug(connection.Point) : null;
    }

    // A hole stands for the piece of metal of its group.
    private Node Plug(PlugPoint plug) =>
        plug.Hole is { } hole && Layout.Part(plug.PartId)?.Data.FindHole(hole) is { } found
            ? Metal(plug.PartId, found.Group)
            : Pin(plug.PartId, plug.Pin);

    private static Node Pin(int partId, int pin) => new(partId, pin, IsPin: true);

    private static Node Metal(int partId, int group) => new(partId, group, IsPin: false);

    private Node Root(Node node)
    {
        while (_parent.TryGetValue(node, out var parent))
        {
            // Halves the path on the way.
            if (_parent.TryGetValue(parent, out var above))
                _parent[node] = parent = above;
            node = parent;
        }

        return node;
    }

    private void Union(Node first, Node second)
    {
        var (a, b) = (Root(first), Root(second));
        if (a != b)
            _parent[b] = a;
    }

    /// <summary>A pin, or a piece of metal of a board.</summary>
    private readonly record struct Node(int PartId, int Number, bool IsPin);
}
