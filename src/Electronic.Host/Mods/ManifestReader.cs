using System.Text.Json;
using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>Reads a manifest strictly: whatever it does not understand refuses the mod, naming the field.</summary>
internal sealed class ManifestReader
{
    private static readonly string[] Fields =
    [
        "id", "name", "authors", "description", "version", "host", "panels", "dependencies", "loadAfter",
        "assembly", "class", "contract",
    ];

    private readonly string _mod;
    private readonly string _file;

    private ManifestReader(string mod, string file) => (_mod, _file) = (mod, file);

    public static ModManifest Read(string mod, string file, JsonElement root)
    {
        var reader = new ManifestReader(mod, file);
        if (root.ValueKind != JsonValueKind.Object)
            throw reader.Fault(ModMessages.NotAnObject());

        return reader.Manifest(reader.Members(root, "", Fields));
    }

    private ModManifest Manifest(Dictionary<string, JsonElement> members)
    {
        var id = Text(members, "id");
        if (id != _mod || !Ids.IsValid(id))
            throw Fault(ModMessages.InvalidField("id"));

        var assembly = members.ContainsKey("assembly") ? AssemblyFile(members, "assembly") : null;
        var modClass = members.ContainsKey("class") ? Text(members, "class") : null;
        if (assembly is null != modClass is null)
            throw Fault(ModMessages.MissingField(assembly is null ? "assembly" : "class"));

        return new ModManifest(id, Text(members, "name"), Version(members, "version"), Version(members, "host"))
        {
            Authors = members.ContainsKey("authors") ? Texts(members, "authors") : [],
            Description = members.ContainsKey("description") ? Text(members, "description") : null,
            Panels = members.ContainsKey("panels") ? Version(members, "panels") : null,
            Dependencies = members.TryGetValue("dependencies", out var dependencies) ? Dependencies(dependencies) : new Dictionary<string, ModVersion>(),
            LoadAfter = members.ContainsKey("loadAfter") ? ModIds(members, "loadAfter") : [],
            Assembly = assembly,
            Class = modClass,
            Contract = members.TryGetValue("contract", out var contract) ? Contract(contract, assembly) : null,
        };
    }

    private Dictionary<string, ModVersion> Dependencies(JsonElement element)
    {
        var members = Members(element, "dependencies", known: null);
        return members.ToDictionary(
            member => Ids.IsValid(member.Key) ? member.Key : throw Fault(ModMessages.InvalidField("dependencies." + member.Key)),
            member => Version(members, member.Key, "dependencies."));
    }

    private ModContract Contract(JsonElement element, string? privateAssembly)
    {
        var members = Members(element, "contract", ["assembly", "version"]);
        var assembly = AssemblyFile(members, "assembly", "contract.");
        return assembly.Equals(privateAssembly, StringComparison.OrdinalIgnoreCase)
            ? throw Fault(ModMessages.InvalidField("contract.assembly"))
            : new(assembly, Version(members, "version", "contract."));
    }

    /// <summary>The members of an object; <paramref name="known"/>, when given, lists the only names it may hold.</summary>
    private Dictionary<string, JsonElement> Members(JsonElement element, string field, string[]? known)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw Fault(ModMessages.WrongType(field));

        var prefix = field == "" ? "" : field + ".";
        var members = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var member in element.EnumerateObject())
        {
            if (known is not null && !known.Contains(member.Name))
                throw Fault(ModMessages.UnknownField(prefix + member.Name));
            if (!members.TryAdd(member.Name, member.Value))
                throw Fault(ModMessages.DuplicateField(prefix + member.Name));
        }

        return members;
    }

    private JsonElement Member(Dictionary<string, JsonElement> members, string name, string prefix, JsonValueKind kind) =>
        !members.TryGetValue(name, out var value) ? throw Fault(ModMessages.MissingField(prefix + name))
        : value.ValueKind != kind ? throw Fault(ModMessages.WrongType(prefix + name))
        : value;

    private string Text(Dictionary<string, JsonElement> members, string name, string prefix = "") =>
        Member(members, name, prefix, JsonValueKind.String).GetString()!;

    private List<string> Texts(Dictionary<string, JsonElement> members, string name) =>
        [.. Member(members, name, "", JsonValueKind.Array).EnumerateArray().Select(element =>
            element.ValueKind == JsonValueKind.String ? element.GetString()! : throw Fault(ModMessages.WrongType(name)))];

    private List<string> ModIds(Dictionary<string, JsonElement> members, string name)
    {
        var ids = Texts(members, name);
        return ids.All(Ids.IsValid) ? ids : throw Fault(ModMessages.InvalidField(name));
    }

    private ModVersion Version(Dictionary<string, JsonElement> members, string name, string prefix = "") =>
        ModVersion.Parse(Text(members, name, prefix)) ?? throw Fault(ModMessages.InvalidField(prefix + name));

    private string AssemblyFile(Dictionary<string, JsonElement> members, string name, string prefix = "")
    {
        // A plain name: no separator of any system, whichever one reads it.
        var file = Text(members, name, prefix);
        return file.Length > 4 && file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
            && file.IndexOfAny(['/', '\\', ':', '\0', '*', '?', '"', '<', '>', '|']) < 0
            ? file
            : throw Fault(ModMessages.InvalidField(prefix + name));
    }

    private ModFault Fault(Message reason) => new(_mod, reason, _file);
}
