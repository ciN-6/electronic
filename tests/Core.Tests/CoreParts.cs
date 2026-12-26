using System.Text.Json;
using Electronic.Contract;
using Electronic.Host;
using Electronic.Host.Mods;
using Electronic.Tests;

namespace Core.Tests;

/// <summary>The data of the parts of <c>core</c>, read once by the loader from their sources.</summary>
internal static class CoreParts
{
    private static readonly Lazy<IReadOnlyDictionary<string, PartData>> Loaded = new(Load);

    public static PartData Data(string id) => Loaded.Value[id];

    // The loader refuses a mod whose assembly the tests already hold, as they do Core: the data is read alone, its classes
    // taken out by a second mod.
    private static Dictionary<string, PartData> Load()
    {
        using var folder = new TemporaryFolder("core-");
        Mod("core-data", "");
        Mod("no-class", """, "loadAfter": ["core-data"]""");
        var sources = Path.Combine(RepositoryRoot.Path, "mods", "core", "Core", "Parts");
        foreach (var file in Directory.EnumerateFiles(sources, "*.part.json", SearchOption.AllDirectories))
        {
            var name = Path.GetFileName(file)[..^".part.json".Length] + ".json";
            var text = File.ReadAllText(file);
            Write("core-data", name, text);
            using var json = JsonDocument.Parse(text, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
            if (json.RootElement.TryGetProperty("class", out _))
                Write("no-class", name, """{ "class": null }""");
        }

        var mods = ModLoader.Load(new(folder.Path, Path.Combine(folder.Path, "none")) { Program = new HostRegistration() });

        Assert.Empty(mods.Refused);
        return mods.Items(HostPoints.Parts).ToDictionary(part => part.Id, part => part.Item);

        void Mod(string id, string more)
        {
            Directory.CreateDirectory(Path.Combine(folder.Path, id, "parts"));
            File.WriteAllText(Path.Combine(folder.Path, id, "mod.json"),
                $$"""{ "id": "{{id}}", "name": "{{id}}", "version": "1.0.0", "host": "0.1.0"{{more}} }""");
        }

        void Write(string mod, string name, string text) => File.WriteAllText(Path.Combine(folder.Path, mod, "parts", name), text);
    }
}
