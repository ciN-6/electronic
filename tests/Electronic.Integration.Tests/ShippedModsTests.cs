using Electronic.App;
using Electronic.Contract.Panels;
using Electronic.Host;
using Electronic.Host.Mods;
using Electronic.Tests;

namespace Electronic.Integration.Tests;

/// <summary>The real <c>core</c> and <c>sandbox</c>, as the build of the program installs it, through the loader.</summary>
public sealed class ShippedModsTests : IDisposable
{
    private readonly TemporaryFolder _player = new("integration-");

    public void Dispose() => _player.Dispose();

    [Fact]
    public void The_shipped_core_and_sandbox_load()
    {
        var mods = Load();

        Assert.Equal(
            [("core", "0.1.0", true), ("sandbox", "0.1.0", true)],
            mods.Mods.Select(mod => (mod.Manifest.Id, mod.Manifest.Version.Text, mod.Shipped)));
        Assert.Empty(mods.Refused);
        Assert.Empty(mods.Log);
    }

    [Fact]
    public void A_faulty_mod_beside_them_is_refused_and_they_still_load()
    {
        ProgramOutput.AddFaultyMod(_player.Path);

        var mods = Load();

        Assert.Equal(["core", "sandbox"], mods.Mods.Select(mod => mod.Manifest.Id));
        var faulty = Assert.Single(mods.Refused);
        Assert.Equal(("faulty", "mods.refused.missing-assembly"), (faulty.Id, faulty.Reason.Key));
    }

    // No assembly of the program or of a contract goes with the mod, and none of the mod beside the program.
    [Fact]
    public void The_mod_and_the_program_keep_their_assemblies_apart()
    {
        var core = Path.Combine(ProgramOutput.Folder, "mods", "core");

        Assert.Equal(
            ["Core.Contract.dll", "Core.dll"],
            Directory.GetFiles(core, "*.dll", SearchOption.AllDirectories).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Empty(Directory.GetFiles(ProgramOutput.Folder, "Core.*"));
        Assert.Empty(Directory.GetFiles(ProgramOutput.Folder, "Sandbox.*"));
    }

    private LoadedMods Load() => ModLoader.Load(new(Path.Combine(ProgramOutput.Folder, "mods"), _player.Path)
    {
        Program = new AppRegistration(),
        PanelsContract = typeof(IPanel).Assembly,
    });
}
