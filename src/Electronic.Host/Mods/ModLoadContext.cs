using System.Reflection;
using System.Runtime.Loader;
using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>
/// The load context of one mod. The host's contracts come from the program and those of its dependencies from their
/// owner, so that each is loaded once; then its own files; anything else is left to the program. Never unloaded.
/// </summary>
/// <remarks>Brought over from ModLoadContext.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class ModLoadContext : AssemblyLoadContext
{
    /// <summary>What the name of the context of a mod starts with, before the mod's id.</summary>
    internal const string Prefix = "mod:";

    private static readonly Assembly Host = typeof(IModClass).Assembly;

    private readonly Assembly? _panels;
    private readonly Dictionary<string, ModLoadContext> _contracts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _own;

    public ModLoadContext(
        ModCandidate mod, Assembly? panels, IEnumerable<(string Contract, ModLoadContext Owner)> dependencies)
        : base(Prefix + mod.Id, isCollectible: false)
    {
        _panels = panels;
        _own = mod.Assemblies.ToDictionary(a => a.Name, a => a.Path, StringComparer.OrdinalIgnoreCase);
        foreach (var (contract, owner) in dependencies)
            _contracts[contract] = owner;
    }

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        var name = assemblyName.Name!;
        if (name.Equals(Host.GetName().Name, StringComparison.OrdinalIgnoreCase))
            return Host;
        if (_panels is not null && name.Equals(_panels.GetName().Name, StringComparison.OrdinalIgnoreCase))
            return _panels;
        if (_contracts.TryGetValue(name, out var owner))
            return owner.LoadFromAssemblyName(assemblyName);

        return _own.TryGetValue(name, out var path) ? LoadFromAssemblyPath(path) : null;
    }
}
