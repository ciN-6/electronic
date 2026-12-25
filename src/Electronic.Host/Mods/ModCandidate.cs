namespace Electronic.Host.Mods;

/// <summary>A folder that may be a mod.</summary>
internal sealed class ModCandidate(string id, string folder, bool shipped)
{
    public string Id { get; } = id;
    public string Folder { get; } = folder;
    public bool Shipped { get; } = shipped;

    public ModManifest? Manifest { get; set; }

    /// <summary>The name and the version, read even from a faulty manifest.</summary>
    public string? Name { get; set; }

    public string? Version { get; set; }

    /// <summary>A fault of the folder, the manifest or its versions.</summary>
    public ModFault? Fault { get; set; }

    /// <summary>A fault of what its assemblies ship or reference; a faulty dependency says more.</summary>
    public ModFault? AssemblyFault { get; set; }

    public IReadOnlyList<AssemblyFile> Assemblies { get; set; } = [];

    /// <summary>The private assembly and the contract, as scanned.</summary>
    public AssemblyFile? PrivateAssembly { get; set; }

    public AssemblyFile? ContractAssembly { get; set; }
}
