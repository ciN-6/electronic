using System.Text.Json;

namespace Electronic.App;

/// <summary>The texts of the program, which the texts of the mods override key by key.</summary>
internal static class AppTexts
{
    public static string File(string program) => Path.Combine(program, "lang", "en.json");

    /// <exception cref="IOException">The file is not there or cannot be read.</exception>
    /// <exception cref="JsonException">It is not a JSON object of texts.</exception>
    public static IReadOnlyDictionary<string, string> Read(string file) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(System.IO.File.ReadAllText(file))
            ?? throw new JsonException("The file holds no texts.");

    public static IReadOnlyDictionary<string, string> Override(
        IReadOnlyDictionary<string, string> texts, IReadOnlyDictionary<string, string> over)
    {
        var all = new Dictionary<string, string>(texts, StringComparer.Ordinal);
        foreach (var (key, text) in over)
            all[key] = text;

        return all;
    }
}
