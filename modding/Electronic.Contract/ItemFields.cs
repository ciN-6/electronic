namespace Electronic.Contract;

/// <summary>
/// One object of the merged data of an item, which knows its path. A required getter refuses an absent field; an
/// optional one returns null. Both refuse a value of another JSON type. It is only usable while the reader runs.
/// </summary>
public abstract class ItemFields
{
    /// <summary>The id of the item.</summary>
    public abstract string Id { get; }

    /// <summary>The names of its fields, in the order of the data, for an object whose names are ids.</summary>
    public abstract IReadOnlyList<string> Names { get; }

    public abstract string Text(string field);
    public abstract string? OptionalText(string field);
    public abstract int Integer(string field);
    public abstract int? OptionalInteger(string field);
    public abstract double Number(string field);
    public abstract double? OptionalNumber(string field);
    public abstract decimal Decimal(string field);
    public abstract decimal? OptionalDecimal(string field);
    public abstract bool Flag(string field);
    public abstract bool? OptionalFlag(string field);
    public abstract ItemFields Object(string field);
    public abstract ItemFields? OptionalObject(string field);

    /// <summary>An object whose fields are objects, each with its name, in the order of the data: grades, controls.</summary>
    public abstract IReadOnlyList<KeyValuePair<string, ItemFields>> Objects(string field);

    public abstract IReadOnlyList<KeyValuePair<string, ItemFields>>? OptionalObjects(string field);
    public abstract IReadOnlyList<ItemValue> List(string field);
    public abstract IReadOnlyList<ItemValue>? OptionalList(string field);

    /// <summary>
    /// The class a field names, looked up in the private assembly of the mod that gave the field. It is public,
    /// implements <typeparamref name="T"/> and has a public constructor with no parameter, or that mod is refused, as it
    /// is when the constructor throws while loading.
    /// </summary>
    public abstract ItemClass<T> Class<T>(string field)
        where T : class;

    public abstract ItemClass<T>? OptionalClass<T>(string field)
        where T : class;

    /// <summary>The exception a reader throws to refuse the value of <paramref name="field"/>.</summary>
    public abstract Exception Refuse(string field, Message reason);
}
