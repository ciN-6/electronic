using System.Diagnostics;

namespace Electronic.Host.Tests;

/// <summary>mods/InstallMods.targets in a real build of a mod written for the test.</summary>
public sealed class InstallModsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("install-").FullName;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }

    [Fact]
    public async Task A_build_renames_the_suffixed_files_and_drops_what_has_no_source()
    {
        var targets = Path.Combine(RepositoryRoot(), "mods", "InstallMods.targets");
        Write("global.json", File.ReadAllText(Path.Combine(RepositoryRoot(), "global.json")));
        Write("program/Program.csproj", $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
              <ItemGroup><Mod Include="tiny" Folder="../tiny" Projects="../tiny/Tiny/Tiny.csproj" /></ItemGroup>
              <Import Project="{targets}" />
            </Project>
            """);
        Write("tiny/Tiny/Tiny.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
            </Project>
            """);
        Write("tiny/mod.json", "{}");
        Write("tiny/things/led.part.json", "{}");
        Write("tiny/things/deep/logic.tech.json", "{}");
        Write("tiny/things/free.mode.json", "{}");
        Write("tiny/things/kept.json", "{}");
        Write("tiny/things/README.md", "");
        Write("tiny/things/gone.json", "{}");

        await Build();

        Assert.Equal(
            [
                "Tiny.dll", "Tiny.pdb", "mod.json", "modes/free.json", "parts/led.json", "techs/logic.json",
                "things/gone.json", "things/kept.json",
            ],
            Installed());

        File.Delete(Path.Combine(_root, "tiny", "things", "gone.json"));
        await Build();

        Assert.DoesNotContain("things/gone.json", Installed());
    }

    private List<string> Installed()
    {
        var installed = Path.Combine(_root, "program", "bin", "Debug", "net10.0", "mods", "tiny");
        return [.. Directory.EnumerateFiles(installed, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(installed, file).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)];
    }

    private async Task Build()
    {
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            WorkingDirectory = _root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        // No build server nor reused node: nothing keeps running, nor holds the folder.
        foreach (var argument in (string[])["build", "program/Program.csproj", "-c", "Debug", "--disable-build-servers",
            "-nodeReuse:false", "-p:UseSharedCompilation=false"])
        {
            start.ArgumentList.Add(argument);
        }

        var cancellation = TestContext.Current.CancellationToken;
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(cancellation);
        var errors = process.StandardError.ReadToEndAsync(cancellation);
        await process.WaitForExitAsync(cancellation);

        Assert.True(process.ExitCode == 0, await output + await errors);
    }

    private void Write(string file, string text)
    {
        var path = Path.Combine(_root, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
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
