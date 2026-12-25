namespace Electronic.Contract;

/// <summary>A place where mods add items of <typeparamref name="T"/>. A contract publishes one; a mod opens it.</summary>
public sealed class ExtensionPoint<T>
{
    public ExtensionPoint(string id)
    {
        Id = Ids.IsValid(id)
            ? id
            : throw new ArgumentException($"'{id}' is not an id: lowercase letters, digits and hyphens.", nameof(id));
    }

    public string Id { get; }

    public override string ToString() => Id;
}
