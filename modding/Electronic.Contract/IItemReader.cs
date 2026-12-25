namespace Electronic.Contract;

/// <summary>Turns the merged data of one item into the item of an extension point.</summary>
public interface IItemReader<T>
{
    /// <summary>
    /// Must be pure: the host may call it several times on one item. Every field it does not ask for is reported as
    /// unknown, so it need not look for them.
    /// </summary>
    T Read(ItemFields item);
}
