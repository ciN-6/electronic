// PROTOTYPE of the host's contract for a chip. Everything a modder has to know is in this file.
using RetroComputer.Modding; // SeededRandom only

namespace ChipContract;

/// <summary>The class of a part that acts. A part that is only an analog element (an LED) has none.</summary>
public interface IChip
{
    /// <summary>Once, when the part comes into the circuit: names its pin groups and says which wake it. The only place it may allocate.</summary>
    void Declare(IPinDeclarations pins);

    /// <summary>The power has just come on, every pin released. A Wake follows at the same instant.</summary>
    void PowerOn(in Pins pins) { }

    /// <summary>Something it declared, or a timer it set, is due. It reads, it writes, it keeps its own state.</summary>
    void Wake(in Pins pins);
}

public enum WakeOn { Never, Change, Rise, Fall, Edge }

public interface IPinDeclarations
{
    /// <param name="pins">Numbers from the datasheet, least significant first.</param>
    /// <param name="delay">Nanoseconds the pins must hold still before the chip is woken (access time, gate delay).</param>
    /// <param name="select">Still wakes the chip while it sleeps.</param>
    PinGroup Group(ReadOnlySpan<int> pins, WakeOn wake = WakeOn.Never, int delay = 0, bool select = false);
}

/// <summary>A handle on a pin group; what it points at belongs to the engine.</summary>
public readonly record struct PinGroup(int Index);

/// <summary>A chip's view of its own pins during one call. A ref struct: it cannot be kept.</summary>
public readonly ref struct Pins
{
    private readonly Engine.Circuit _circuit;
    private readonly Engine.Slot _slot;
    internal Pins(Engine.Circuit circuit, Engine.Slot slot) { _circuit = circuit; _slot = slot; }

    /// <summary>The group as a number. Always a number: an undefined level reads as noise (ADR-0018).</summary>
    public int Read(PinGroup group) => _circuit.Read(_slot.Groups[group.Index]);
    public bool IsHigh(PinGroup pin) => Read(pin) != 0;

    /// <summary>Whether the pin reached the opposite of its last defined level at this instant. Only the engine can tell: a read never says "undefined".</summary>
    public bool Rose(PinGroup pin) => _slot.Groups[pin.Index].RoseAt == Now;
    public bool Fell(PinGroup pin) => _slot.Groups[pin.Index].FellAt == Now;

    /// <summary>Drives the group from <paramref name="after"/> ns on, at least 1. Replaces a write to it not landed yet.</summary>
    public void Write(PinGroup group, int value, int after = 1) => _circuit.Write(_slot.Groups[group.Index], value, -1, after);
    /// <summary>The same, only on the pins whose bit is set in <paramref name="driven"/>; the others are released (a port's direction register).</summary>
    public void Write(PinGroup group, int value, int driven, int after) => _circuit.Write(_slot.Groups[group.Index], value, driven, after);
    public void Release(PinGroup group, int after = 1) => _circuit.Write(_slot.Groups[group.Index], 0, 0, after);

    /// <summary>Until a select group moves, nothing wakes it. Refused if it still drives a pin.</summary>
    public void Sleep() => _circuit.Sleep(_slot);

    public void WakeIn(int nanoseconds) => _circuit.WakeIn(_slot, nanoseconds);
    public long Now => _circuit.Now;
    /// <summary>The chip's own sequence, from the seed and the part's id: what other chips draw changes nothing here.</summary>
    public SeededRandom Random => _slot.Random;
}
