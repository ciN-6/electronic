using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>
/// What the assemblies of each mod ship and reference. Nothing is loaded: the answer does not depend on the load order,
/// which only settles the names two mods take.
/// </summary>
internal sealed class AssemblyCheck
{
    private const string PanelsName = "Electronic.Contract.Panels";

    private static readonly string HostName = typeof(IModClass).Assembly.GetName().Name!;
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    private readonly IReadOnlyList<ModCandidate> _mods;

    private AssemblyCheck(IReadOnlyList<ModCandidate> mods) => _mods = mods;

    public static void Run(IReadOnlyList<ModCandidate> mods)
    {
        var check = new AssemblyCheck(mods);
        foreach (var mod in mods.Where(mod => mod.Manifest is not null))
            Guard(mod, () => Scan(mod));
        foreach (var mod in mods.Where(mod => mod.Manifest is not null && mod.AssemblyFault is null))
            Guard(mod, () => check.Check(mod));
    }

    private static void Guard(ModCandidate mod, Action action)
    {
        try
        {
            action();
        }
        catch (ModFault fault)
        {
            mod.AssemblyFault = fault;
        }
        // Whatever a damaged file makes the reading throw refuses its mod.
        catch (Exception exception)
        {
            mod.AssemblyFault = new(mod.Id, ModMessages.Unreadable(exception.Message), mod.Folder);
        }
    }

    private static void Scan(ModCandidate mod)
    {
        mod.Assemblies = AssemblyScan.Folder(mod.Id, mod.Folder);
        mod.ContractAssembly = Named(mod, mod.Manifest!.Contract?.Assembly);
        mod.PrivateAssembly = Named(mod, mod.Manifest.Assembly);
    }

    private static AssemblyFile? Named(ModCandidate mod, string? file)
    {
        if (file is null)
            return null;

        // The exact name first: a disk that tells case apart may hold both.
        var found = mod.Assemblies.FirstOrDefault(assembly => Path.GetFileName(assembly.Path) == file)
            ?? mod.Assemblies.FirstOrDefault(assembly => Names.Equals(Path.GetFileName(assembly.Path), file));
        if (found is not null)
            return found;

        var path = Path.Combine(mod.Folder, file);
        throw new ModFault(
            mod.Id, File.Exists(path) ? ModMessages.NotAnAssembly(file) : ModMessages.MissingAssembly(file), path);
    }

    private void Check(ModCandidate mod)
    {
        var own = new HashSet<string>(Names);
        foreach (var assembly in mod.Assemblies)
        {
            if (!own.Add(assembly.Name))
                throw Fault(mod, assembly, ModMessages.DuplicateAssembly(assembly.Name));
            if (IsCopy(mod, assembly))
                throw Fault(mod, assembly, ModMessages.Copy(assembly.Name));
        }

        foreach (var assembly in new[] { mod.ContractAssembly, mod.PrivateAssembly }.OfType<AssemblyFile>())
        {
            if (ProgramAssemblies.Has(assembly.Name))
                throw Fault(mod, assembly, ModMessages.NameTakenByProgram(assembly.Name));
        }

        foreach (var assembly in mod.Assemblies)
        {
            foreach (var reference in assembly.References)
            {
                if (Forbidden(mod, own, reference) is { } reason)
                    throw Fault(mod, assembly, reason);
            }
        }
    }

    private bool IsCopy(ModCandidate mod, AssemblyFile assembly)
    {
        var name = assembly.Name;
        if (Names.Equals(name, HostName) || Names.Equals(name, PanelsName) || IsAvalonia(name))
            return true;

        // What its manifest names may bear the name of another's: the load order then says who has it.
        return !Names.Equals(name, mod.ContractAssembly?.Name)
            && !Names.Equals(name, mod.PrivateAssembly?.Name)
            && ContractOwner(mod, name) is not null;
    }

    /// <summary>Why a mod may not reference an assembly, or null if it may.</summary>
    private Message? Forbidden(ModCandidate mod, HashSet<string> own, string name)
    {
        if (own.Contains(name) || Names.Equals(name, HostName))
            return null;
        if (Names.Equals(name, PanelsName) || IsAvalonia(name))
        {
            return mod.Manifest!.Panels is null ? ModMessages.PanelsUndeclared(name)
                : ProgramAssemblies.Has(name) ? null
                : ModMessages.UnknownReference(name);
        }

        // The program's names come first: what another mod calls its own does not change what they mean.
        if (ProgramAssemblies.IsFramework(name))
            return null;
        if (ProgramAssemblies.Has(name))
            return ModMessages.ProgramReference(name);

        if (ContractOwner(mod, name) is { } owner)
            return mod.Manifest!.Dependencies.ContainsKey(owner) ? null : ModMessages.UndeclaredContract(name, owner);

        var secret = Others(mod).FirstOrDefault(other => Names.Equals(other.PrivateAssembly?.Name, name));
        if (secret is not null)
            return ModMessages.PrivateReference(name, secret.Id);

        var library = Others(mod).FirstOrDefault(other => other.Assemblies.Any(a => Names.Equals(a.Name, name)));
        return library is not null ? ModMessages.PrivateReference(name, library.Id) : ModMessages.UnknownReference(name);
    }

    // To a shipped mod only the shipped ones count: nothing of the player's may get it refused.
    private IEnumerable<ModCandidate> Others(ModCandidate mod) =>
        _mods.Where(other => other.Id != mod.Id && (other.Shipped || !mod.Shipped));

    /// <summary>The installed mod whose contract has this name; a declared dependency first.</summary>
    private string? ContractOwner(ModCandidate mod, string name) =>
        ProgramAssemblies.Has(name) ? null : Others(mod)
            .Where(other => Names.Equals(other.ContractAssembly?.Name, name))
            .OrderByDescending(other => mod.Manifest!.Dependencies.ContainsKey(other.Id))
            .FirstOrDefault()?.Id;

    private static bool IsAvalonia(string name) =>
        Names.Equals(name, "Avalonia") || name.StartsWith("Avalonia.", StringComparison.OrdinalIgnoreCase);

    private static ModFault Fault(ModCandidate mod, AssemblyFile assembly, Message reason) =>
        new(mod.Id, reason, assembly.Path);
}
