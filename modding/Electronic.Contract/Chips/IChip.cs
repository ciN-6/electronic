namespace Electronic.Contract.Chips;

/// <summary>
/// The class of a part that acts. The simulation wakes it, and it reads and drives its pins by pin groups (ADR-0019).
/// A part that is only an analog element, such as an LED, has none.
/// </summary>
/// <remarks>
/// The simulation loop allocates nothing: only <see cref="Declare"/> and the constructor may. Time and randomness come
/// from <see cref="Pins"/> alone, so that the same seed gives the same run.
/// </remarks>
public interface IChip
{
    /// <summary>Called once, when the part comes into the circuit: names its pin groups and what wakes it.</summary>
    void Declare(IPinDeclarations pins);

    /// <summary>
    /// The power has just come on. Every pin is released and no wake is pending; the chip puts its state as it is at
    /// power-on. A <see cref="Wake"/> follows at the same instant.
    /// </summary>
    void PowerOn(in Pins pins) { }

    /// <summary>
    /// Something the chip declared happened, a control of the part moved, or the time it asked for has passed. The chip
    /// reads its pins as they are now and drives them; it may be woken with nothing new to see.
    /// </summary>
    void Wake(in Pins pins);
}
