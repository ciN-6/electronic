using System.Reflection;
using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>Where the mods are, and what the program gives them.</summary>
/// <param name="ShippedFolder">The mods shipped with the program; may be absent on disk.</param>
/// <param name="PlayerFolder">The player's mods; may be absent on disk.</param>
public sealed record ModLoaderOptions(string ShippedFolder, string PlayerFolder)
{
    /// <summary>
    /// The program's own points, registered first and by the same path as a mod's. It cannot be refused: a fault of its
    /// class or of its readers is thrown.
    /// </summary>
    public IModClass? Program { get; init; }

    /// <summary>The host's contract for panels, which the host may not reference: the App gives it.</summary>
    public Assembly? PanelsContract { get; init; }

    /// <summary>
    /// The ids of the mods to load; the others are neither loaded nor listed as refused, and nothing of them is read.
    /// Null: all of them.
    /// </summary>
    public IReadOnlySet<string>? Only { get; init; }

    /// <summary>
    /// Mods refused before loading, each with its reason, such as one that threw while reading its saved state. Those that
    /// depend on them are refused with them.
    /// </summary>
    public IReadOnlyDictionary<string, Message> Without { get; init; } = new Dictionary<string, Message>();
}
