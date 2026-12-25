using Electronic.Contract;

namespace Electronic.Host.Tests;

/// <summary>A field that was taken out is the business of the mod that took it, until another gives it again.</summary>
public sealed class RemovedFieldTests : IDisposable
{
    private readonly TestMods _mods = new();
    private readonly string _removing;

    public RemovedFieldTests()
    {
        _mods.Mod("alpha");
        _mods.Mod("bravo");
        _mods.Mod("charlie");
        _mods.Write("alpha", "things/lamp.json", """{ "name": "Lamp", "price": 8, "size": { "width": 1, "height": 2 } }""");
        _removing = _mods.Write("bravo", "things/lamp.json", """{ "size": { "height": null } }""");
        _mods.Write("charlie", "things/lamp.json", """{ "price": 2, "size": { "width": 3 } }""");
    }

    public void Dispose() => _mods.Dispose();

    private Host.Mods.LoadedMods Refusing(string field) => _mods.Load(new HostMod
    {
        Checking = items =>
        {
            var lamp = items.Items(HostMod.Things).FirstOrDefault();
            if (lamp is { Item.Size: "1x" or "3x" })
                items.Refuse(HostMod.Things, "lamp", field, new Message("test.wanted"));
        },
    });

    [Theory]
    [InlineData("size.height")]
    [InlineData("size.height.deeper")]
    public void A_refusal_of_a_field_taken_out_refuses_the_mod_that_took_it(string field)
    {
        var loaded = Refusing(field);

        Assert.Equal(["bravo"], loaded.RefusedIds());
        Assert.Equal(_removing, loaded.Refusal("bravo", "item").File);
    }

    [Fact]
    public void A_field_given_again_is_no_longer_the_business_of_the_mod_that_took_it()
    {
        _mods.Mod("delta");
        _mods.Write("delta", "things/lamp.json", """{ "size": { "height": 4 } }""");

        var loaded = _mods.Load(new HostMod
        {
            Checking = items =>
            {
                if (items.Items(HostMod.Things).Any(lamp => lamp.Item.Size == "3x4"))
                    items.Refuse(HostMod.Things, "lamp", "size.height", new Message("test.wanted"));
            },
        });

        loaded.Refusal("delta", "item");
        Assert.DoesNotContain("bravo", loaded.RefusedIds());
    }
}
