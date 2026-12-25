namespace Electronic.Contract;

/// <summary>What a JSON value is.</summary>
public enum ItemValueKind
{
    Null,
    Text,
    Number,
    Flag,
    Object,
    List,
}

/// <summary>One element of a list. Each getter refuses a value of another kind.</summary>
public abstract class ItemValue
{
    public abstract ItemValueKind Kind { get; }

    public abstract string Text();
    public abstract int Integer();
    public abstract double Number();
    public abstract decimal Decimal();
    public abstract bool Flag();
    public abstract ItemFields Object();
    public abstract IReadOnlyList<ItemValue> List();

    /// <summary>The exception a reader throws to refuse this element.</summary>
    public abstract Exception Refuse(Message reason);
}
