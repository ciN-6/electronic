using System.Text.Json;
using Electronic.Contract;

namespace Electronic.Host.Mods;

internal enum RefusalKind
{
    Missing,
    WrongValue,
    Refused,
}

/// <summary>How a reader's getters, or the reader itself, refuse a field.</summary>
internal sealed class ItemRefusal(RefusalKind kind, string path, MergedNode node, Message? reason = null)
    : Exception($"{kind} field '{path}'.")
{
    public RefusalKind Kind { get; } = kind;
    public string Path { get; } = path;

    /// <summary>The value refused, or what is closest above it.</summary>
    public MergedNode Node { get; } = node;

    public Message? Reason { get; } = reason;
}

/// <summary>One run of a reader over an item: what it asked for, so that the rest can be told unknown.</summary>
internal sealed class ItemRead(string id)
{
    private readonly HashSet<(MergedObject, string)> _asked = [];
    private bool _over;

    public string Id { get; } = id;

    public void Ask(MergedObject item, string field) => _asked.Add((item, field));

    public void Use()
    {
        if (_over)
            throw new InvalidOperationException("The item is only usable while its reader runs.");
    }

    public void End() => _over = true;

    /// <summary>The first field, at any depth, that was never asked for.</summary>
    public (string Path, MergedNode Node)? Unknown(MergedNode node, string prefix = "")
    {
        var children = node switch
        {
            MergedObject o => o.Fields.Select(f => (f.Key, f.Value, Known: _asked.Contains((o, f.Key)))),
            MergedList l => l.Items.Select((item, i) => (Key: i.ToString(), Value: item, Known: true)),
            _ => [],
        };
        foreach (var (name, child, known) in children)
        {
            if (!known)
                return (prefix + name, child);
            if (Unknown(child, prefix + name + ".") is { } found)
                return found;
        }

        return null;
    }

    public static string TextOf(MergedNode node, string path) =>
        node is MergedValue { Value.ValueKind: JsonValueKind.String } v ? v.Value.GetString()! : throw Wrong(node, path);

    public static int IntegerOf(MergedNode node, string path) =>
        node is MergedValue { Value.ValueKind: JsonValueKind.Number } v && v.Value.TryGetInt32(out var number)
            ? number : throw Wrong(node, path);

    public static double NumberOf(MergedNode node, string path) =>
        node is MergedValue { Value.ValueKind: JsonValueKind.Number } v && v.Value.TryGetDouble(out var number)
            ? number : throw Wrong(node, path);

    public static decimal DecimalOf(MergedNode node, string path) =>
        node is MergedValue { Value.ValueKind: JsonValueKind.Number } v && v.Value.TryGetDecimal(out var number)
            ? number : throw Wrong(node, path);

    public static bool FlagOf(MergedNode node, string path) =>
        node is MergedValue { Value.ValueKind: JsonValueKind.True or JsonValueKind.False } v
            ? v.Value.GetBoolean() : throw Wrong(node, path);

    public ItemFields ObjectOf(MergedNode node, string path) =>
        new FieldsView(this, node as MergedObject ?? throw Wrong(node, path), path + ".");

    public IReadOnlyList<ItemValue> ListOf(MergedNode node, string path) =>
        node is MergedList list
            ? [.. list.Items.Select((item, i) => new ValueView(this, item, $"{path}.{i}"))]
            : throw Wrong(node, path);

    private static ItemRefusal Wrong(MergedNode node, string path) => new(RefusalKind.WrongValue, path, node);
}
