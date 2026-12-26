using System.Diagnostics;
using System.Runtime.Loader;
using Electronic.Contract;
using Electronic.Host.Mods;
using Electronic.Simulation;

namespace Electronic.Host.Logic;

/// <summary>When a watch asked now would start.</summary>
internal enum WatchTiming
{
    /// <summary>None may be asked.</summary>
    Refused,

    /// <summary>The circuit is about to be loaded: it starts once that is done.</summary>
    OnceLoaded,

    /// <summary>The circuit is loaded and settled.</summary>
    AtOnce,
}

/// <summary>An observer that threw, which cuts the power.</summary>
internal sealed record ObserverFailure(string Mod, Exception Error);

/// <summary>
/// The watches the mods of one playthrough asked for, and when they may ask (ADR-0030): while the mode is told the power
/// came on or the build changed, in a command handler and in <see cref="IRunObserver.Raised"/>, the power on. Used on the
/// logic thread alone.
/// </summary>
internal sealed class RunWatches
{
    private readonly List<Watch> _watches = [];
    private WatchTiming _timing;

    /// <summary>The run they watch; null while the power is off.</summary>
    public PoweredRun? Run { get; set; }

    /// <summary>Whether an id is that of a part of the circuit: placed, with pins.</summary>
    public Func<int, bool> IsInCircuit { get; set; } = _ => false;

    public IRunWatch Ask(string? mod, IRunObserver observer, IReadOnlyList<int> partIds)
    {
        ArgumentNullException.ThrowIfNull(observer);
        ArgumentNullException.ThrowIfNull(partIds);
        if (_timing == WatchTiming.Refused)
            throw new InvalidOperationException("No watch can be asked for now.");

        int[] parts = [.. partIds];
        foreach (var id in parts)
        {
            if (!IsInCircuit(id))
                throw new ArgumentException($"No part {id} is in the running circuit.", nameof(partIds));
        }

        var watch = new Watch(mod ?? "host", observer, parts);
        if (_timing == WatchTiming.AtOnce)
            watch.Start(Run!);
        _watches.Add(watch);
        return watch;
    }

    /// <summary>Makes a call to a mod, during which it may watch if the power is on.</summary>
    public T During<T>(WatchTiming timing, Func<T> call)
    {
        _timing = Run is null ? WatchTiming.Refused : timing;
        try
        {
            return call();
        }
        finally
        {
            _timing = WatchTiming.Refused;
        }
    }

    /// <summary>Starts those that waited for the circuit, unless a part failed as it was loaded.</summary>
    public void Start()
    {
        if (Run!.Failure is not null)
            return;

        foreach (var watch in _watches)
        {
            if (watch.IsWaiting)
                watch.Start(Run);
        }
    }

    /// <summary>
    /// Calls <see cref="IRunObserver.Raised"/> of those that asked for it. It allocates nothing when none did: this is the
    /// simulation loop.
    /// </summary>
    /// <param name="failure">The first that threw; the others are still heard.</param>
    /// <returns>Whether any was called.</returns>
    public bool Deliver(out ObserverFailure? failure)
    {
        _watches.RemoveAll(static watch => watch.IsDropped);

        failure = null;
        var heard = false;
        // Those asked for during this pass are heard at the next one.
        for (int i = 0, count = _watches.Count; i < count; i++)
        {
            var watch = _watches[i];
            if (!watch.TakeRaised())
                continue;

            heard = true;
            _timing = WatchTiming.AtOnce;
            try
            {
                watch.Raised();
            }
            catch (Exception error)
            {
                failure ??= Failure(watch.Mod, error);
            }
            finally
            {
                _timing = WatchTiming.Refused;
            }
        }

        return heard;
    }

    /// <summary>The observer the engine says threw.</summary>
    public static ObserverFailure Blame(ObserverFault fault) => Failure(((Watch)fault.Watch.Observer).Mod, fault.Exception);

    /// <summary>
    /// Blames the innermost mod of the stack trace when there is one other than the one that asked for the watch, such as
    /// the mod of a judge that another runs; else the one that asked.
    /// </summary>
    private static ObserverFailure Failure(string asker, Exception error)
    {
        // What an exception wraps was thrown further in.
        var chain = new Stack<Exception>();
        for (Exception? each = error; each is not null; each = each.InnerException)
            chain.Push(each);

        // A trace lists its innermost frame first.
        foreach (var each in chain)
        {
            foreach (var frame in new StackTrace(each).GetFrames())
            {
                if (frame.GetMethod()?.DeclaringType is { } type
                    && AssemblyLoadContext.GetLoadContext(type.Assembly)?.Name is { } context
                    && context.StartsWith(ModLoadContext.Prefix, StringComparison.Ordinal)
                    && context[ModLoadContext.Prefix.Length..] is var mod && mod != asker)
                {
                    return new(mod, error);
                }
            }
        }

        return new(asker, error);
    }

    public void DropAll()
    {
        foreach (var watch in _watches)
            watch.Drop();
        _watches.Clear();
    }

    /// <summary>
    /// One watch of a mod. The engine is given it in place of the observer, so that what it finds at fault names the mod.
    /// </summary>
    private sealed class Watch(string mod, IRunObserver observer, int[] parts) : IRunWatch, IRunObserver
    {
        private RunWatch? _started;

        public string Mod => mod;

        public bool IsDropped { get; private set; }

        public bool IsWaiting => _started is null && !IsDropped;

        public void Start(PoweredRun run)
        {
            _started = run.Watch(this, parts);
            // Dropped while it began, before the engine's watch was known.
            if (IsDropped)
                _started.Drop();
        }

        public bool TakeRaised() => !IsDropped && _started?.TakeRaised() == true;

        public void Drop()
        {
            IsDropped = true;
            _started?.Drop();
        }

        public void Begin(in ObservedParts observed) => observer.Begin(observed);

        public void Observe(in ObservedParts observed) => observer.Observe(observed);

        public void Raised() => observer.Raised();
    }
}
