namespace Electronic.Contract;

/// <summary>
/// The watched parts as they are at one instant, valid for one call of an <see cref="IRunObserver"/> (ADR-0030). A part is
/// given by its rank in the list given to watch, a pin by its number, an element by its rank among the one-way elements of
/// the part. Asking for what is not there throws.
/// </summary>
public readonly ref struct ObservedParts
{
    private readonly IObservedAccess _access;

    public ObservedParts(IObservedAccess access) => _access = access;

    /// <summary>Simulated time, in nanoseconds.</summary>
    public long Now => _access.Now;

    /// <summary>How many parts are watched.</summary>
    public int Count => _access.Count;

    /// <summary>The level of a pin as a chip would read it: noise when it is undefined (ADR-0018). Reading draws nothing.</summary>
    public bool IsHigh(int part, int pin) => _access.IsHigh(part, pin);

    /// <summary>
    /// The voltage of a pin, counted from the ground of its part's chip, or without one from the minus terminal of the first
    /// supply. For a floating pin, the last one it had.
    /// </summary>
    public double Volts(int part, int pin) => _access.Volts(part, pin);

    /// <summary>The current through a one-way element, in amperes.</summary>
    public double Amperes(int part, int element) => _access.Amperes(part, element);

    /// <summary>The light of an element, from 0 to 1.</summary>
    public double Brightness(int part, int element) => _access.Brightness(part, element);

    /// <summary>Whether the current of an element is at or above what lights it.</summary>
    public bool IsLit(int part, int element) => _access.IsLit(part, element);

    /// <summary>Asks for <see cref="IRunObserver.Raised"/> once the current slice ends.</summary>
    public void Raise() => _access.Raise();
}

/// <summary>What serves <see cref="ObservedParts"/>, which documents each member. A mod only sees the latter.</summary>
public interface IObservedAccess
{
    long Now { get; }
    int Count { get; }
    bool IsHigh(int part, int pin);
    double Volts(int part, int pin);
    double Amperes(int part, int element);
    double Brightness(int part, int element);
    bool IsLit(int part, int element);
    void Raise();
}
