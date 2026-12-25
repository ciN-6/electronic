using System.Reflection;
using System.Runtime.Loader;

namespace Electronic.Host.Mods;

/// <summary>The assemblies the program can load, and which of them are the .NET framework's.</summary>
internal static class ProgramAssemblies
{
    // The keys .NET signs its framework with; the program's own assemblies are unsigned. The folder would not do: a
    // self-contained publish puts the framework beside the program.
    private static readonly HashSet<string> FrameworkKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "B77A5C561934E089", "B03F5F7F11D50A3A", "CC7B13FFCD2DDD51", "7CEC85D7BEA7798E", "31BF3856AD364E35",
    };

    private static readonly Dictionary<string, string> Files =
        ((AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string) ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .GroupBy(path => Path.GetFileNameWithoutExtension(path), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

    // Those already loaded too: a single-file program lists no file for its own.
    private static readonly HashSet<string> All = Files.Keys
        .Concat(AssemblyLoadContext.Default.Assemblies.Select(assembly => assembly.GetName().Name!))
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static bool Has(string name) => All.Contains(name);

    public static bool IsFramework(string name) =>
        Files.TryGetValue(name, out var file) ? IsFrameworkFile(file) : IsLoadedFramework(name);

    public static bool IsFrameworkFile(string file) => IsSignedByDotNet(AssemblyName.GetAssemblyName(file));

    private static bool IsLoadedFramework(string name) => AssemblyLoadContext.Default.Assemblies
        .Select(assembly => assembly.GetName())
        .Any(loaded => name.Equals(loaded.Name, StringComparison.OrdinalIgnoreCase) && IsSignedByDotNet(loaded));

    private static bool IsSignedByDotNet(AssemblyName assembly) =>
        assembly.GetPublicKeyToken() is { } token && FrameworkKeys.Contains(Convert.ToHexString(token));
}
