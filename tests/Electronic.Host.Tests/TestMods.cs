using Electronic.Contract;
using Electronic.Host.Mods;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Electronic.Host.Tests;

/// <summary>Mods written to a temporary folder for one test.</summary>
/// <remarks>Brought over from ModLoaderTests.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class TestMods : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("mods-").FullName;
    private readonly HashSet<string> _shipped = [];

    public string Shipped => Path.Combine(_root, "shipped");

    public string Player => Path.Combine(_root, "player");

    public static string Deps(params string[] ids) =>
        $$"""
        "dependencies": { {{string.Join(", ", ids.Select(id => $"\"{id}\": \"1.0.0\""))}} }
        """;

    public static string After(params string[] ids) =>
        $$"""
        "loadAfter": [ {{string.Join(", ", ids.Select(id => $"\"{id}\""))}} ]
        """;

    public static string Code(string assembly, string type = "Test.Mod") =>
        $$"""
        "assembly": "{{assembly}}.dll", "class": "{{type}}"
        """;

    public static string Contract(string assembly, string version = "1.0.0") =>
        $$"""
        "contract": { "assembly": "{{assembly}}.dll", "version": "{{version}}" }
        """;

    public string Folder(string id) => Path.Combine(_shipped.Contains(id) ? Shipped : Player, id);

    /// <summary>Writes a mod with a whole manifest; <paramref name="members"/> are more of its JSON members.</summary>
    public void Mod(string id, params string[] members) => Manifest(id, "1.0.0", "0.1.0", members);

    public void ShippedMod(string id, params string[] members)
    {
        _shipped.Add(id);
        Mod(id, members);
    }

    public void Manifest(string id, string version, string host, params string[] members)
    {
        string[] all = [$"\"id\": \"{id}\"", $"\"name\": \"Name of {id}\"", $"\"version\": \"{version}\"", $"\"host\": \"{host}\"", .. members];
        Write(id, "mod.json", "{ " + string.Join(", ", all) + " }");
    }

    public string Write(string id, string file, string content)
    {
        var path = Path.Combine([Folder(id), .. file.Split('/')]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    /// <summary>Compiles <paramref name="source"/> into the folder of a mod.</summary>
    public string Compile(string id, string assembly, string source, params string[] references)
    {
        var path = Path.Combine(Folder(id), assembly + ".dll");
        Directory.CreateDirectory(Folder(id));
        var platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(file => Path.GetDirectoryName(file) == Path.GetDirectoryName(typeof(object).Assembly.Location));
        var compilation = CSharpCompilation.Create(
            assembly,
            [CSharpSyntaxTree.ParseText("using System; using System.Collections.Generic; using Electronic.Contract;\n" + source)],
            [.. platform.Append(typeof(IModClass).Assembly.Location).Concat(references).Select(file => MetadataReference.CreateFromFile(file))],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var result = compilation.Emit(path);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        return path;
    }

    /// <summary>Compiles the class <c>Test.Mod</c>, with the bodies of its two passes and members beside them.</summary>
    public string CompileClass(
        string id, string assembly, string register = "", string check = "", string members = "", params string[] references) =>
        Compile(id, assembly, $$"""
            namespace Test
            {
                public sealed class Mod : IModClass
                {
                    {{members}}
                    public void Register(IModRegistry registry) { {{register}} }
                    public void Check(IModItems items) { {{check}} }
                }
            }
            """, references);

    public LoadedMods Load(IModClass? program = null, bool panels = false) => ModLoader.Load(new(Shipped, Player)
    {
        Program = program,
        PanelsContract = panels ? typeof(Electronic.Contract.Panels.IPanel).Assembly : null,
    });

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        // Windows keeps a loaded dll: the temporary folder is left to the system.
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
