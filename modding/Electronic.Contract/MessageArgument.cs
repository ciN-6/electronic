namespace Electronic.Contract;

/// <summary>A named, typed argument of a <see cref="Message"/>.</summary>
/// <remarks>Brought over from Message.cs in V1 (6502-builder, c25b817).</remarks>
public abstract record MessageArgument(string Name)
{
    /// <summary>A text shown as it is: an id, a file name.</summary>
    public static MessageArgument Raw(string name, string text) => new RawArgument(name, text);

    /// <summary>Texts shown as they are, one after the other.</summary>
    public static MessageArgument List(string name, IEnumerable<string> texts) => new ListArgument(name, [.. texts]);

    public static MessageArgument Number(string name, long value) => new NumberArgument(name, value);

    /// <summary>A key, translated in the current language.</summary>
    public static MessageArgument Key(string name, string key) => new KeyArgument(name, key);

    /// <summary>A message said inside another one.</summary>
    public static MessageArgument Nested(string name, Message message) => new NestedArgument(name, message);
}

public sealed record RawArgument(string Name, string Text) : MessageArgument(Name);

public sealed record ListArgument(string Name, IReadOnlyList<string> Texts) : MessageArgument(Name)
{
    public bool Equals(ListArgument? other) =>
        other is not null && Name == other.Name && Texts.SequenceEqual(other.Texts);

    public override int GetHashCode() => HashCode.Combine(Name, Texts.Count, Texts.FirstOrDefault());
}

public sealed record NumberArgument(string Name, long Value) : MessageArgument(Name);

public sealed record KeyArgument(string Name, string TranslatedKey) : MessageArgument(Name);

public sealed record NestedArgument(string Name, Message Message) : MessageArgument(Name);
