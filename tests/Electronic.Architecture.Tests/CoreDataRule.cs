namespace Electronic.Architecture.Tests;

/// <summary>The data of Core: a part's under Parts/, a tech's under Techs/.</summary>
internal static class CoreDataRule
{
    // A ticket that brings a new kind of data adds its suffix here.
    private static readonly (string Suffix, string Kind, string Folder)[] Kinds =
    [
        (".part.json", "a part", "Parts"),
        (".tech.json", "a tech", "Techs"),
    ];

    public static IReadOnlyList<string> Faults(string root) =>
        [.. Repository.Files(root, CoreLayout.Path)
            .Where(path => path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            .Select(Fault)
            .OfType<string>()];

    private static string? Fault(string path)
    {
        var inCore = path[(CoreLayout.Path.Length + 1)..];
        var file = inCore.Split('/')[^1];

        foreach (var (suffix, kind, folder) in Kinds)
        {
            if (file.Length > suffix.Length && file.EndsWith(suffix, StringComparison.Ordinal))
            {
                return inCore.StartsWith(folder + "/", StringComparison.Ordinal)
                    ? null
                    : $"{path}: {kind}'s data goes under {folder}/.";
            }
        }

        return $"{path}: name it {string.Join(" or ", Kinds.Select(k => $"<name>{k.Suffix} under {k.Folder}/"))}.";
    }
}
