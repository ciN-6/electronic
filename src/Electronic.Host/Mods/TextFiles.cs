using System.Text.Json;
using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>The texts of the mods, <c>lang/&lt;language&gt;.json</c>, merged by key in load order.</summary>
internal sealed class TextFiles
{
    private readonly Dictionary<string, Dictionary<string, string>> _texts = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Texts =>
        _texts.ToDictionary(t => t.Key, t => (IReadOnlyDictionary<string, string>)t.Value, StringComparer.Ordinal);

    public void Read(string mod, string folder, List<Message> log)
    {
        var texts = DataFolders.Entries(mod, folder)
            .FirstOrDefault(path => Path.GetFileName(path) == DataFolders.Texts && Directory.Exists(path));
        if (texts is null)
            return;

        foreach (var path in DataFolders.Entries(mod, texts).Where(DataFolders.IsJson))
            Merge(mod, path, Path.GetFileNameWithoutExtension(path), log);
    }

    private void Merge(string mod, string path, string language, List<Message> log)
    {
        var json = JsonFiles.Read(mod, path);
        if (json.ValueKind != JsonValueKind.Object
            || json.EnumerateObject().Any(t => t.Value.ValueKind is not (JsonValueKind.String or JsonValueKind.Null)))
        {
            throw new ModFault(mod, ModMessages.BadTextFile(), path);
        }

        if (!_texts.TryGetValue(language, out var texts))
            _texts[language] = texts = new(StringComparer.Ordinal);
        foreach (var text in json.EnumerateObject())
        {
            if (text.Value.ValueKind == JsonValueKind.String)
                texts[text.Name] = text.Value.GetString()!;
            else if (!texts.Remove(text.Name))
                log.Add(ModMessages.NothingToRemoveText(language, text.Name, mod));
        }
    }
}
