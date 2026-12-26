using Electronic.Tests;

namespace Core.Tests.W65C02S;

/// <summary>
/// The CPU reference suites, downloaded by <c>tests/fetch-tests.sh</c> into <c>tests/data/</c>. They are GPL and never
/// committed; a test whose data is missing fails and says how to get it, never skips.
/// </summary>
internal static class TestData
{
    public const string FetchCommand = "sh tests/fetch-tests.sh";

    /// <summary>The path of a file under <c>tests/data/</c>; fails the test if it is not there.</summary>
    public static string File(string relativePath)
    {
        var path = Path.Combine(RepositoryRoot.Path, "tests", "data", relativePath);
        if (!System.IO.File.Exists(path))
            Assert.Fail($"The test data {path} is missing. Download it from the repository root with: {FetchCommand}");
        return path;
    }
}
