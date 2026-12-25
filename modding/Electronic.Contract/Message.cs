namespace Electronic.Contract;

/// <summary>
/// A text as a mod or the host emits it: a key and typed arguments, formatted only where it is shown, so that switching
/// language translates it again.
/// </summary>
/// <remarks>Brought over from Message.cs in V1 (6502-builder, c25b817).</remarks>
public sealed record Message(string Key, params IReadOnlyList<MessageArgument> Arguments)
{
    // A record compares a list by reference: two messages that say the same would differ.
    public bool Equals(Message? other) =>
        other is not null && Key == other.Key && Arguments.SequenceEqual(other.Arguments);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Key);
        foreach (var argument in Arguments)
            hash.Add(argument);
        return hash.ToHashCode();
    }
}
