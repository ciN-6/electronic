using Electronic.Simulation.Compilation;
using Electronic.Simulation.Nets;
using Electronic.Simulation.Parts;
using Electronic.Simulation.Power;

namespace Electronic.Simulation.Analog;

/// <summary>
/// Nodal analysis of one group, without time steps (ADR-0028): resistances, fixed voltages and one-way elements. Then what
/// conducts says what holds each net, from each ground that reads it. Everything is made once, for the largest group there can
/// be.
/// </summary>
internal sealed class Solver
{
    /// <summary>Above this an element passes a current that holds a net.</summary>
    private const double Conducting = 1e-9;

    private const double RegimeTolerance = 1e-12;
    private const int MaxPasses = 10_000;

    private readonly CompiledCircuit _circuit;
    private readonly SolverGroups _groups;
    private readonly Rails _rails;
    private readonly int _passesFlippingAll;

    // The unknowns of the group being solved, by node.
    private readonly int[] _unknownOfNode, _unknownStamp, _joinedStamp;
    private readonly DisjointSet _anchored, _joined;
    private readonly int _size;
    private int _stamp, _unknowns;
    private long _now;
    private readonly double[] _matrix, _right, _solution;

    // Its conductances: from a to b flows g × (Va − Vb − threshold), V being an unknown plus an offset.
    private readonly Term[] _terms;
    private int _termCount;

    private struct Term
    {
        public int From, To;
        public double FromOffset, ToOffset, Conductance, Threshold;
        public ResistorState? Resistor;
        public ElementState? Element;
        public Net FromNet, ToNet;
        public bool IsOn;
    }

    public Solver(CompiledCircuit circuit, SolverGroups groups, Rails rails, int passesFlippingAll)
    {
        _passesFlippingAll = passesFlippingAll;
        _circuit = circuit;
        _groups = groups;
        _rails = rails;
        var nodes = circuit.Nets.Length + circuit.Supplies.Length + 1;
        // With one supply at most there is no other island, so only a solved net or a rail can be unknown. The matrix grows
        // with the square of this: sized by all the nets, it would be large for nothing.
        var unknowns = circuit.Supplies.Length > 1 ? nodes : circuit.Nets.Count(net => net.IsSolved || net.IsRail);
        _unknownOfNode = new int[nodes];
        _unknownStamp = new int[nodes];
        _joinedStamp = new int[nodes];
        _joined = new DisjointSet(nodes);
        _anchored = new DisjointSet(unknowns + 1);
        _size = unknowns;
        _matrix = new double[unknowns * unknowns];
        _right = new double[unknowns];
        _solution = new double[unknowns];
        _terms = new Term[circuit.Resistors.Length + circuit.Elements.Length + circuit.Nets.Sum(net => net.Drivers.Length)];
    }

    /// <summary>A solution has moved the instant an element burns out; whoever looks for the next one lowers it.</summary>
    public bool BurnsMoved { get; set; }

    public void Solve(int group, long now)
    {
        _now = now;
        _stamp++;
        _unknowns = 0;
        _termCount = 0;
        Collect(group);
        SettleRegimes();
        ReadCurrents(now);
        ReadViews(group);
    }

    private void Collect(int group)
    {
        foreach (var resistor in _groups.Resistors(group))
            Add(resistor.First!, resistor.Second!, resistor.Conductance, 0, true, resistor, null);

        foreach (var driver in _groups.Drivers(group))
        {
            var pins = driver.Group;
            if ((pins.Driven >> driver.Index & 1) == 0) continue;
            var rail = (pins.Value >> driver.Index & 1) != 0 ? pins.Chip.PowerNets[0] : pins.Chip.GroundNets[0];
            Add(driver.Net, rail, driver.OutputConductance, 0, true, null, null);
        }

        foreach (var element in _groups.Elements(group))
            if (!element.IsBurnt) // burnt since the groups were made: open
                Add(element.Anode, element.Cathode, element.Conductance, element.Data.ThresholdVolts, element.IsOn, null, element);

        foreach (var view in _groups.Views(group))
            Map(view.Net, out _);
    }

    private void Add(Net from, Net to, double conductance, double threshold, bool isOn, ResistorState? resistor, ElementState? element)
    {
        var a = Map(from, out var fromOffset);
        var b = Map(to, out var toOffset);
        _terms[_termCount++] = new Term
        {
            From = a,
            To = b,
            FromOffset = fromOffset,
            ToOffset = toOffset,
            Conductance = conductance,
            Threshold = threshold,
            IsOn = isOn,
            Resistor = resistor,
            Element = element,
            FromNet = from,
            ToNet = to,
        };
    }

    /// <summary>The unknown a net's voltage stands on, −1 when it is known, and what it adds to it.</summary>
    private int Map(Net net, out double offset)
    {
        offset = net.IsHeld ? net.Potential : 0;
        var node = _groups.NodeOf(net);
        if (node < 0) return -1;
        if (_unknownStamp[node] != _stamp)
        {
            _unknownStamp[node] = _stamp;
            _unknownOfNode[node] = _unknowns++;
        }
        return _unknownOfNode[node];
    }

