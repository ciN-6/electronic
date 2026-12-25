using Electronic.Tests;

namespace Electronic.Analyzers.Tests;

/// <summary>
/// The analyzer is wired into the real projects: building the engine or Core with an unseeded <c>System.Random</c> and a
/// mutable static field in it fails, except under Core.Panels.
/// </summary>
/// <remarks>
/// Each test copies the sources to its own temporary folder, adds one file and builds there: an <c>.editorconfig</c>
/// section only reaches the files beneath it, and nothing is left in the repository if a test dies. One class for each
/// build, so that xunit runs them in parallel.
/// </remarks>
public static class Build
{
    private const string Engine = "src/Electronic.Simulation/Electronic.Simulation.csproj";
    private const string Core = "mods/core/Core/Core.csproj";

    private const string Nondeterministic =
        """
        internal static class Nondeterministic
        {
            internal static object Create() => new System.Random();
            private static int _count;
            internal static int Next() => ++_count;
        }
        """;

    public sealed class Of_the_engine
    {
        [Fact]
        public async Task An_unseeded_Random_or_mutable_static_state_fails_it() =>
            AssertRefused(await With(Engine, "src/Electronic.Simulation/Nondeterministic.cs"));
    }

    public sealed class Of_the_parts_of_Core
    {
        [Fact]
        public async Task An_unseeded_Random_or_mutable_static_state_fails_it() =>
            AssertRefused(await With(Core, "mods/core/Core/Parts/Nondeterministic.cs"));
    }

    public sealed class Of_the_panels_of_Core
    {
        [Fact]
        public async Task An_unseeded_Random_and_mutable_static_state_pass()
        {
            var (exitCode, output) = await With(Core, "mods/core/Core/Panels/Nondeterministic.cs");

            Assert.True(exitCode == 0, output);
        }
    }

    private static void AssertRefused((int ExitCode, string Output) build)
    {
        Assert.NotEqual(0, build.ExitCode);
        Assert.Contains("Nondeterministic.cs(3,40): error ELD0001", build.Output);
        Assert.Contains("Nondeterministic.cs(4,24): error ELD0002", build.Output);
    }

    /// <summary>Builds <paramref name="project"/> from a copy of the sources with one more file at <paramref name="added"/>.</summary>
    private static async Task<(int ExitCode, string Output)> With(string project, string added)
    {
        using var copy = new TemporaryFolder("determinism-build-");
        CopySources(RepositoryRoot.Path, copy.Path);
        await File.WriteAllTextAsync(Path.Combine(copy.Path, added), Nondeterministic, TestContext.Current.CancellationToken);

        var (exitCode, output, errors) = await Dotnet.Build(copy.Path, "build", project);
        return (exitCode, output + errors);
    }

    // The files at the root (global.json, Directory.Build.props and the like) and the folders the two projects build from.
    private static void CopySources(string root, string copy)
    {
        foreach (var file in Directory.GetFiles(root))
            File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));

        foreach (var folder in (string[])["src", "modding", "mods"])
            CopyFolder(Path.Combine(root, folder), Path.Combine(copy, folder));
    }

    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from))
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));

        foreach (var folder in Directory.GetDirectories(from))
        {
            var name = Path.GetFileName(folder);
            if (name is not ("bin" or "obj"))
                CopyFolder(folder, Path.Combine(to, name));
        }
    }
}
