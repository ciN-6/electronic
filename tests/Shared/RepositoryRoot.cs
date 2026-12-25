namespace Electronic.Tests;

/// <summary>The repository the tests were built from.</summary>
internal static class RepositoryRoot
{
    public static string Path { get; } = Find();

    private static string Find()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(System.IO.Path.Combine(folder.FullName, "Electronic.slnx")))
                return folder.FullName;
        }

        throw new DirectoryNotFoundException($"Electronic.slnx not found above {AppContext.BaseDirectory}.");
    }
}
