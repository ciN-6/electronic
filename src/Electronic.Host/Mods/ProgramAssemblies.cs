using System.Runtime.Loader;

namespace Electronic.Host.Mods;

/// <summary>The assemblies the program can load, and which of them are the .NET framework's.</summary>
internal static class ProgramAssemblies
{
    private static readonly string[] Paths =
        ((AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string) ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);

    // The framework is told by its folder.
    private static readonly HashSet<string> Framework = Paths
        .Where(path => Path.GetDirectoryName(path) == Path.GetDirectoryName(typeof(object).Assembly.Location))
        .Select(path => Path.GetFileNameWithoutExtension(path))
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    // Those already loaded too: a single-file program lists no file for its own.
    private static readonly HashSet<string> All = Paths
        .Select(path => Path.GetFileNameWithoutExtension(path))
        .Concat(AssemblyLoadContext.Default.Assemblies.Select(assembly => assembly.GetName().Name!))
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static bool Has(string name) => All.Contains(name);

    public static bool IsFramework(string name) => Framework.Contains(name);
}
