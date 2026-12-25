using Electronic.Simulation.Compilation;
using Electronic.Simulation.Nets;
using Electronic.Simulation.Parts;
using Electronic.Simulation.Power;

namespace Electronic.Simulation.Analog;

/// <summary>
/// The solved nets cut into independent groups, made again at each refresh of the rails. Resistors, one-way elements, contacts
/// and outputs join nets; the rails of the main island do not, being known. All that touches another island is one group,
/// since its potential from the main one is an unknown they share.
/// </summary>
internal sealed class SolverGroups
{
    private readonly CompiledCircuit _circuit;
    private readonly DisjointSet _union;
    private readonly int[] _groupOfRoot, _groupOfResistor, _dirty;
    private readonly Buckets<ResistorState> _resistors;
    private readonly Buckets<ElementState> _elements;
    private readonly Buckets<PinState> _drivers;
    private readonly Buckets<View> _views;
    private readonly bool[] _isDirty;
    private int _dirtyCount;

    public SolverGroups(CompiledCircuit circuit)
    {
        _circuit = circuit;
        var nodes = circuit.Nets.Length + circuit.Supplies.Length + 1;
        var groups = nodes + circuit.Resistors.Length + circuit.Elements.Length;
        var views = circuit.Nets.Sum(net => 1 + net.Readers.Length);
        _union = new DisjointSet(nodes);
        _groupOfRoot = new int[nodes];
        _groupOfResistor = new int[circuit.Resistors.Length];
        _resistors = new Buckets<ResistorState>(groups, circuit.Resistors.Length);
        _elements = new Buckets<ElementState>(groups, circuit.Elements.Length);
        _drivers = new Buckets<PinState>(groups, circuit.Nets.Sum(net => net.Drivers.Length));
        _views = new Buckets<View>(groups, views);
        _isDirty = new bool[groups];
        _dirty = new int[groups];
    }

    public int Count { get; private set; }

    public ReadOnlySpan<ResistorState> Resistors(int group) => _resistors[group];
    public ReadOnlySpan<ElementState> Elements(int group) => _elements[group];
    public ReadOnlySpan<PinState> Drivers(int group) => _drivers[group];

    /// <summary>The views the group's solution is read through.</summary>
    public ReadOnlySpan<View> Views(int group) => _views[group];

    /// <summary>The unknown a net's voltage stands on: −1 when known, on the main island.</summary>
    public int NodeOf(Net net) =>
        !net.IsHeld ? net.Vertex : net.Island == 0 ? -1 : _circuit.Nets.Length + net.Island;

    public void Build(Rails rails, long now)
    {
        MarkOpen(now);
        Join(rails.IslandCount);
        Name();

        _resistors.Clear(Count);
        _elements.Clear(Count);
        _drivers.Clear(Count);
        _views.Clear(Count);
        Fill(counting: true);
        _resistors.Open();
        _elements.Open();
        _drivers.Open();
        _views.Open();
        Fill(counting: false);
        ClearDirty();
    }

    private void MarkOpen(long now)
    {
        var elements = _circuit.Elements;
        for (var i = 0; i < elements.Length; i++)
        {
            var element = elements[i];
            element.IsOpen = element.IsBurnt || element.Anode is null
                || DigitalNets.IsDeadRail(element.Anode) || DigitalNets.IsDeadRail(element.Cathode!);
            element.Group = -1;
            if (!element.IsOpen) continue;
            element.IsOn = false;
            element.Follow(0, now);
        }
    }

    private void Join(int islands)
    {
        _union.Reset();
        var nets = _circuit.Nets;
        for (var n = 0; n < nets.Length; n++)
        {
            var net = nets[n];
            net.Group = -1;
            if (net.Path == NetPath.Solver) _union.Union(n, NodeOf(net));
        }

        var resistors = _circuit.Resistors;
        for (var i = 0; i < resistors.Length; i++)
            if (resistors[i].Role == ResistorRole.Solved)
                Union(NodeOf(resistors[i].First!), NodeOf(resistors[i].Second!));

        var elements = _circuit.Elements;
        for (var i = 0; i < elements.Length; i++)
            if (!elements[i].IsOpen)
                Union(NodeOf(elements[i].Anode!), NodeOf(elements[i].Cathode!));

        for (var n = 0; n < nets.Length; n++)
        {
            var net = nets[n];
            var node = NodeOf(net);
            if (net.Path == NetPath.Solver)
            {
                var drivers = net.Drivers;
                for (var i = 0; i < drivers.Length; i++)
                {
                    var chip = drivers[i].Group.Chip;
                    if (chip.IsOn && chip.Island > 0) Union(node, nets.Length + chip.Island);
                }
                var readers = net.Readers;
                for (var i = 0; i < readers.Length; i++)
                    if (readers[i].Ground is { IsHeld: true, Island: > 0 } ground)
                        Union(node, nets.Length + ground.Island);
            }
        }
    }

