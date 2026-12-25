using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Electronic.Architecture.Tests;

/// <summary>A small repository written to a temporary folder, deleted when disposed.</summary>
internal sealed class FaultyRepository : IDisposable
{
    // Stand-ins for the contracts, under the full names the rule looks for.
    private const string Contracts = """
        namespace Electronic.Contract
        {
            public interface IPart;
            public interface IGameMode;
            public abstract class PartBase : IPart;
        }
        namespace Electronic.Contract.Panels
        {
            public interface IPanel;
        }
        namespace Core.Contract
        {
            public interface IValidation;
            public interface ITimedValidation : IValidation;
            public abstract class Validation<T> : IValidation;
        }
        """;

    public string Root { get; } = Directory.CreateTempSubdirectory("architecture-").FullName;

    public void Write(string path, string content)
    {
        var file = Path.Combine(Root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
    }

    /// <summary>Compiles <paramref name="source"/> to Core.dll where the build would put it, contracts beside it.</summary>
    public void CompileCore(string source)
    {
        var folder = Path.GetDirectoryName(CoreCompiledRule.AssemblyPath(Root))!;
        Directory.CreateDirectory(folder);

        var contracts = Compile("Core.Contract", Contracts, folder, []);
        Compile("Core", source, folder, [contracts]);
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);

    private static MetadataReference Compile(
        string name, string source, string folder, IEnumerable<MetadataReference> references)
    {
        var platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(path => Path.GetFileName(path) is "System.Runtime.dll" or "System.Private.CoreLib.dll")
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            name,
            [CSharpSyntaxTree.ParseText(source)],
            [.. platform, .. references],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var path = Path.Combine(folder, name + ".dll");
        var result = compilation.Emit(path);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));

        return MetadataReference.CreateFromFile(path);
    }
}
