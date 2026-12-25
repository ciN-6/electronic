using Electronic.Simulation.Analog;
using Electronic.Simulation.Compilation;

namespace Electronic.Simulation.Power;

/// <summary>
/// Which nets the supplies hold, and at what potential, as the contacts stand (ADR-0017). Worked out at compilation and again
/// when a contact moves or a supply burns, in arrays made once.
/// </summary>
/// <remarks>
/// The nets joined by closed contacts make one vertex, each sound supply an edge. A short is a block (a biconnected component)
/// whose supplies cannot all hold their voltage: blocks and not connected components, so that two boards sharing only their
/// ground do not fall with each other.
/// </remarks>
internal sealed class Rails
{
    private const double Tolerance = 1e-9;

    private readonly CompiledCircuit _circuit;
    private readonly DisjointSet _vertices;
    private readonly Buckets<int> _edges;
    private readonly int[] _discovered, _low, _next, _parentEdge, _stack, _edgeStack, _islandOf;
    private readonly double[] _potential;
    private readonly bool[] _inconsistent;
    private int _order, _depth, _edgeDepth;

    public Rails(CompiledCircuit circuit)
    {
        _circuit = circuit;
        var nets = circuit.Nets.Length;
        var supplies = circuit.Supplies.Length;
        _vertices = new DisjointSet(nets);
        _edges = new Buckets<int>(nets, 2 * supplies);
        _discovered = new int[nets];
        _low = new int[nets];
        _next = new int[nets];
        _parentEdge = new int[nets];
        _stack = new int[nets];
        _islandOf = new int[nets];
        _potential = new double[nets];
        _edgeStack = new int[supplies];
        _inconsistent = new bool[supplies];
    }

    /// <summary>
    /// How many sets of nets joined by sound supplies there are. The first, that of the first sound supply, is the main one:
    /// the host's voltages are counted from the minus terminal of that supply.
    /// </summary>
    public int IslandCount { get; private set; }

    public void Refresh(long now)
    {
        JoinContacts();
        ListEdges();
        FindShorts();
        Hold();

        var supplies = _circuit.Supplies;
        for (var i = 0; i < supplies.Length; i++)
            supplies[i].Overload.Follow(supplies[i].IsShorted && !supplies[i].IsBurnt, now);
    }

    private void JoinContacts()
    {
        _vertices.Reset();
        var contacts = _circuit.Contacts;
        for (var i = 0; i < contacts.Length; i++)
            if (contacts[i].IsClosed)
                _vertices.Union(contacts[i].First.Index, contacts[i].Second.Index);

        var nets = _circuit.Nets;
        for (var n = 0; n < nets.Length; n++)
        {
            nets[n].Vertex = _vertices.Find(n);
            nets[n].Merged = nets[nets[n].Vertex];
        }
    }

    private void ListEdges()
    {
        var supplies = _circuit.Supplies;
        _edges.Clear(_circuit.Nets.Length);
        for (var i = 0; i < supplies.Length; i++)
        {
            supplies[i].IsShorted = false;
            _inconsistent[i] = false;
            if (supplies[i].IsBurnt) continue;
            _edges.Count(supplies[i].Plus.Vertex);
            _edges.Count(supplies[i].Minus.Vertex);
        }
        _edges.Open();
        for (var i = 0; i < supplies.Length; i++)
        {
            if (supplies[i].IsBurnt) continue;
            _edges.Add(supplies[i].Plus.Vertex, i);
            _edges.Add(supplies[i].Minus.Vertex, i);
        }
    }

    /// <summary>Tarjan's walk by edges. A block is sound only if every cycle in it sums to nothing.</summary>
    private void FindShorts()
    {
        var supplies = _circuit.Supplies;
        Array.Clear(_discovered);
        _order = 0;
        _edgeDepth = 0;
        for (var root = 0; root < supplies.Length; root++)
        {
            if (supplies[root].IsBurnt) continue;
            var start = supplies[root].Minus.Vertex;
            if (_discovered[start] != 0) continue;
            _depth = 0;
            Enter(start, -1, 0);
            while (_depth > 0)
                Step();
        }
    }

