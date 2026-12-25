using System.Diagnostics;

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
        var copy = Directory.CreateTempSubdirectory("determinism-build-").FullName;
        try
        {
            CopySources(RepositoryRoot(), copy);
            await File.WriteAllTextAsync(Path.Combine(copy, added), Nondeterministic, TestContext.Current.CancellationToken);

            return await Dotnet(copy, "build", project, "--disable-build-servers");
        }
        finally
        {
            Directory.Delete(copy, recursive: true);
        }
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

    private static async Task<(int ExitCode, string Output)> Dotnet(string folder, params string[] arguments)
    {
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        // The test may itself run under MSBuild, whose variables would steer the inner build.
        var steering = start.Environment.Keys.Where(key => key.StartsWith("MSBUILD", StringComparison.OrdinalIgnoreCase));
        foreach (var variable in steering.ToList())
            start.Environment.Remove(variable);

        var cancellation = TestContext.Current.CancellationToken;
        using var process = Process.Start(start)!;
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(cancellation);
            var error = process.StandardError.ReadToEndAsync(cancellation);
            await process.WaitForExitAsync(cancellation);

            return (process.ExitCode, await output + await error);
        }
        finally
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
    }

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Electronic.slnx")))
                return folder.FullName;
        }

        throw new DirectoryNotFoundException($"Electronic.slnx not found above {AppContext.BaseDirectory}.");
    }
}
