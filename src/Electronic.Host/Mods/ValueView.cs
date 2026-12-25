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

    public override string Text() => ItemRead.TextOf(Used(), path);
    public override int Integer() => ItemRead.IntegerOf(Used(), path);
    public override double Number() => ItemRead.NumberOf(Used(), path);
    public override decimal Decimal() => ItemRead.DecimalOf(Used(), path);
    public override bool Flag() => ItemRead.FlagOf(Used(), path);
    public override ItemFields Object() => read.ObjectOf(Used(), path);
    public override IReadOnlyList<ItemValue> List() => read.ListOf(Used(), path);

    public override Exception Refuse(Message reason) => new ItemRefusal(RefusalKind.Refused, path, node, reason);

    private MergedNode Used()
    {
        read.Use();
        return node;
    }
}
