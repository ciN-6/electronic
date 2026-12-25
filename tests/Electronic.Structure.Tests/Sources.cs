using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Electronic.Structure.Tests;

/// <summary>Sources compiled in memory, then analyzed.</summary>
internal static class Sources
{
    /// <summary>What the sources under test may mention: the two other sides of Core, and the contracts.</summary>
    public const string Others = """
        namespace Core.Panels
        {
            public class Shop : System.Attribute
            {
                public const int Max = 3;
                public static Shop Instance = new();
                public static Shop Open() => new();
                public int Price { get; set; }
                public int this[int index] => index;
                public class Shelf;
            }
            public interface IShown;
            public class Box<T>;
        }
        namespace Core.Panels { public static class Extensions { public static int Twice(this int n) => 2 * n; } }
        namespace Core { public sealed class CoreMod { public static int Count; public class Nested; } }
        namespace Core.Contract { public class Command; }
        namespace Electronic.Contract { public interface IPart; }
        """;

    public static Task<ImmutableArray<Diagnostic>> Analyze(params (string Path, string Source)[] sources) =>
        Analyze(noWarn: false, sources);

    /// <param name="noWarn">Whether the compilation asks for <c>ELS0001</c> to be left out, as NoWarn does.</param>
    public static async Task<ImmutableArray<Diagnostic>> Analyze(
        bool noWarn, params (string Path, string Source)[] sources)
    {
        var platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            "Core",
            sources.Append(("Others.cs", Others))
                .Select(source => CSharpSyntaxTree.ParseText(source.Item2, path: source.Item1)),
            platform,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                specificDiagnosticOptions: noWarn ? [KeyValuePair.Create("ELS0001", ReportDiagnostic.Suppress)] : []));

        // A source that does not compile would prove nothing.
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
        Assert.Empty(errors.Select(d => d.ToString()));

        var diagnostics = await compilation.WithAnalyzers([new FolderAnalyzer()]).GetAllDiagnosticsAsync();
        return [.. diagnostics.Where(d => d.Id.StartsWith("ELS", StringComparison.Ordinal) || d.Id == "AD0001")
            .OrderBy(d => d.Location.SourceSpan.Start)];
    }

    /// <summary>Each fault as "line: message".</summary>
    public static async Task<IEnumerable<string>> Faults(params (string Path, string Source)[] sources) =>
        (await Analyze(sources)).Select(Said);

    /// <summary>As <see cref="Faults"/>, for those of one file.</summary>
    public static async Task<IEnumerable<string>> FaultsIn(string file, params (string Path, string Source)[] sources) =>
        (await Analyze(sources)).Where(d => d.Location.SourceTree?.FilePath == file).Select(Said);

    private static string Said(Diagnostic d) => $"{d.Location.GetLineSpan().StartLinePosition.Line + 1}: {d.GetMessage()}";
}
