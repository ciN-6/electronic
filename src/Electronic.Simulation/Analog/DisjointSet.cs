namespace Electronic.Simulation.Analog;

/// <summary>Union-find over the numbers 0 to size − 1.</summary>
internal sealed class DisjointSet
{
    private readonly int[] _parent;

    public DisjointSet(int size)
    {
        _parent = new int[size];
        Reset();
    }

    public void Reset()
    {
        for (var i = 0; i < _parent.Length; i++)
            _parent[i] = i;
    }

    public void Reset(int node) => _parent[node] = node;

    public int Find(int node)
    {
        while (_parent[node] != node)
        {
            _parent[node] = _parent[_parent[node]];
            node = _parent[node];
        }
        return node;
    }

    public void Union(int first, int second)
    {
        first = Find(first);
        second = Find(second);
        if (first != second) _parent[Math.Max(first, second)] = Math.Min(first, second);
    }
}
