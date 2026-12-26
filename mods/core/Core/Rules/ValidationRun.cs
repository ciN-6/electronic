using Core.Contract;
using Electronic.Contract;

namespace Core.Rules;

/// <summary>A success condition still unmet, and what a complete trial that meets it gives.</summary>
/// <param name="validation">For its metrics.</param>
internal sealed class PendingCondition(string tech, SuccessCondition condition, IValidation validation)
{
    private readonly Metric[] _metrics = [.. validation.Metrics];
    private readonly double[] _values = new double[validation.Metrics.Count];

    public string Tech => tech;

    public SuccessCondition Condition => condition;

    public bool IsMet { get; private set; }

    /// <summary>Those of the first trial that met it.</summary>
    public IEnumerable<KeyValuePair<string, double>> Values =>
        _metrics.Select((metric, i) => KeyValuePair.Create(metric.Id, _values[i]));

    /// <summary>Takes the metrics of a complete trial. It allocates nothing: this is the simulation loop.</summary>
    public void Try(TrialMeasure trial)
    {
        if (IsMet)
            return;

        // A value that is not a finite number meets nothing, and could not be saved.
        var (meets, finite) = (false, true);
        for (var i = 0; i < _metrics.Length; i++)
        {
            _values[i] = _metrics[i].Measure(trial);
            finite &= double.IsFinite(_values[i]);
            meets |= _metrics[i].Id == condition.Metric && _values[i] >= condition.Threshold;
        }

        IsMet = meets && finite;
    }
}

/// <summary>
/// One judge at work on parts of the running main build, and the trial it makes of what the judge says. In the simulation
/// loop it only counts; what the rules do of it waits for <see cref="IRunObserver.Raised"/>.
/// </summary>
/// <remarks>Brought over from ValidationRun.cs in V1 (6502-builder, c25b817).</remarks>
/// <param name="raised">What the rules do when it has something to say.</param>
internal sealed class ValidationRun(IValidation validation, Action raised) : IRunObserver, IJudgeContext
{
    // Made as the watch begins: a validation that throws then is an observer that throws.
    private IJudge? _judge;
    private readonly int _length = Math.Max(1, validation.TrialLength);
    private long _now, _start;
    private bool _changed;

    /// <summary>Those on this validation, shared by its runs.</summary>
    public PendingCondition[] Conditions { get; set; } = [];

    public IRunWatch? Watch { get; set; }

    public bool IsOpen { get; private set; }

    /// <summary>Of the open trial.</summary>
    public int WorkUnits { get; private set; }

    public void Begin(in ObservedParts parts)
    {
        _now = parts.Now;
        _judge = validation.CreateJudge();
        _judge.Begin(parts, this);
        Raise(parts);
    }

    public void Observe(in ObservedParts parts)
    {
        _now = parts.Now;
        _judge!.Observe(parts, this);
        Raise(parts);
    }

    public void Raised()
    {
        _changed = false;
        raised();
    }

    public void StartTrial()
    {
        if (IsOpen)
            return;

        (IsOpen, WorkUnits, _start, _changed) = (true, 0, _now, true);
    }

    public void WorkUnit()
    {
        if (!IsOpen)
            return;

        _changed = true;
        if (++WorkUnits < _length)
            return;

        var trial = new TrialMeasure(WorkUnits, _start, _now);
        foreach (var condition in Conditions)
            condition.Try(trial);
        // The next one starts where this one ends.
        (WorkUnits, _start) = (0, _now);
    }

    public void Break(long expected, long received)
    {
        if (!IsOpen)
            return;

        (IsOpen, WorkUnits, _changed) = (false, 0, true);
    }

    private void Raise(in ObservedParts parts)
    {
        if (_changed)
            parts.Raise();
    }
}
