using Electronic.Tests;

namespace Electronic.Structure.Tests;

/// <summary>
/// The analyzer in the real build of Core, on a copy of the repository: the tests in memory would pass even if Core never
/// loaded it.
/// </summary>
public sealed class CoreBuildTests : IDisposable
{
    private readonly TemporaryFolder _folder = new("structure-");

    private string Copied => _folder.Path;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task The_build_of_Core_fails_on_a_folder_that_sees_another()
    {
        var root = RepositoryRoot.Path;
        foreach (var folder in (string[])["mods/core", "modding", "tools"])
            Copy(root, folder);
        foreach (var file in (string[])["Directory.Build.props", "global.json"])
            File.Copy(Path.Combine(root, file), Path.Combine(Copied, file));
        // Names no file of the real Core would take.
        Write("Panels/TrespassedPanel.cs", "namespace Core.Panels;\n\npublic class TrespassedPanel;\n");
        Write("Rules/TrespassingRule.cs",
            "namespace Core.Rules;\n\npublic class TrespassingRule : Core.Panels.TrespassedPanel;\n");

        var (exitCode, stdout, stderr) = await Dotnet.Build(
            Copied, "build", Path.Combine(Copied, "mods", "core", "Core", "Core.csproj"));
        var output = stdout + stderr;

        Assert.True(exitCode != 0, output);
        var errors = output.Split('\n').Where(line => line.Contains(": error ", StringComparison.Ordinal)).ToList();
        Assert.True(errors.Count > 0, output);
        Assert.All(errors, error =>
        {
            Assert.Contains("TrespassingRule.cs(3,", error);
            Assert.Contains("error ELS0001: Core.Rules names Core.Panels", error);
        });
    }

    private void Copy(string root, string folder)
    {
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, folder), "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(root, file);
            if (relative.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
                continue;

            var target = Path.Combine(Copied, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    private void Write(string file, string source) =>
        File.WriteAllText(Path.Combine(Copied, "mods", "core", "Core", file), source);
}
