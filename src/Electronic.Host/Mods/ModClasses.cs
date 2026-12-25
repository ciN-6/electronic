using System.Reflection;
using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>Makes the class of each mod, in contexts kept from one attempt to the next so that nothing loads twice.</summary>
internal sealed class ModClasses(Assembly? panels)
{
    private readonly Dictionary<ModCandidate, ModLoadContext> _contexts = [];

    /// <summary>The context of a mod; its dependencies, loaded before it, have theirs.</summary>
    public void Prepare(ModCandidate mod, IReadOnlyList<ModCandidate> earlier)
    {
        if (_contexts.ContainsKey(mod))
            return;

        var dependencies = earlier
            .Where(other => other.ContractAssembly is not null && mod.Manifest!.Dependencies.ContainsKey(other.Id))
            .Select(other => (other.ContractAssembly!.Name, _contexts[other]));
        _contexts[mod] = new(mod, panels, dependencies);
    }

    /// <returns>Null when the mod has no such class in its private assembly, or no private assembly.</returns>
    public Type? Find(ModCandidate mod, string name) => mod.PrivateAssembly is { } assembly
        ? _contexts[mod].LoadFromAssemblyPath(assembly.Path).GetType(name, throwOnError: false)
        : null;

    /// <returns>A new instance, or null for a mod with no code.</returns>
    public IModClass? Make(ModCandidate mod)
    {
        if (mod.Manifest!.Class is not { } name)
            return null;

        var file = mod.PrivateAssembly!.Path;
        var type = Find(mod, name) ?? throw new ModFault(mod.Id, ModMessages.ClassAbsent(name), file);
        if (!typeof(IModClass).IsAssignableFrom(type))
            throw new ModFault(mod.Id, ModMessages.NotModClass(name), file);
        if (type.IsAbstract || type.ContainsGenericParameters || type.GetConstructor(Type.EmptyTypes) is null)
            throw new ModFault(mod.Id, ModMessages.ClassNotMade(name), file);

        // What its constructor throws refuses the mod as any exception of its code does.
        return (IModClass)Activator.CreateInstance(type)!;
    }
}
