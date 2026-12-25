using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using Electronic.Contract;
using Electronic.Host.Mods;

namespace Electronic.Host.Tests;

/// <summary>The two test mods of signs, as the build installs them beside the tests.</summary>
public sealed class InstalledTestModsTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "mods");

    // Loaded once for the class: each call would load its own copy of the contract.
    private static readonly Lazy<LoadedMods> Loaded =
        new(() => ModLoader.Load(new(Folder, Path.Combine(Folder, "none")) { Program = new HostRegistration() }));

    [Fact]
    public void The_test_mods_load_with_nothing_refused_nor_ignored()
    {
        Assert.Empty(Loaded.Value.Refused);
        Assert.Equal(["test-parts", "test-cheap-parts", "test-signs", "test-more-signs"], Loaded.Value.Ids());
        Assert.Equal(["override", "override"], Loaded.Value.Log.Select(message => message.Key.Split('.')[^1]));
        Assert.Contains("sign.stop", Loaded.Value.Texts["en"].Keys);
    }

    [Theory]
    [InlineData("test-signs", "TestSigns.Contract.dll,TestSigns.Contract.pdb,TestSigns.dll,TestSigns.pdb,lang/en.json,mod.json,signs/crossing.json,signs/stop.json")]
    [InlineData("test-more-signs", "TestMoreSigns.dll,TestMoreSigns.pdb,mod.json,signs/school.json,signs/stop.json")]
    public void The_build_installs_each_mod_with_no_copy_of_a_contract(string id, string files)
    {
        var mod = Path.Combine(Folder, id);

        Assert.Equal(
            files.Split(','),
            Directory.EnumerateFiles(mod, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(mod, file).Replace('\\', '/'))
                .Order(StringComparer.Ordinal));
    }

    [Fact]
    public void The_second_mod_adds_its_items_through_the_contract_of_the_first_loaded_once()
    {
        var signs = Signs();

        Assert.Equal(["crossing", "stop", "detour", "school"], signs.Select(sign => sign.Id));
        Assert.Single(signs.Select(sign => sign.Item.GetType()).Distinct());
        Assert.Single(
            AssemblyLoadContext.All.SelectMany(context => context.Assemblies),
            assembly => assembly.GetName().Name == "TestSigns.Contract"
                && assembly.Location.StartsWith(Folder, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void The_second_mod_changes_one_field_of_an_item_of_the_first_and_nothing_else()
    {
        var both = Signs().ToDictionary(sign => sign.Id, sign => JsonSerializer.Serialize(sign.Item, sign.Item.GetType()));
        var expected = File.ReadAllText(Path.Combine(Folder, "test-signs", "signs", "stop.json"));

        Assert.Contains("\"size\": 3", expected);
        Assert.Equal(
            """{"Text":"sign.stop","Size":5,"Colour":"red","Marks":[{"Name":"border","Width":2},{"Name":"word","Width":1}]}""",
            both["stop"]);
        Assert.Equal(
            """{"Text":"sign.crossing","Size":2,"Colour":null,"Marks":[]}""",
            both["crossing"]);
    }

    /// <summary>The signs, whose type the tests only know once loaded.</summary>
    private static List<(string Id, object Item)> Signs()
    {
        _ = Loaded.Value;
        var contract = AssemblyLoadContext.All.SelectMany(context => context.Assemblies).Single(
            assembly => assembly.GetName().Name == "TestSigns.Contract"
                && assembly.Location.StartsWith(Folder, StringComparison.OrdinalIgnoreCase));
        var point = contract.GetType("TestSigns.Contract.SignPoints", throwOnError: true)!.GetField("Signs")!.GetValue(null)!;
        var items = typeof(LoadedMods).GetMethod(nameof(LoadedMods.Items))!
            .MakeGenericMethod(point.GetType().GetGenericArguments())
            .Invoke(Loaded.Value, [point])!;

        return [.. ((System.Collections.IEnumerable)items).Cast<object>().Select(item => (
            (string)item.GetType().GetProperty("Id")!.GetValue(item)!,
            item.GetType().GetProperty("Item")!.GetValue(item)!))];
    }
}
