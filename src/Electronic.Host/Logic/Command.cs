using Electronic.Contract;
using Electronic.Host.Builds;
using Electronic.Host.Saves;

namespace Electronic.Host.Logic;

/// <summary>A change the player asks of the build.</summary>
/// <param name="Number">The sender's, which the answering event repeats. Ids of parts are the host's.</param>
public abstract record Command(long Number);

public sealed record PlacePart(long Number, PartCopy Copy, WorkbenchPoint Position, IReadOnlyList<PlantedPin> Pins)
    : Command(Number);

public sealed record AddWire(long Number, PartCopy Copy, PlugPoint From, PlugPoint To) : Command(Number);

public sealed record RemoveItem(long Number, int Id) : Command(Number);

public sealed record MovePart(long Number, int Id, WorkbenchPoint Position, IReadOnlyList<PlantedPin> Pins)
    : Command(Number);

/// <summary>Operates a control. It is not a change of the build: the circuit stays as it is.</summary>
/// <param name="Control">Its rank among the controls of the part.</param>
public sealed record SetControl(long Number, int Id, int Control, int Value) : Command(Number);

/// <summary>Switches the workbench on or off.</summary>
public sealed record SwitchPower(long Number, bool On) : Command(Number);

/// <summary>Closes the playthrough: the power is cut, then it is saved.</summary>
/// <param name="Save">False to leave the file as it is.</param>
public sealed record Leave(long Number, bool Save = true) : Command(Number);

/// <summary>A command of a mod, routed by the exact type of <paramref name="Payload"/> to the one that handles it.</summary>
/// <param name="Payload">An immutable record.</param>
public sealed record ModCommand(long Number, object Payload) : Command(Number);

/// <summary>Replaces where the panels sit, from the next save on. It changes nothing else.</summary>
public sealed record KeepLayout(long Number, DesktopLayout Layout) : Command(Number);
