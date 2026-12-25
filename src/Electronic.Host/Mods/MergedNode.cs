using System.Text.Json;

namespace Electronic.Host.Mods;

/// <summary>A value of merged data, which remembers the mod that gave it and its file.</summary>
internal abstract class MergedNode
{
    public required string Mod { get; set; }
    public required string File { get; set; }

    /// <summary>Whether something is at a dotted path.</summary>
    public bool Holds(string path)
    {
        var node = this;
        foreach (var segment in path.Split('.'))
        {
            if (node.Child(segment) is not { } child)
                return false;
            node = child;
        }

        return true;
    }

    /// <summary>
    /// The node of a dotted path, or else the closest one above where it would be, or what took it out: its mod is the
    /// one to blame.
    /// </summary>
    public MergedNode Closest(string path)
    {
        var node = this;
        foreach (var segment in path.Split('.'))
        {
            var child = node.Child(segment) ?? (node as MergedObject)?.TakenOut.GetValueOrDefault(segment);
            if (child is null)
                break;
            node = child;
        }

        return node;
    }

    private MergedNode? Child(string segment) => this switch
    {
        MergedObject o => o.Fields.GetValueOrDefault(segment),
        MergedList l => int.TryParse(segment, out var i) && i >= 0 && i < l.Items.Count ? l.Items[i] : null,
        _ => null,
    };
}

/// <summary>An object; its mod is the last that gave anything in it.</summary>
internal sealed class MergedObject : MergedNode
{
    public OrderedDictionary<string, MergedNode> Fields { get; } = new(StringComparer.Ordinal);

    /// <summary>The <c>null</c> that took out each field no later file has given again.</summary>
    public Dictionary<string, MergedValue> TakenOut { get; } = new(StringComparer.Ordinal);
}

internal sealed class MergedList : MergedNode
{
    public List<MergedNode> Items { get; } = [];
}

internal sealed class MergedValue : MergedNode
{
    public required JsonElement Value { get; init; }
}