    private void Enter(int vertex, int edge, double potential)
    {
        _discovered[vertex] = _low[vertex] = ++_order;
        _next[vertex] = 0;
        _parentEdge[vertex] = edge;
        _potential[vertex] = potential;
        _stack[_depth++] = vertex;
    }

    private void Step()
    {
        var supplies = _circuit.Supplies;
        var vertex = _stack[_depth - 1];
        var edges = _edges[vertex];
        if (_next[vertex] < edges.Length)
        {
            var edge = edges[_next[vertex]++];
            if (edge == _parentEdge[vertex]) return;
            var supply = supplies[edge];
            var plus = supply.Plus.Vertex;
            var minus = supply.Minus.Vertex;
            if (plus == minus)
            {
                supply.IsShorted = true;
                return;
            }
            var other = vertex == plus ? minus : plus;
            var across = _potential[vertex] + (vertex == minus ? supply.Volts : -supply.Volts);
            if (_discovered[other] == 0)
            {
                _edgeStack[_edgeDepth++] = edge;
                Enter(other, edge, across);
            }
            else if (_discovered[other] < _discovered[vertex])
            {
                _edgeStack[_edgeDepth++] = edge;
                _inconsistent[edge] = Math.Abs(across - _potential[other]) > Tolerance;
                _low[vertex] = Math.Min(_low[vertex], _discovered[other]);
            }
            return;
        }

        if (--_depth == 0) return;
        var parent = _stack[_depth - 1];
        _low[parent] = Math.Min(_low[parent], _low[vertex]);
        if (_low[vertex] >= _discovered[parent])
            CloseBlock(_parentEdge[vertex]);
    }

    private void CloseBlock(int firstEdge)
    {
        var bottom = _edgeDepth - 1;
        while (_edgeStack[bottom] != firstEdge)
            bottom--;

        var shorted = false;
        for (var i = bottom; i < _edgeDepth; i++)
            shorted |= _inconsistent[_edgeStack[i]];
        for (var i = bottom; i < _edgeDepth; i++)
            _circuit.Supplies[_edgeStack[i]].IsShorted |= shorted;
        _edgeDepth = bottom;
    }

    private void Hold()
    {
        var supplies = _circuit.Supplies;
        Array.Fill(_islandOf, -1);
        IslandCount = 0;
        for (var i = 0; i < supplies.Length; i++)
        {
            if (supplies[i].IsBurnt || supplies[i].IsShorted) continue;
            var start = supplies[i].Minus.Vertex;
            if (_islandOf[start] >= 0) continue;
            Spread(start, IslandCount++);
        }

        var nets = _circuit.Nets;
        for (var n = 0; n < nets.Length; n++)
        {
            var net = nets[n];
            net.Island = _islandOf[net.Vertex];
            net.IsHeld = net.Island >= 0;
            net.Potential = net.IsHeld ? _potential[net.Vertex] : 0;
        }
    }

    private void Spread(int start, int island)
    {
        var supplies = _circuit.Supplies;
        _islandOf[start] = island;
        _potential[start] = 0;
        _stack[0] = start;
        var count = 1;
        while (count > 0)
        {
            var vertex = _stack[--count];
            var edges = _edges[vertex];
            for (var i = 0; i < edges.Length; i++)
            {
                var supply = supplies[edges[i]];
                if (supply.IsShorted) continue;
                var isMinus = supply.Minus.Vertex == vertex;
                var other = isMinus ? supply.Plus.Vertex : supply.Minus.Vertex;
                if (_islandOf[other] >= 0) continue;
                _islandOf[other] = island;
                _potential[other] = _potential[vertex] + (isMinus ? supply.Volts : -supply.Volts);
                _stack[count++] = other;
            }
        }
    }
}
