namespace Electronic.Simulation.Running;

/// <summary>What happened, kept until the host clears it, in room made at compilation.</summary>
internal sealed class Reports
{
    private SimulationReport[] _reports = [];
    private int _count;

    public ReadOnlySpan<SimulationReport> All => new(_reports, 0, _count);

    /// <summary>Makes room for this many more.</summary>
    public void Reserve(int more)
    {
        if (_count + more > _reports.Length)
            Array.Resize(ref _reports, _count + more);
    }

    public void Add(SimulationReport report)
    {
        if (_count < _reports.Length)
            _reports[_count++] = report;
    }

    public void Clear() => _count = 0;
}
