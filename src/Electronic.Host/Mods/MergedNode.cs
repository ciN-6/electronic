using System.Text.Json;

namespace Electronic.Host.Mods;

/// <summary>A value of merged data, which remembers the mod that gave it and its file.</summary>
internal abstract class MergedNode
{
    public required string Mod { get; set; }
    public required string File { get; set; }

    /// <summary>The node of a dotted path, or else the closest one above where it would be.</summary>
    public MergedNode Closest(string path)
    {
        var node = this;
        foreach (var segment in path.Split('.'))
        {
            var child = node switch
            {
                MergedObject o => o.Fields.GetValueOrDefault(segment),
                MergedList l => int.TryParse(segment, out var i) && i >= 0 && i < l.Items.Count ? l.Items[i] : null,
                _ => null,
            };
            if (child is null)
                break;
            node = child;
        }

        return node;
    }
}

/// <summary>An object; its mod is the last that gave anything in it.</summary>
internal sealed class MergedObject : MergedNode
{
    public OrderedDictionary<string, MergedNode> Fields { get; } = new(StringComparer.Ordinal);
}

internal sealed class MergedList : MergedNode
{
    public List<MergedNode> Items { get; } = [];
}

internal sealed class MergedValue : MergedNode
{
    public required JsonElement Value { get; init; }
}
