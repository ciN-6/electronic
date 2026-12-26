using System.Text.Json;
using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>
/// The texts of the mods, <c>lang/&lt;language&gt;.json</c>, merged by key in load order, and their documents,
/// <c>lang/&lt;language&gt;/**/*.md</c>, each kept whole by its path without suffix, the last mod's winning.
/// </summary>
internal sealed class TextFiles
{
    private readonly Dictionary<string, Dictionary<string, string>> _texts = new(StringComparer.Ordinal);

    private readonly Dictionary<string, Dictionary<string, string>> _documents = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Texts => Frozen(_texts);

    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Documents => Frozen(_documents);

    private static Dictionary<string, IReadOnlyDictionary<string, string>> Frozen(
        Dictionary<string, Dictionary<string, string>> languages) =>
        languages.ToDictionary(l => l.Key, l => (IReadOnlyDictionary<string, string>)l.Value, StringComparer.Ordinal);

    public void Read(string mod, string folder, List<Message> log)
    {
        var texts = DataFolders.Entries(mod, folder)
            .FirstOrDefault(path => Path.GetFileName(path) == DataFolders.Texts && Directory.Exists(path));
        if (texts is null)
            return;

        foreach (var path in DataFolders.Entries(mod, texts).Where(DataFolders.IsJson))
            Merge(mod, path, Path.GetFileNameWithoutExtension(path), log);
        foreach (var language in DataFolders.Entries(mod, texts).Where(Directory.Exists))
            ReadDocuments(mod, language, Path.GetFileName(language), "", log);
    }

    private void ReadDocuments(string mod, string folder, string language, string prefix, List<Message> log)
    {
        foreach (var path in DataFolders.Entries(mod, folder))
        {
            var name = Path.GetFileName(path);
            if (Directory.Exists(path))
            {
                ReadDocuments(mod, path, language, $"{prefix}{name}/", log);
                continue;
            }

            if (!name.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
            {
                log.Add(ModMessages.IgnoredFile(mod, $"{DataFolders.Texts}/{language}/{prefix}{name}"));
                continue;
            }

            if (!_documents.TryGetValue(language, out var documents))
                _documents[language] = documents = new(StringComparer.Ordinal);
            try
            {
                documents[prefix + name[..^3]] = File.ReadAllText(path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                throw new ModFault(mod, ModMessages.Unreadable(exception.Message), path);
            }
        }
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
