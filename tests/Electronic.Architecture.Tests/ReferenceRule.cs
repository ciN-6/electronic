using System.Xml.Linq;

namespace Electronic.Architecture.Tests;

/// <summary>
/// The table "References allowed" of Docs/Spec/v2.md. Read from the <c>.csproj</c> files: a compiled assembly keeps no
/// trace of a reference its code does not use yet.
/// </summary>
/// <remarks>Brought over from ProjectDependencyTests.cs in V1 (6502-builder, c25b817).</remarks>
internal static class ReferenceRule
{
    private const string Core = "Core";
    private const string CoreTests = "Core.Tests";

    /// <summary><c>OnlyPackage</c>, when set, is the one package the project may reference.</summary>
    private sealed record Row(string[] Projects, bool Avalonia = false, string? OnlyPackage = null);

    private static readonly Row Analyzer = new([], OnlyPackage: "Microsoft.CodeAnalysis.CSharp");

    private static readonly Dictionary<string, Row> Table = new(StringComparer.Ordinal)
    {
        ["Electronic.Contract"] = new([]),
        ["Electronic.Contract.Panels"] = new(["Electronic.Contract"], Avalonia: true),
        ["Electronic.Contract.Testing"] = new(["Electronic.Contract"]),
        ["Electronic.Simulation"] = new(["Electronic.Contract"]),
        ["Electronic.Host"] = new(["Electronic.Contract", "Electronic.Simulation"]),
        ["Electronic.App"] = new(["Electronic.Host", "Electronic.Contract", "Electronic.Contract.Panels"], Avalonia: true),
        ["Core.Contract"] = new(["Electronic.Contract"]),
        [Core] = new(["Core.Contract", "Electronic.Contract", "Electronic.Contract.Panels"], Avalonia: true),
        ["Sandbox"] = new(["Electronic.Contract"]),
        ["Electronic.Analyzers"] = Analyzer,
        ["Electronic.Structure"] = Analyzer,
    };

    private static readonly string[] ProductionFolders = ["src", "modding", "mods", "tools"];

    public static IReadOnlyList<string> Faults(string root) =>
        [.. Projects(root).SelectMany(path => ProjectFaults(root, path))];

    public static IReadOnlyList<string> RowsWithoutProject(string root)
    {
        var found = Projects(root).Where(IsProduction).Select(Path.GetFileNameWithoutExtension).ToHashSet();

        return [.. Table.Keys.Where(name => !found.Contains(name))
            .Select(name => $"{name} has a row but no project under {string.Join(", ", ProductionFolders)}.")];
    }

    private static IEnumerable<string> Projects(string root) =>
        Repository.Files(root).Where(path => path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase));

    private static bool IsProduction(string path) => ProductionFolders.Contains(path.Split('/')[0]);

    private static IEnumerable<string> ProjectFaults(string root, string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        var xml = XDocument.Load(Path.Combine(root, path));

        Row? row = null;
        if (IsProduction(path) && !Table.TryGetValue(name, out row))
        {
            yield return $"{path}: {name} has no row in the references table; add one to Docs/Spec/v2.md and "
                + $"ReferenceRule, or move the project out of {string.Join(", ", ProductionFolders)}.";
        }

        foreach (var referenced in Includes(xml, "ProjectReference").Select(ProjectName))
        {
            if (referenced.Equals(Core, StringComparison.OrdinalIgnoreCase))
            {
                if (name != CoreTests)
                    yield return $"{path}: {name} may not reference Core; only {CoreTests} does, the others load it through the loader.";
            }
            else if (row is not null && !row.Projects.Contains(referenced))
            {
                var allowed = row.Projects.Length == 0 ? "no project" : "only " + string.Join(", ", row.Projects);
                yield return $"{path}: {name} may not reference {referenced}; its row allows {allowed}.";
            }
        }

        if (row is null)
            yield break;

        foreach (var package in Includes(xml, "PackageReference"))
        {
            if (row.OnlyPackage is { } only)
            {
                if (!package.Equals(only, StringComparison.OrdinalIgnoreCase))
                    yield return $"{path}: package {package} does not go here; {name} takes only {only}.";
            }
            else if (!row.Avalonia && package.Contains("Avalonia", StringComparison.OrdinalIgnoreCase))
            {
                var yes = Table.Where(entry => entry.Value.Avalonia).Select(entry => entry.Key).Order(StringComparer.Ordinal);
                yield return $"{path}: package {package} goes only in {string.Join(", ", yes)}.";
            }
        }
    }

    // A reference with ReferenceOutputAssembly="false" gives no assembly, as that of an analyzer: it does not count.
    private static IEnumerable<string> Includes(XDocument project, string itemType) =>
        project.Descendants()
            .Where(item => item.Name.LocalName == itemType && !GivesNoAssembly(item))
            .SelectMany(item => ((string?)item.Attribute("Include") ?? "")
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private static bool GivesNoAssembly(XElement item) =>
        item.Attributes().Select(a => (a.Name.LocalName, a.Value))
            .Concat(item.Elements().Select(e => (e.Name.LocalName, e.Value)))
            .Any(metadata => metadata.LocalName.Equals("ReferenceOutputAssembly", StringComparison.OrdinalIgnoreCase)
                && metadata.Value.Trim().Equals("false", StringComparison.OrdinalIgnoreCase));

    private static string ProjectName(string include) =>
        Path.GetFileNameWithoutExtension(include.Replace('\\', '/'));
}
