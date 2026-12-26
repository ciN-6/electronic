namespace Electronic.Architecture.Tests;

/// <summary>
/// The data of the mod <c>core</c>: a part's in its own folder under Core/Parts/, a tech's under Core/Techs/, a game
/// mode's under Core/Rules/; beside them, only the manifest and the texts of the mod.
/// </summary>
internal static class CoreDataRule
{
    // A ticket that brings a new kind of data adds its suffix here.
    private static readonly (string Suffix, string Kind, string Folder)[] Kinds =
    [
        (".part.json", "a part", "Parts"),
        (".tech.json", "a tech", "Techs"),
        (".mode.json", "a game mode", "Rules"),
    ];

    public static IReadOnlyList<string> Faults(string root) =>
        [.. Repository.Files(root, CoreLayout.Mod)
            .Where(path => path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            .Where(path => !IsOfTheMod(path))
            .Select(Fault)
            .OfType<string>()];

    /// <summary>Whether the file is <c>mod.json</c> or a <c>lang/&lt;name&gt;.json</c>, at their one place.</summary>
    private static bool IsOfTheMod(string path) => path[(CoreLayout.Mod.Length + 1)..].Split('/') switch
    {
        ["mod.json"] => true,
        ["lang", var name] => name.Length > ".json".Length && name.EndsWith(".json", StringComparison.Ordinal),
        _ => false,
    };

    private static string? Fault(string path)
    {
        var file = path.Split('/')[^1];

        foreach (var (suffix, kind, folder) in Kinds)
        {
            if (file.Length > suffix.Length && file.EndsWith(suffix, StringComparison.Ordinal))
            {
                if (!path.StartsWith($"{CoreLayout.Path}/{folder}/", StringComparison.Ordinal))
                {
                    return $"{path}: {kind}'s data goes under {folder}/.";
                }

                return path == $"{CoreLayout.Path}/Parts/{file}"
                    ? $"{path}: a part's data goes into its own folder under Parts/."
                    : null;
            }
        }

        return $"{path}: name it {string.Join(" or ", Kinds.Select(k => $"<name>{k.Suffix} under {k.Folder}/"))}.";
    }
}
