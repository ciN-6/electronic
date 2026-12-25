namespace Electronic.Contract.Chips;

/// <summary>Where a chip declares its pin groups, in <see cref="IChip.Declare"/>.</summary>
public interface IPinDeclarations
{
    /// <summary>The most pins a group may have.</summary>
    const int MaxPins = 31;

    /// <summary>Declares a pin group. A pin is in one group at most.</summary>
    /// <param name="pins">The numbers of its pins, least significant first, 1 to <see cref="MaxPins"/> of them.</param>
    /// <param name="wake">What wakes the chip. <see cref="WakeOn.Rise"/>, <see cref="WakeOn.Fall"/> and <see cref="WakeOn.Edge"/> take a group of one pin.</param>
    /// <param name="delay">
    /// With <see cref="WakeOn.Change"/>, how many nanoseconds the group must hold still before the chip is woken: the
    /// delay of the datasheet. The chip is woken once every group has held still for its own.
    /// </param>
    /// <exception cref="ArgumentException">A pin is unknown, neither an input nor an output, or in a group already; or the group breaks a rule above.</exception>
    PinGroup Group(ReadOnlySpan<int> pins, WakeOn wake = WakeOn.Never, int delay = 0);
}

/// <summary>A pin group a chip declared. It only has a meaning for the <see cref="Pins"/> of that chip.</summary>
/// <param name="Index">Its rank among the groups of the chip, from 0.</param>
public readonly record struct PinGroup(int Index);
