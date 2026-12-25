namespace Electronic.App;

/// <summary>A <c>{name}</c> or <c>{name, text}</c> of a text, from its brace to the one after the closing one.</summary>
internal readonly record struct Placeholder(int Start, int End, string Name, string? Then)
{
    /// <summary>Those of a text, in order, without those inside another.</summary>
    public static IEnumerable<Placeholder> Find(string text)
    {
        for (var start = text.IndexOf('{'); start >= 0; start = text.IndexOf('{', start + 1))
        {
            if (At(text, start) is not { } found)
                continue;

            yield return found;
            start = found.End - 1;
        }
    }

    private static Placeholder? At(string text, int start)
    {
        var next = start + 1;
        while (next < text.Length && (char.IsAsciiLetterLower(text[next]) || text[next] == '-'))
            next++;
        var name = text[(start + 1)..next];
        if (name.Length == 0 || next == text.Length)
            return null;
        if (text[next] == '}')
            return new(start, next + 1, name, null);
        if (!text.AsSpan(next).StartsWith(", "))
            return null;

        var from = next + 2;
        for (int end = from, open = 0; end < text.Length; end++)
        {
            if (text[end] == '{')
                open++;
            else if (text[end] == '}' && open-- == 0)
                return new(start, end + 1, name, text[from..end]);
        }

        return null;
    }
}
