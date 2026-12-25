namespace Electronic.Architecture.Tests;

/// <summary>
/// No id of a mod in <c>src/</c>: the program is a platform. An id is the name of a folder directly under <c>mods/</c>
/// or <c>tests/mods/</c>. Only a whole text counts: "score" does not name <c>core</c>.
/// </summary>
internal static class ModIdRule
{
    private static readonly string[] ModFolders = ["mods", "tests/mods"];

    public static IReadOnlyList<string> Faults(string root) =>
        SourceStrings.Faults(root, "src", Ids(root), "is the id of a mod: the program names none.");

    private static HashSet<string> Ids(string root) =>
        ModFolders.Select(folder => Path.Combine(root, folder))
            .Where(Directory.Exists)
            .SelectMany(Directory.EnumerateDirectories)
            .Select(folder => Path.GetFileName(folder))
            .ToHashSet(StringComparer.Ordinal);
}
