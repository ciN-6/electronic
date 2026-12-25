using Electronic.Tests;

namespace Electronic.Integration.Tests;

/// <summary>The real executable, on a copy of its output with a faulty mod added.</summary>
public sealed class ProgramTests : IDisposable
{
    private readonly TemporaryFolder _folder = new("integration-");

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task The_program_tells_which_mods_loaded_on_the_console_and_in_its_log()
    {
        var program = Path.Combine(_folder.Path, "program");
        var data = Path.Combine(_folder.Path, "data");
        ProgramOutput.CopyTo(ProgramOutput.Folder, program);
        ProgramOutput.AddFaultyMod(Path.Combine(program, "mods"));

        var (exitCode, output, errors) = await Dotnet.Run(
            _folder.Path, Path.Combine(program, "Electronic.App.dll"), "--data", data, "--report-only");

        Assert.True(exitCode == 0, output + errors);
        Assert.Contains("core 0.1.0 — Core (shipped)", output);
        Assert.Contains("!!   faulty 2.0.0: The assembly Faulty.dll", output);
        Assert.True(Directory.Exists(Path.Combine(data, "mods")));
        Assert.Equal(output, File.ReadAllText(Path.Combine(data, "log.txt")));
    }

}
