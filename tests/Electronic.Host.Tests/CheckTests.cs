using Electronic.Contract;

namespace Electronic.Host.Tests;

/// <summary>The second pass: what an owner refuses, and what it misses.</summary>
public sealed class CheckTests : IDisposable
{
    private static readonly Message No = new("test.no");

    private readonly TestMods _mods = new();

    public CheckTests()
    {
        _mods.Mod("alpha");
        _mods.Mod("bravo");
        _mods.Mod("charlie");
    }

    public void Dispose() => _mods.Dispose();

    private void Thing(string mod, string id, string json) => _mods.Write(mod, $"things/{id}.json", json);

    private static HostMod Refusing(string? field) => new()
    {
        Checking = items =>
        {
            if (items.Items(HostMod.Things).Any(item => item.Item.Price > 5))
                items.Refuse(HostMod.Things, "lamp", field, No);
        },
    };

    [Theory]
    [InlineData("grades.fast.price", "bravo")]
    [InlineData("grades.fast.gone", "bravo")]
    [InlineData("price", "charlie")]
    [InlineData("name", "alpha")]
    [InlineData(null, "charlie")]
    public void A_refused_item_refuses_the_last_mod_that_gave_the_field(string? field, string blamed)
    {
        Thing("alpha", "lamp", """{ "name": "Lamp", "price": 1 }""");
        Thing("bravo", "lamp", """{ "grades": { "fast": { "price": 1 } } }""");
        Thing("charlie", "lamp", """{ "price": 8 }""");

        var program = field == "price" || field is null
            ? Refusing(field)
            : new HostMod
            {
                Checking = items =>
                {
                    if (items.Items(HostMod.Things).Any(item => item.Item.Grades != ""))
                        items.Refuse(HostMod.Things, "lamp", field, No);
                },
            };
        var loaded = _mods.Load(program);

        // The restart without the blamed mod may blame another: only the first matters here.
        var reason = loaded.Refused.First(mod => mod.Id == blamed).Reason;
        Assert.Equal(("mods.refused.item", "lamp", "test.no"), (reason.Key, reason.Arg("item"), reason.Arg("reason")));
    }

    [Fact]
    public void A_needed_item_taken_out_refuses_the_mod_that_took_it_out()
    {
        Thing("alpha", "lamp", """{ "name": "Lamp", "price": 1, "needs": "socket" }""");
        Thing("alpha", "socket", """{ "name": "Socket", "price": 1 }""");
        Thing("bravo", "socket", "null");
        Thing("charlie", "lamp", """{ "price": 2 }""");

        var loaded = _mods.Load(Needing());

        var reason = loaded.Refusal("bravo", "needed-item").Reason;
        Assert.Equal(("lamp", "needs", "socket"), (reason.Arg("item"), reason.Arg("field"), reason.Arg("needed")));
        Assert.Equal(["alpha", "charlie"], loaded.Ids());
    }

    [Fact]
    public void A_needed_item_nobody_gave_refuses_the_mod_that_named_it()
    {
        Thing("alpha", "lamp", """{ "name": "Lamp", "price": 1 }""");
        Thing("bravo", "lamp", """{ "needs": "nothing" }""");
        Thing("charlie", "lamp", """{ "price": 2 }""");

        _mods.Load(Needing()).Refusal("bravo", "needed-item");
    }

    private static HostMod Needing() => new()
    {
        Checking = items =>
        {
            var things = items.Items(HostMod.Things);
            foreach (var thing in things.Where(t => t.Item.Needs != "" && things.All(other => other.Id != t.Item.Needs)))
                items.Missing(HostMod.Things, thing.Id, "needs", HostMod.Things, thing.Item.Needs, No);
        },
    };

    [Fact]
    public void Checks_run_in_load_order_and_see_every_point_and_the_first_fault_ends_the_pass()
    {
        var seen = new List<string>();
        _mods.Mod("delta", TestMods.Code("Delta"));
        _mods.CompileClass("delta", "Delta", check: """
            foreach (var item in items.Items(new ExtensionPoint<int>("numbers")))
                items.Refuse(new ExtensionPoint<int>("numbers"), item.Id, null, new Message("test.no"));
            """);
        var numbers = new ExtensionPoint<int>("numbers");

        var loaded = _mods.Load(new HostMod
        {
            Registering = r => { r.Open(numbers); r.Add(numbers, "one", 1); },
            Checking = _ => seen.Add("program"),
        });

        // No mod gave the item: the mod whose check refuses it is the one at fault.
        loaded.Refusal("delta", "item");
        Assert.Equal(["program", "program"], seen);
    }

    [Fact]
    public void A_fault_a_mod_swallows_still_refuses()
    {
        Thing("alpha", "lamp", """{ "name": "Lamp", "price": 8 }""");

        var program = new HostMod
        {
            Checking = items =>
            {
                try
                {
                    if (items.Items(HostMod.Things).Count > 0)
                        items.Refuse(HostMod.Things, "lamp", null, No);
                }
                catch (Exception)
                {
                }
            },
        };

        _mods.Load(program).Refusal("alpha", "item");
    }
}
