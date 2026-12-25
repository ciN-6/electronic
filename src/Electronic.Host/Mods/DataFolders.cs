using System.Text.Json;
using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>The files of one mod that feed the points open so far, and the folders nobody opened.</summary>
internal static class DataFolders
{
    public const string Texts = "lang";

    public static void Read(ItemStore store, string mod, string folder, List<Message> log)
    {
        var opened = store.Points.Where(p => p.Folder is not null).ToDictionary(p => p.Folder!, StringComparer.Ordinal);
        var present = Entries(mod, folder)
            .Where(Directory.Exists)
            .ToDictionary(path => Path.GetFileName(path), StringComparer.Ordinal);

        // In the order the points were opened, which is the order of their items.
        foreach (var (name, point) in opened)
        {
            if (present.TryGetValue(name, out var path))
                ReadFolder(point, mod, path, log);
        }

        foreach (var name in present.Keys.Order(StringComparer.Ordinal))
        {
            if (name != Texts && !opened.ContainsKey(name))
                log.Add(ModMessages.IgnoredFolder(mod, name));
        }
    }

    /// <summary>The files and folders of a folder, in the order of their names, those starting with a dot excepted.</summary>
    public static IEnumerable<string> Entries(string mod, string folder)
    {
        try
        {
            return [.. Directory.EnumerateFileSystemEntries(folder)
                .Where(path => !Path.GetFileName(path).StartsWith('.'))
                .Order(StringComparer.Ordinal)];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ModFault(mod, ModMessages.Unreadable(exception.Message), folder);
        }
    }

    public static bool IsJson(string path) =>
        path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && !Directory.Exists(path);

    private static void ReadFolder(PointTable point, string mod, string folder, List<Message> log)
    {
        foreach (var path in Entries(mod, folder))
        {
            var name = Path.GetFileName(path);
            if (!IsJson(path))
            {
                log.Add(ModMessages.IgnoredFile(mod, $"{point.Folder}/{name}"));
                continue;
            }

            // What follows the first dot is not part of the id.
            var id = name[..name.IndexOf('.')];
            if (!Ids.IsValid(id))
                throw new ModFault(mod, ModMessages.InvalidItemId(point.Id, id), path);

            var json = JsonFiles.Read(mod, path);
            if (json.ValueKind is not (JsonValueKind.Object or JsonValueKind.Null))
                throw new ModFault(mod, ModMessages.BadDataFile(), path);
            if (!point.Give(id, new(mod, null, new(mod, path, json))))
                throw new ModFault(mod, ModMessages.DuplicateItem(point.Id, id), path);
        }
    }
}
