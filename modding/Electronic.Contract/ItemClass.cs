namespace Electronic.Contract;

/// <summary>A class that makes a <typeparamref name="T"/>, such as the one a field of an item names.</summary>
public sealed class ItemClass<T>(Func<T> make)
    where T : class
{
    /// <summary>A new instance at each call.</summary>
    public T Create() => make();
}
