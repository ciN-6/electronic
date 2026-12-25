using Electronic.Contract;
using Electronic.Host.Builds;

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
