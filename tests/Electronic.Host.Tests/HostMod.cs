using Electronic.Contract;

namespace Electronic.Host.Tests;

/// <summary>An item of the point the tests' program opens, its parts written out so that two compare whole.</summary>
internal sealed record Thing(string Name, decimal Price, string Grades = "", string Tags = "", string Size = "", string Needs = "");

internal sealed class ThingReader : IItemReader<Thing>
{
    public Thing Read(ItemFields item)
    {
        var name = item.Text("name");
        var price = item.Decimal("price");
        if (price < 0)
            throw item.Refuse("price", new Message("test.negative"));

        var grades = item.OptionalObjects("grades")?.Select(grade => $"{grade.Key}={grade.Value.Decimal("price")}") ?? [];
        var tags = item.OptionalList("tags")?.Select(Tag) ?? [];
        var size = item.OptionalObject("size") is { } box ? $"{box.Integer("width")}x{box.OptionalInteger("height")}" : "";
        return new(name, price, string.Join(' ', grades), string.Join(' ', tags), size, item.OptionalText("needs") ?? "");
    }

    private static string Tag(ItemValue value) => value.Kind switch
    {
        ItemValueKind.Null => "-",
        ItemValueKind.Object => value.Object().Text("name"),
        ItemValueKind.List => "[" + string.Join(',', value.List().Select(Tag)) + "]",
        _ => value.Text(),
    };
}

/// <summary>The program's own mod class: it opens <c>things</c>, fed by the folder of that name.</summary>
internal sealed class HostMod : IModClass
{
    public static readonly ExtensionPoint<Thing> Things = new("things");

    public Action<IModRegistry>? Registering { get; init; }

    public Action<IModItems>? Checking { get; init; }

    public void Register(IModRegistry registry)
    {
        registry.Open(Things, "things", new ThingReader());
        Registering?.Invoke(registry);
    }

    public void Check(IModItems items) => Checking?.Invoke(items);
}
