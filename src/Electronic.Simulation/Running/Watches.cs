namespace Electronic.Simulation.Running;

/// <summary>The watches of a run, in the order they were started, and the observer that threw.</summary>
internal sealed class Watches
{
    private RunWatch[] _watches = [];

    /// <summary>Whether observers are being called: no watch starts then.</summary>
    public bool IsCalling { get; private set; }

    public ObserverFault? Fault { get; private set; }

    public bool IsEmpty => _watches.Length == 0;

    public void Start(RunWatch watch, long now)
    {
        _watches = [.. _watches.Where(other => !other.IsDropped), watch];
        Call(watch, begin: true, now);
    }

    /// <summary>Calls every observer of which something changed. The first that throws ends the run.</summary>
    public void Observe(long now)
    {
        // A drop during a call leaves this array as it is: the watch is skipped by its flag.
        var watches = _watches;
        for (var i = 0; i < watches.Length && Fault is null; i++)
            if (!watches[i].IsDropped && watches[i].Sample())
                Call(watches[i], begin: false, now);
    }

    public void DropAll()
    {
        for (var i = 0; i < _watches.Length; i++)
            _watches[i].Drop();
        _watches = [];
    }

    private void Call(RunWatch watch, bool begin, long now)
    {
        var was = IsCalling;
        IsCalling = true;
        try
        {
            if (begin) watch.Observer.Begin(new(watch));
            else watch.Observer.Observe(new(watch));
        }
        catch (Exception exception)
        {
            Fault = new ObserverFault(watch, exception, now);
        }
        finally
        {
            IsCalling = was;
        }
    }
}
