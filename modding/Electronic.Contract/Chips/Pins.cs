namespace Electronic.Contract.Chips;

/// <summary>
/// What a chip sees and does during one call: its pins, the controls of its part, simulated time and its random source.
/// A <c>ref struct</c>, so that a chip cannot keep it.
/// </summary>
/// <param name="access">What serves the chip: the engine, or the part test bench.</param>
public readonly ref struct Pins(IPinAccess access)
{
    private readonly IPinAccess _access = access;

    /// <summary>Simulated time, in nanoseconds.</summary>
    public long Now => _access.Now;

    /// <summary>The chip's own random sequence, from the seed and the id of the part.</summary>
    public SeededRandom Random => _access.Random;

    /// <summary>
    /// Whether the time asked for with <see cref="WakeIn"/> has come at this instant.
    /// </summary>
    public bool TimeIsUp => _access.TimeIsUp;

    /// <summary>
    /// The group as a number, its first pin the least significant bit. An undefined level reads as noise, a 0 or a 1
    /// (ADR-0018): the chip cannot tell.
    /// </summary>
    public int Read(PinGroup group) => _access.Read(group.Index);

    /// <summary>Whether a pin of the group reads 1.</summary>
    public bool IsHigh(PinGroup group) => _access.Read(group.Index) != 0;

    /// <summary>Whether the pin went from 0 to 1 at this instant.</summary>
    /// <exception cref="InvalidOperationException">The group was not declared with <see cref="WakeOn.Rise"/>, <see cref="WakeOn.Fall"/> or <see cref="WakeOn.Edge"/>.</exception>
    public bool Rose(PinGroup pin) => _access.Rose(pin.Index);

    /// <summary>Whether the pin went from 1 to 0 at this instant.</summary>
    /// <exception cref="InvalidOperationException">The group was not declared with <see cref="WakeOn.Rise"/>, <see cref="WakeOn.Fall"/> or <see cref="WakeOn.Edge"/>.</exception>
    public bool Fell(PinGroup pin) => _access.Fell(pin.Index);

    /// <summary>
    /// Drives the whole group to <paramref name="value"/> in <paramref name="after"/> nanoseconds, at least 1. It takes the
    /// place of a write to the same group that has not landed yet.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="after"/> is less than 1.</exception>
    /// <exception cref="InvalidOperationException">A pin it drives is not an output.</exception>
    public void Write(PinGroup group, int value, int after = 1) => _access.Write(group.Index, value, -1, after);

    /// <summary>
    /// The same, driving only the pins whose bit is 1 in <paramref name="driven"/> and releasing the others, as a port with a
    /// direction register does.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="after"/> is less than 1.</exception>
    /// <exception cref="InvalidOperationException">A pin it drives is not an output.</exception>
    public void WriteOnly(PinGroup group, int value, int driven, int after = 1) => _access.Write(group.Index, value, driven, after);

    /// <summary>Drives no pin of the group any more, in <paramref name="after"/> nanoseconds, at least 1.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="after"/> is less than 1.</exception>
    public void Release(PinGroup group, int after = 1) => _access.Write(group.Index, 0, 0, after);

    /// <summary>
    /// Asks to be woken in this many nanoseconds, at least 1. A chip has one such request at a time: this one takes the place
    /// of one still pending.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="nanoseconds"/> is less than 1.</exception>
    public void WakeIn(long nanoseconds) => _access.WakeIn(nanoseconds);

    /// <summary>Where a control of the part is set, by its rank among them. Moving one wakes the chip.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The part has no such control.</exception>
    public int Control(int index) => _access.Control(index);
}

/// <summary>
/// What serves the <see cref="Pins"/> of one chip. The engine and the part test bench each have their own and do not know
/// each other; a mod only sees <see cref="Pins"/>, which documents each member. Groups are given by <see cref="PinGroup.Index"/>.
/// </summary>
public interface IPinAccess
{
    long Now { get; }
    SeededRandom Random { get; }
    bool TimeIsUp { get; }
    int Read(int group);
    bool Rose(int group);
    bool Fell(int group);

    /// <param name="driven">The pins to drive, by bit; those above the width of the group are ignored, as in <paramref name="value"/>.</param>
    void Write(int group, int value, int driven, int after);

    void WakeIn(long nanoseconds);
    int Control(int index);
}
