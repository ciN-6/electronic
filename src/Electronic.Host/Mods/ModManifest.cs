namespace Electronic.Host.Mods;

/// <summary>What a mod's <c>mod.json</c> says of it (Docs/Spec/v2.md, "The manifest").</summary>
/// <remarks>Brought over from ModManifest.cs in V1 (6502-builder, c25b817).</remarks>
public sealed record ModManifest(string Id, string Name, ModVersion Version, ModVersion Host)
{
    public const string FileName = "mod.json";

    public IReadOnlyList<string> Authors { get; init; } = [];
    public string? Description { get; init; }
    public ModVersion? Panels { get; init; }
    public IReadOnlyDictionary<string, ModVersion> Dependencies { get; init; } = new Dictionary<string, ModVersion>();
    public IReadOnlyList<string> LoadAfter { get; init; } = [];
    public string? Assembly { get; init; }
    public string? Class { get; init; }
    public ModContract? Contract { get; init; }

    /// <summary>The version a dependency on this mod is checked on.</summary>
    internal ModVersion AskedOn => Contract?.Version ?? Version;
}

/// <summary>The public assembly of a mod, and its version.</summary>
public sealed record ModContract(string Assembly, ModVersion Version);
