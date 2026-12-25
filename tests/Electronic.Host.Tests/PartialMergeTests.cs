using Electronic.Contract;

namespace Electronic.Host.Tests;

/// <summary>
/// When an item lacks a field, its owner reads fewer of its files to find the one that broke it: nothing read on the
/// way refuses anyone.
/// </summary>
public sealed class PartialMergeTests : IDisposable
{
    private static readonly ExtensionPoint<int> Numbers = new("numbers");

    private readonly TestMods _mods = new();

    public PartialMergeTests()
    {
        _mods.Mod("alpha");
        _mods.Mod("bravo");
    }

    public void Dispose() => _mods.Dispose();

    [Fact]
    public void A_reader_that_throws_on_a_part_of_the_files_refuses_nobody()
    {
        _mods.Mod("owner", TestMods.Code("Owner"));
        _mods.CompileClass(
            "owner", "Owner", "registry.Open(new ExtensionPoint<int>(\"numbers\"), \"counts\", new R());",
            members: """
                class R : IItemReader<int>
                {
                    public int Read(ItemFields f)
                    {
                        if (f.OptionalFlag("boom") == true && f.OptionalFlag("calm") != true)
                            throw new InvalidOperationException();
                        return f.Integer("number");
                    }
                }
                """);
        _mods.Mod("user", TestMods.After("owner"), TestMods.Code("User"));
        _mods.CompileClass("user", "User");
        _mods.Write("user", "counts/a.json", """{ "boom": true }""");
        _mods.Mod("yet", TestMods.After("user"));
        _mods.Write("yet", "counts/a.json", """{ "calm": true }""");

        var loaded = _mods.Load();

        Assert.Empty(loaded.Refused);
        Assert.Single(loaded.Logged("ignored-item"));
    }

    // The price is read first: refused, the reader never said whether a name was there to be taken out.
    [Fact]
    public void A_part_refused_before_the_missing_field_was_read_did_not_hold_it()
    {
        _mods.Write("alpha", "counts/a.json", """{ "price": -1 }""");
        _mods.Write("bravo", "counts/a.json", """{ "price": 2 }""");

        var loaded = Load();

        Assert.Empty(loaded.Refused);
        Assert.Single(loaded.Logged("ignored-item"));
    }

    [Fact]
    public void A_mod_that_takes_a_field_out_of_an_item_with_a_refused_value_broke_it()
    {
        _mods.Write("alpha", "counts/a.json", """{ "name": 1, "price": -1 }""");
        _mods.Write("bravo", "counts/a.json", """{ "price": null }""");

        var loaded = Load();

        loaded.Refusal("bravo", "missing-field-broken");
        // Without it, the value is read at last.
        loaded.Refusal("alpha", "refused-value");
    }

    private Host.Mods.LoadedMods Load() =>
        _mods.Load(new HostMod { Registering = r => r.Open(Numbers, "counts", new PriceFirst()) });

    private sealed class PriceFirst : IItemReader<int>
    {
        public int Read(ItemFields item)
        {
            if (item.Integer("price") < 0)
                throw item.Refuse("price", new Message("test.negative"));

            return item.Integer("name");
        }
    }
}
