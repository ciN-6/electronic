namespace Electronic.Host.Tests;

/// <summary>The same major version, and a minor version installed at least the one asked for.</summary>
public sealed class VersionTests : IDisposable
{
    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    [Theory]
    [InlineData("0.2.0", true)]
    [InlineData("0.1.0", true)]
    [InlineData("0.0.9", true)]
    [InlineData("0.1.7-beta+1", true)]
    [InlineData("0.3.0", true)]
    [InlineData("0.4.0", false)]
    [InlineData("1.0.0", false)]
    public void The_host_version_a_mod_asks_for_is_checked_against_the_contract(string asked, bool accepted)
    {
        _mods.Manifest("alpha", "1.0.0", asked);

        var loaded = _mods.Load();

        if (accepted)
            Assert.Equal(["alpha"], loaded.Ids());
        else
            Assert.Equal((asked, "0.3.0"), (loaded.Refusal("alpha", "host-version").Reason.Arg("version"),
                loaded.Refused[0].Reason.Arg("installed")));
    }

    [Theory]
    [InlineData("0.1.0", true, true)]
    [InlineData("0.2.0", true, true)]
    [InlineData("0.3.0", true, true)]
    [InlineData("0.4.0", true, true)]
    [InlineData("0.5.0", true, true)]
    [InlineData("0.6.0", true, false)]
    [InlineData("0.1.0", false, false)]
    public void The_panels_version_is_checked_against_the_panels_contract(string asked, bool given, bool accepted)
    {
        _mods.Mod("alpha", $"\"panels\": \"{asked}\"");

        var loaded = _mods.Load(panels: given);

        if (accepted)
            Assert.Equal(["alpha"], loaded.Ids());
        else
            loaded.Refusal("alpha", given ? "panels-version" : "no-panels");
    }

    [Theory]
    [InlineData("1.3.0", "1.2.0", true)]
    [InlineData("1.3.0", "1.3.9", true)]
    [InlineData("1.3.0", "1.4.0", false)]
    [InlineData("1.3.0", "2.0.0", false)]
    [InlineData("1.3.0", "0.3.0", false)]
    public void A_dependency_without_a_contract_is_checked_on_its_own_version(string installed, string asked, bool accepted)
    {
        _mods.Manifest("base", installed, "0.1.0");
        _mods.Mod("child", $$""" "dependencies": { "base": "{{asked}}" } """);

        var loaded = _mods.Load();

        if (accepted)
            Assert.Equal(["base", "child"], loaded.Ids());
        else
            Assert.Equal("base", loaded.Refusal("child", "dependencies").Reason.Arg("incompatible"));
    }

    [Theory]
    [InlineData("2.0.0", true)]
    [InlineData("5.0.0", false)]
    public void A_dependency_with_a_contract_is_checked_on_the_version_of_the_contract(string asked, bool accepted)
    {
        _mods.Manifest("base", "5.0.0", "0.1.0", TestMods.Contract("Base.Contract", "2.0.0"));
        _mods.Compile("base", "Base.Contract", "public interface IShape;");
        _mods.Mod("child", $$""" "dependencies": { "base": "{{asked}}" } """);

        Assert.Equal(accepted ? ["base", "child"] : new[] { "base" }, _mods.Load().Ids());
    }
}
