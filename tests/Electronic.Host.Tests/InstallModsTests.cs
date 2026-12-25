using Electronic.Tests;

namespace Electronic.Host.Tests;

/// <summary>mods/InstallMods.targets in a real build of a mod written for the test.</summary>
public sealed class InstallModsTests : IDisposable
{
    private readonly TemporaryFolder _folder = new("install-");

    // A path with what a property function or an item list could trip on.
    private string Root => Path.Combine(_folder.Path, "o'brien x (1)");

    public void Dispose() => _folder.Dispose();

    private void Program(string library = "")
    {
        var targets = Path.Combine(RepositoryRoot.Path, "mods", "InstallMods.targets");
        Write("global.json", File.ReadAllText(Path.Combine(RepositoryRoot.Path, "global.json")));
        Write("program/Program.csproj", $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
              <ItemGroup><Mod Include="tiny" Folder="../tiny" Projects="../tiny/Tiny/Tiny.csproj" /></ItemGroup>
              <Import Project="{targets}" />
            </Project>
            """);
        Write("tiny/Tiny/Tiny.csproj", $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework>{library}</PropertyGroup>
            </Project>
            """);
        Write("tiny/mod.json", "{}");
    }

    [Fact]
    public async Task A_build_renames_the_suffixed_files_and_drops_what_has_no_source()
    {
        Program();
        Write("tiny/things/led.part.json", "{}");
        Write("tiny/things/lcd.partial.part.json", "{}");
        Write("tiny/things/deep/logic.tech.json", "{}");
        Write("tiny/things/free.mode.json", "{}");
        Write("tiny/things/kept.json", "{}");
        Write("tiny/things/it's here.json", "{}");
        Write("tiny/things/README.md", "");
        Write("tiny/things/gone.json", "{}");

        await Build("build");

        Assert.Equal(
            [
                "Tiny.dll", "Tiny.pdb", "mod.json", "modes/free.json", "parts/lcd.json", "parts/led.json",
                "techs/logic.json", "things/gone.json", "things/it's here.json", "things/kept.json",
            ],
            Installed("bin", "Debug", "net10.0"));

        File.Delete(Path.Combine(Root, "tiny", "things", "gone.json"));
        await Build("build");

        Assert.DoesNotContain("things/gone.json", Installed("bin", "Debug", "net10.0"));
    }

    [Theory]
    [InlineData("none")]
    [InlineData("embedded")]
    public async Task A_library_with_no_symbol_file_is_installed(string symbols)
    {
        Program($"<DebugType>{symbols}</DebugType>");

        await Build("build");

        Assert.Equal(["Tiny.dll", "mod.json"], Installed("bin", "Debug", "net10.0"));
    }

    [Fact]
    public async Task A_publish_installs_the_mods_too()
    {
        Program();
        Write("tiny/things/led.part.json", "{}");

        // Not -o: the SDK's own publish fails on an absolute folder with an apostrophe.
        await Build("publish");

        Assert.Equal(
            ["Tiny.dll", "Tiny.pdb", "mod.json", "parts/led.json"], Installed("bin", "Debug", "net10.0", "publish"));
    }

    [Theory]
    [InlineData("tiny/a/led.part.json", "tiny/b/led.part.json")]
    [InlineData("tiny/a/led.part.json", "tiny/parts/led.json")]
    [InlineData("tiny/a/led.one.part.json", "tiny/a/led.two.part.json")]
    public async Task Two_files_for_one_destination_stop_the_build_which_names_both(string first, string second)
    {
        Program();
        Write(first, "{}");
        Write(second, "{}");

        var (exitCode, output) = await Run("build");

        Assert.True(exitCode != 0, output);
        var error = output.Split('\n').First(line => line.Contains(": error ", StringComparison.Ordinal));
        Assert.Contains(Native(first), error);
        Assert.Contains(Native(second), error);
    }

    // The end of a path, as this system writes it.
    private static string Native(string file) => file.Replace('/', Path.DirectorySeparatorChar);

    private List<string> Installed(params string[] output)
    {
        var installed = Path.Combine([Root, "program", .. output, "mods", "tiny"]);
        return [.. Directory.EnumerateFiles(installed, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(installed, file).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)];
    }

    private async Task<(int ExitCode, string Output)> Run(string command, params string[] more)
    {
        var (exitCode, output, errors) = await Dotnet.Build(Root, command, ["program/Program.csproj", "-c", "Debug", .. more]);
        return (exitCode, output + errors);
    }

    private async Task Build(string command, params string[] more)
    {
        var (exitCode, output) = await Run(command, more);
        Assert.True(exitCode == 0, output);
    }

    private void Write(string file, string text)
    {
        var path = Path.Combine(Root, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}