    /// <summary>
    /// Finds which elements are on: from the last solution, all wrong ones are flipped together for a few passes, then only the
    /// first (Murty's rule, which always ends for such a matrix).
    /// </summary>
    private void SettleRegimes()
    {
        for (var pass = 0; ; pass++)
        {
            SolveLinear();
            var wrong = false;
            for (var i = 0; i < _termCount; i++)
            {
                ref var term = ref _terms[i];
                if (term.Element is null) continue;
                var over = Potential(term.From, term.FromOffset) - Potential(term.To, term.ToOffset) - term.Threshold;
                if (term.IsOn ? over >= -RegimeTolerance : over <= RegimeTolerance) continue;
                term.IsOn = !term.IsOn;
                wrong = true;
                if (pass >= _passesFlippingAll) break;
            }
            if (!wrong || pass >= MaxPasses) return;
        }
    }

    private double Potential(int unknown, double offset) => unknown < 0 ? offset : _solution[unknown] + offset;

    private void SolveLinear()
    {
        var n = _unknowns;
        for (var row = 0; row < n; row++)
        {
            Array.Clear(_matrix, row * _size, n);
            _right[row] = 0;
        }

        var known = n;
        for (var i = 0; i <= n; i++)
            _anchored.Reset(i);
        for (var i = 0; i < _termCount; i++)
        {
            ref var term = ref _terms[i];
            var (a, b) = (term.From, term.To);
            if (!term.IsOn || a == b) continue;
            _anchored.Union(a < 0 ? known : a, b < 0 ? known : b);
            var g = term.Conductance;
            var offset = g * (term.FromOffset - term.ToOffset - term.Threshold);
            if (a >= 0)
            {
                _matrix[a * _size + a] += g;
                _right[a] -= offset;
            }
            if (b >= 0)
            {
                _matrix[b * _size + b] += g;
                _right[b] += offset;
            }
            if (a >= 0 && b >= 0)
            {
                _matrix[a * _size + b] -= g;
                _matrix[b * _size + a] -= g;
            }
        }

        // What nothing joins to a known voltage would leave the matrix singular: one point of each such piece is put at 0.
        // No current flows there to it, so this is the limit of a vanishing leak to 0, without its rounding.
        for (var u = 0; u < n; u++)
            if (_anchored.Find(u) == u && _anchored.Find(known) != u)
                _matrix[u * _size + u] += 1;

        Eliminate(n);
    }

    /// <summary>Gaussian elimination without pivoting: the matrix is symmetric positive definite.</summary>
    private void Eliminate(int n)
    {
        for (var k = 0; k < n; k++)
        {
            var pivot = _matrix[k * _size + k];
            for (var i = k + 1; i < n; i++)
            {
                var factor = _matrix[i * _size + k] / pivot;
                if (factor == 0) continue;
                for (var j = k + 1; j < n; j++)
                    _matrix[i * _size + j] -= factor * _matrix[k * _size + j];
                _right[i] -= factor * _right[k];
            }
        }
        for (var i = n - 1; i >= 0; i--)
        {
            var sum = _right[i];
            for (var j = i + 1; j < n; j++)
                sum -= _matrix[i * _size + j] * _solution[j];
            _solution[i] = sum / _matrix[i * _size + i];
        }
    }

    private void ReadCurrents(long now)
    {
        for (var i = 0; i < _termCount; i++)
        {
            ref var term = ref _terms[i];
            var current = term.IsOn
                ? term.Conductance * (Potential(term.From, term.FromOffset) - Potential(term.To, term.ToOffset) - term.Threshold)
                : 0;
            if (term.Resistor is { } resistor) resistor.Current = current;
            if (term.Element is not { } element) continue;
            element.IsOn = term.IsOn;
            BurnsMoved |= element.Follow(Math.Max(0, current), now);
        }
    }

    /// <summary>
    /// Resistances, driving outputs and elements that pass current join what they touch, as do the nets of one island; contacts
    /// have joined theirs already. A view holds its net when that joins it to its ground.
    /// </summary>
    private void ReadViews(int group)
    {
        for (var i = 0; i < _termCount; i++)
        {
            ref var term = ref _terms[i];
            if (term.Element is { } element && element.Current <= Conducting) continue;
            _joined.Union(Joined(term.FromNet), Joined(term.ToNet));
        }

        foreach (var view in _groups.Views(group))
        {
            var net = view.Net;
            var node = _joined.Find(Joined(net));
            var potential = PotentialOf(net);
            var ground = view.Ground;
            bool isHeld;
            if (ground is null)
                isHeld = _rails.IslandCount > 0 && node == _joined.Find(Touch(_circuit.Nets.Length));
            else
            {
                isHeld = node == _joined.Find(Joined(ground));
                if (isHeld) potential -= PotentialOf(ground);
            }

            if (isHeld) view.Hold(potential);
            else view.Release(_now);
        }
    }

    private double PotentialOf(Net net)
    {
        var node = _groups.NodeOf(net);
        var offset = net.IsHeld ? net.Potential : 0;
        return node < 0 || _unknownStamp[node] != _stamp ? offset : _solution[_unknownOfNode[node]] + offset;
    }

    private int Joined(Net net) => Touch(net.IsHeld ? _circuit.Nets.Length + net.Island : net.Vertex);

    private int Touch(int node)
    {
        if (_joinedStamp[node] != _stamp)
        {
            _joinedStamp[node] = _stamp;
            _joined.Reset(node);
        }
        return node;
    }
}
