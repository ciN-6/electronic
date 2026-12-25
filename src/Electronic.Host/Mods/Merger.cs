using System.Text.Json;

namespace Electronic.Host.Mods;

/// <summary>One file of an item: an object, or the <c>null</c> that takes the item out.</summary>
internal sealed record DataFile(string Mod, string Path, JsonElement Json);

/// <summary>What one file changed in those before it.</summary>
internal sealed class Changes(string mod)
{
    public string Mod { get; } = mod;

    /// <summary>The fields given or taken out, as dotted paths.</summary>
    public List<string> Fields { get; } = [];

    /// <summary>The mods whose values were replaced or taken out.</summary>
    public List<string> Overridden { get; } = [];

    /// <summary>The <c>null</c>s that found nothing to take out.</summary>
    public List<string> NothingAt { get; } = [];
}

/// <summary>The one rule that merges every file, RFC 7396: it knows nothing of what the data means.</summary>
internal static class Merger
{
    public static (MergedObject Item, List<Changes> Changes) Merge(IReadOnlyList<DataFile> files)
    {
        var item = (MergedObject)New(files[0].Json, files[0], inList: false);
        var all = new List<Changes>();
        foreach (var file in files.Skip(1))
        {
            var changes = new Changes(file.Mod);
            Apply(item, file.Json, file, "", changes);
            all.Add(changes);
        }

        return (item, all);
    }

    private static bool Apply(MergedObject target, JsonElement change, DataFile file, string prefix, Changes changes)
    {
        var given = false;
        foreach (var member in change.EnumerateObject())
        {
            var path = prefix + member.Name;
            var old = target.Fields.GetValueOrDefault(member.Name);
            if (member.Value.ValueKind == JsonValueKind.Null)
            {
                if (old is null)
                {
                    changes.NothingAt.Add(path);
                    continue;
                }

                target.Fields.Remove(member.Name);
                target.TakenOut[member.Name] = new() { Mod = file.Mod, File = file.Path, Value = member.Value };
            }
            else if (member.Value.ValueKind == JsonValueKind.Object && old is MergedObject child)
            {
                given |= Apply(child, member.Value, file, path + ".", changes);
                continue;
            }
            else
            {
                target.Fields[member.Name] = New(member.Value, file, inList: false);
                target.TakenOut.Remove(member.Name);
            }

            given = true;
            changes.Fields.Add(path);
            if (old is not null && !changes.Overridden.Contains(old.Mod))
                changes.Overridden.Add(old.Mod);
        }

        if (given)
            (target.Mod, target.File) = (file.Mod, file.Path);
        return given;
    }

    // A null is dropped from a new object; what a list holds is kept as written.
    private static MergedNode New(JsonElement value, DataFile file, bool inList)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                var merged = new MergedObject { Mod = file.Mod, File = file.Path };
                foreach (var member in value.EnumerateObject())
                {
                    if (inList || member.Value.ValueKind != JsonValueKind.Null)
                        merged.Fields[member.Name] = New(member.Value, file, inList);
                }

                return merged;
            case JsonValueKind.Array:
                var list = new MergedList { Mod = file.Mod, File = file.Path };
                list.Items.AddRange(value.EnumerateArray().Select(element => New(element, file, inList: true)));
                return list;
            default:
                return new MergedValue { Mod = file.Mod, File = file.Path, Value = value };
        }
    }
}