    private void Union(int first, int second)
    {
        if (first >= 0 && second >= 0) _union.Union(first, second);
    }

    private int GroupOfNode(int node)
    {
        var root = _union.Find(node);
        if (_groupOfRoot[root] < 0) _groupOfRoot[root] = Count++;
        return _groupOfRoot[root];
    }

    /// <summary>Numbers the groups, in the order of the nets; what lies between two known rails is a group of its own.</summary>
    private void Name()
    {
        Array.Fill(_groupOfRoot, -1);
        Count = 0;
        var nets = _circuit.Nets;
        for (var n = 0; n < nets.Length; n++)
            if (nets[n].Path == NetPath.Solver)
                nets[n].Group = GroupOfNode(NodeOf(nets[n]));

        var resistors = _circuit.Resistors;
        for (var i = 0; i < resistors.Length; i++)
            _groupOfResistor[i] = resistors[i].Role == ResistorRole.Solved ? GroupOfItem(resistors[i].First!, resistors[i].Second!) : -1;

        var elements = _circuit.Elements;
        for (var i = 0; i < elements.Length; i++)
            if (!elements[i].IsOpen)
                elements[i].Group = GroupOfItem(elements[i].Anode!, elements[i].Cathode!);

        // A rail of the main island read from another island's ground: that island's group reads it.
        for (var n = 0; n < nets.Length; n++)
        {
            var readers = nets[n].Readers;
            for (var i = 0; i < readers.Length; i++)
                if (ReadFromAfar(nets[n], readers[i]))
                    GroupOfNode(nets.Length + readers[i].Ground!.Island);
        }
    }

    private int GroupOfItem(Net first, Net second)
    {
        var node = NodeOf(first);
        if (node < 0) node = NodeOf(second);
        return node < 0 ? Count++ : GroupOfNode(node);
    }

    private static bool ReadFromAfar(Net net, View reader) => net.Path == NetPath.Fixed && reader.Ground is { IsHeld: true, Island: > 0 };

    private void Fill(bool counting)
    {
        var resistors = _circuit.Resistors;
        for (var i = 0; i < resistors.Length; i++)
            if (_groupOfResistor[i] >= 0)
                Put(_resistors, _groupOfResistor[i], resistors[i], counting);

        var elements = _circuit.Elements;
        for (var i = 0; i < elements.Length; i++)
            if (!elements[i].IsOpen)
                Put(_elements, elements[i].Group, elements[i], counting);

        var nets = _circuit.Nets;
        for (var n = 0; n < nets.Length; n++)
        {
            var net = nets[n];
            var readers = net.Readers;
            if (net.Path == NetPath.Solver)
            {
                var drivers = net.Drivers;
                for (var i = 0; i < drivers.Length; i++)
                    if (drivers[i].Group.Chip.IsOn)
                        Put(_drivers, net.Group, drivers[i], counting);
                Put(_views, net.Group, net.Host, counting);
                for (var i = 0; i < readers.Length; i++)
                    Put(_views, net.Group, readers[i], counting);
            }
            else
            {
                for (var i = 0; i < readers.Length; i++)
                    if (ReadFromAfar(net, readers[i]))
                        Put(_views, GroupOfNode(nets.Length + readers[i].Ground!.Island), readers[i], counting);
            }
        }
    }

    private static void Put<T>(Buckets<T> buckets, int group, T item, bool counting)
    {
        if (counting) buckets.Count(group);
        else buckets.Add(group, item);
    }

    public void MarkDirty(int group)
    {
        if (group < 0 || _isDirty[group]) return;
        _isDirty[group] = true;
        _dirty[_dirtyCount++] = group;
    }

    public ReadOnlySpan<int> Dirty => new(_dirty, 0, _dirtyCount);

    public void ClearDirty()
    {
        for (var i = 0; i < _dirtyCount; i++)
            _isDirty[_dirty[i]] = false;
        _dirtyCount = 0;
    }
}
