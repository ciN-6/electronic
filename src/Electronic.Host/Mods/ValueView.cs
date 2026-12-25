using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>An element of a list as its reader sees it.</summary>
internal sealed class ValueView(ItemRead read, MergedNode node, string path) : ItemValue
{
    public override ItemValueKind Kind => node switch
    {
        MergedObject => ItemValueKind.Object,
        MergedList => ItemValueKind.List,
        MergedValue value => value.Value.ValueKind switch
        {
            System.Text.Json.JsonValueKind.String => ItemValueKind.Text,
            System.Text.Json.JsonValueKind.Number => ItemValueKind.Number,
            System.Text.Json.JsonValueKind.Null => ItemValueKind.Null,
            _ => ItemValueKind.Flag,
        },
        _ => throw new InvalidOperationException(),
    };

    public override string Text() => read.TextOf(Used(), path);
    public override int Integer() => read.IntegerOf(Used(), path);
    public override double Number() => read.NumberOf(Used(), path);
    public override decimal Decimal() => read.DecimalOf(Used(), path);
    public override bool Flag() => read.FlagOf(Used(), path);
    public override ItemFields Object() => read.ObjectOf(Used(), path);
    public override IReadOnlyList<ItemValue> List() => read.ListOf(Used(), path);

    public override Exception Refuse(Message reason) =>
        new ItemRefusal(read, RefusalKind.Refused, path, Used(), reason);

    private MergedNode Used()
    {
        read.Use();
        return node;
    }
}
