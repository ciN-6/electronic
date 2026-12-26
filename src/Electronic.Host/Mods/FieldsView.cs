using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>A merged object as its reader sees it. <c>prefix</c> is its dotted path, ending with a dot.</summary>
internal sealed class FieldsView(ItemRead read, MergedObject node, string prefix) : ItemFields
{
    public override string Id => read.Id;

    public override IReadOnlyList<string> Names
    {
        get
        {
            read.Use();
            return [.. node.Fields.Keys];
        }
    }

    public override string Text(string field) => read.TextOf(Required(field), prefix + field);
    public override string? OptionalText(string field) =>
        Find(field) is { } found ? read.TextOf(found, prefix + field) : null;

    public override int Integer(string field) => read.IntegerOf(Required(field), prefix + field);
    public override int? OptionalInteger(string field) =>
        Find(field) is { } found ? read.IntegerOf(found, prefix + field) : null;

    public override double Number(string field) => read.NumberOf(Required(field), prefix + field);
    public override double? OptionalNumber(string field) =>
        Find(field) is { } found ? read.NumberOf(found, prefix + field) : null;

    public override decimal Decimal(string field) => read.DecimalOf(Required(field), prefix + field);
    public override decimal? OptionalDecimal(string field) =>
        Find(field) is { } found ? read.DecimalOf(found, prefix + field) : null;

    public override bool Flag(string field) => read.FlagOf(Required(field), prefix + field);
    public override bool? OptionalFlag(string field) =>
        Find(field) is { } found ? read.FlagOf(found, prefix + field) : null;

    public override ItemFields Object(string field) => read.ObjectOf(Required(field), prefix + field);
    public override ItemFields? OptionalObject(string field) =>
        Find(field) is { } found ? read.ObjectOf(found, prefix + field) : null;

    public override IReadOnlyList<KeyValuePair<string, ItemFields>> Objects(string field) =>
        Named(Required(field), prefix + field);

    public override IReadOnlyList<KeyValuePair<string, ItemFields>>? OptionalObjects(string field) =>
        Find(field) is { } found ? Named(found, prefix + field) : null;

    public override IReadOnlyList<ItemValue> List(string field) => read.ListOf(Required(field), prefix + field);
    public override IReadOnlyList<ItemValue>? OptionalList(string field) =>
        Find(field) is { } found ? read.ListOf(found, prefix + field) : null;

    public override ItemClass<T> Class<T>(string field) => read.ClassOf<T>(Required(field), prefix + field);
    public override ItemClass<T>? OptionalClass<T>(string field) =>
        Find(field) is { } found ? read.ClassOf<T>(found, prefix + field) : null;

    /// <summary>Whether a mod's <c>null</c> left the field out.</summary>
    public bool TookOut(string field) => node.TakenOut.ContainsKey(field);

    public override Exception Refuse(string field, Message reason)
    {
        read.Use();
        return new ItemRefusal(read, RefusalKind.Refused, prefix + field, node.Closest(field), reason);
    }

    private MergedNode? Find(string field)
    {
        read.Use();
        read.Ask(node, field);
        return node.Fields.GetValueOrDefault(field);
    }

    private MergedNode Required(string field) =>
        Find(field) ?? throw new ItemRefusal(read, RefusalKind.Missing, prefix + field, node);

    private List<KeyValuePair<string, ItemFields>> Named(MergedNode found, string path)
    {
        var view = (FieldsView)read.ObjectOf(found, path);
        var named = (MergedObject)found;
        return [.. named.Fields.Keys.Select(name => KeyValuePair.Create(name, view.Object(name)))];
    }
}
