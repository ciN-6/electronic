namespace Electronic.Architecture.Tests;

/// <summary>The files of a repository, the real one or a faulty one written by a test.</summary>
internal static class Repository
{
    /// <summary>The root of the repository the tests were built from.</summary>
    public static string Root => Electronic.Tests.RepositoryRoot.Path;

    // Assert.Empty would cut each fault short, before it says where the object goes.
    public static void AssertNoFault(IReadOnlyList<string> faults) =>
        Assert.True(faults.Count == 0, string.Join(Environment.NewLine, faults));

    /// <summary>
    /// The files under <paramref name="folder"/>, as paths from the root with '/', build outputs excepted.
    /// </summary>
    public static IEnumerable<string> Files(string root, string folder = "")
    {
        var start = Path.Combine(root, folder);
        if (!Directory.Exists(start))
            return [];

        return Directory.EnumerateFiles(start, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'))
            .Where(path => !IsIgnored(path))
            .Order(StringComparer.Ordinal);
    }

    private static bool IsIgnored(string path)
    {
        var folders = path.Split('/')[..^1];

        // A folder such as .git or .claude at the root holds no source of this repository, but may hold copies of it.
        return folders.Contains("bin") || folders.Contains("obj") || (folders.Length > 0 && folders[0].StartsWith('.'));
    }

}
