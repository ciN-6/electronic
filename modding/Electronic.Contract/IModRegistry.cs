namespace Electronic.Contract;

/// <summary>What a mod registers into during the first pass. It cannot be read, and throws once the pass is over.</summary>
public interface IModRegistry
{
    /// <summary>Opens a point that only takes items given in code.</summary>
    void Open<T>(ExtensionPoint<T> point);

    /// <summary>
    /// Opens a point that also takes data: the files of <paramref name="folder"/>, in this mod and in every mod loaded
    /// after it, are turned into items by <paramref name="reader"/>.
    /// </summary>
    void Open<T>(ExtensionPoint<T> point, string folder, IItemReader<T> reader);

    /// <summary>Adds an item to an open point. A later mod that adds the same id replaces it whole.</summary>
    void Add<T>(ExtensionPoint<T> point, string id, T item);
}
