using Electronic.Contract;


namespace Electronic.Simulation.Tests;

internal delegate void ObservedAction(in ObservedParts parts);

/// <summary>An observer written in the test that uses it.</summary>
internal sealed class TestObserver(ObservedAction? observe = null, ObservedAction? begin = null) : IRunObserver
{
    public int Begins { get; private set; }
    public int Observes { get; private set; }

    public void Begin(in ObservedParts parts)
    {
        Begins++;
        begin?.Invoke(parts);
    }

    public void Observe(in ObservedParts parts)
    {
        Observes++;
        observe?.Invoke(parts);
    }

    public void Raised() { }
}
