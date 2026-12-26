using System.Globalization;
using System.Text;
using Electronic.Contract;

namespace Electronic.App;

/// <summary>
/// Says a message with the text of its key. <c>{name}</c> is the argument of that name; <c>{name, text}</c> is that text,
/// which may hold placeholders, only when the argument is not empty. Anything else stays as written: a text may come from
/// a mod, and none makes the program fail.
/// </summary>
internal sealed class MessageFormatter(IReadOnlyDictionary<string, string> texts)
{
    public string Format(Message message)
    {
        var arguments = message.Arguments
            .GroupBy(argument => argument.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => Value(group.First()), StringComparer.Ordinal);
        if (texts.TryGetValue(message.Key, out var text))
            return Fill(text, arguments);

        // Without a text, what the message carries is all there is to tell. A part whose mod is gone went with its name:
        // its id is what is left.
        const string part = "part.";
        return arguments.Count == 0
            ? message.Key.StartsWith(part, StringComparison.Ordinal) ? message.Key[part.Length..] : message.Key
            : $"{message.Key} ({string.Join("; ", arguments.Select(a => $"{a.Key}: {a.Value}"))})";
    }

    /// <summary>The names a text holds, each once.</summary>
    public static IReadOnlyList<string> Placeholders(string text)
    {
        List<string> names = [];
        Collect(text, names);
        return [.. names.Distinct(StringComparer.Ordinal)];
    }

    private static void Collect(string text, List<string> names)
    {
        foreach (var part in Placeholder.Find(text))
        {
            names.Add(part.Name);
            if (part.Then is { } then)
                Collect(then, names);
        }
    }

    private string Value(MessageArgument argument) => argument switch
    {
        RawArgument raw => raw.Text,
        ListArgument list => string.Join(", ", list.Texts),
        NumberArgument number => number.Value.ToString(CultureInfo.InvariantCulture),
        KeyArgument key => Format(new(key.TranslatedKey)),
        NestedArgument nested => Format(nested.Message),
        _ => "",
    };

    private static string Fill(string text, Dictionary<string, string> arguments)
    {
        var filled = new StringBuilder();
        var done = 0;
        foreach (var part in Placeholder.Find(text))
        {
            if (!arguments.TryGetValue(part.Name, out var value))
                continue;

            filled.Append(text, done, part.Start - done);
            done = part.End;
            if (part.Then is null)
                filled.Append(value);
            else if (value.Length > 0)
                filled.Append(Fill(part.Then, arguments));
        }

        return filled.Append(text, done, text.Length - done).ToString();
    }
}
