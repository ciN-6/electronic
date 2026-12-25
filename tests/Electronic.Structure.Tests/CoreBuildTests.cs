using System.Diagnostics;

namespace Electronic.Structure.Tests;

/// <summary>
/// The analyzer in the real build of Core, on a copy of the repository: the tests in memory would pass even if Core never
/// loaded it.
/// </summary>
public sealed class CoreBuildTests : IDisposable
{
    private readonly string _copy = Directory.CreateTempSubdirectory("structure-").FullName;

    // A loaded analyzer may still be locked on Windows: the folder is then left to the system.
    public void Dispose()
    {
        try
        {
            Directory.Delete(_copy, recursive: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }

    [Fact]
    public async Task The_build_of_Core_fails_on_a_folder_that_sees_another()
    {
        var root = RepositoryRoot();
        foreach (var folder in (string[])["mods/core", "modding", "tools"])
            Copy(root, folder);
        foreach (var file in (string[])["Directory.Build.props", "global.json"])
            File.Copy(Path.Combine(root, file), Path.Combine(_copy, file));
        // Names no file of the real Core would take.
        Write("Panels/TrespassedPanel.cs", "namespace Core.Panels;\n\npublic class TrespassedPanel;\n");
        Write("Rules/TrespassingRule.cs",
            "namespace Core.Rules;\n\npublic class TrespassingRule : Core.Panels.TrespassedPanel;\n");

        var (exitCode, output) = await Build(Path.Combine(_copy, "mods", "core", "Core", "Core.csproj"));

        Assert.True(exitCode != 0, output);
        var errors = output.Split('\n').Where(line => line.Contains(": error ", StringComparison.Ordinal)).ToList();
        Assert.True(errors.Count > 0, output);
        Assert.All(errors, error =>
        {
            Assert.Contains("TrespassingRule.cs(3,", error);
            Assert.Contains("error ELS0001: Core.Rules names Core.Panels", error);
        });
    }

    private async Task<(int ExitCode, string Output)> Build(string project)
    {
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            WorkingDirectory = _copy,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        // No build server nor reused node: nothing keeps running, nor holds the copy.
        foreach (var argument in (string[])["build", project, "--disable-build-servers", "-nodeReuse:false",
            "-p:UseSharedCompilation=false"])
        {
            start.ArgumentList.Add(argument);
        }

        var cancellation = TestContext.Current.CancellationToken;
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(cancellation);
        var errors = process.StandardError.ReadToEndAsync(cancellation);
        await process.WaitForExitAsync(cancellation);

        return (process.ExitCode, await output + await errors);
    }

    private void Copy(string root, string folder)
    {
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, folder), "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(root, file);
            if (relative.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
                continue;

            var target = Path.Combine(_copy, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    private void Write(string file, string source) =>
        File.WriteAllText(Path.Combine(_copy, "mods", "core", "Core", file), source);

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
