namespace Electronic.Architecture.Tests;

/// <summary>
/// <c>Core.Rules</c> names no part. The id of a part is the name of its <c>.part.json</c> up to the first dot.
/// </summary>
internal static class RulesNameNoPartRule
{
    public static IReadOnlyList<string> Faults(string root) =>
        SourceStrings.Faults(root, CoreLayout.Path + "/Rules", Ids(root),
            "is the id of a part: the rules name none; only techs and validations do.");

    private static HashSet<string> Ids(string root) =>
        Repository.Files(root, CoreLayout.Path)
            .Where(path => path.EndsWith(".part.json", StringComparison.Ordinal))
            .Select(path => path.Split('/')[^1].Split('.')[0])
            .ToHashSet(StringComparer.Ordinal);
}
