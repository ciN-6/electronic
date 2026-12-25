using System.Text.Json;

namespace Electronic.Host.Mods;

/// <summary>Reads the JSON files of a mod: comments, trailing commas and a byte order mark are accepted.</summary>
internal static class JsonFiles
{
    /// <exception cref="ModFault">The file cannot be read, or is not JSON.</exception>
    public static JsonElement Read(string mod, string file, bool allowDuplicates = false)
    {
        var options = new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            AllowDuplicateProperties = allowDuplicates,
        };
        try
        {
            // ReadAllText takes the byte order mark off, which the parser would refuse.
            using var document = JsonDocument.Parse(File.ReadAllText(file), options);
            var root = document.RootElement.Clone();
            Decode(root);
            return root;
        }
        // The parser lets through half a surrogate pair, which only fails once the text is read.
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            throw new ModFault(mod, ModMessages.InvalidJson(exception.Message), file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ModFault(mod, ModMessages.Unreadable(exception.Message), file);
        }
    }

    private static void Decode(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var member in element.EnumerateObject())
                {
                    _ = member.Name;
                    Decode(member.Value);
                }

                break;
            case JsonValueKind.Array:
                foreach (var value in element.EnumerateArray())
                    Decode(value);
                break;
            case JsonValueKind.String:
                element.GetString();
                break;
        }
    }
}
