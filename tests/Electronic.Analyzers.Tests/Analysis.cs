using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Electronic.Analyzers.Tests;

/// <summary>What the determinism analyzer reported on one line of a snippet.</summary>
/// <param name="Id">The diagnostic id.</param>
/// <param name="Line">The line, counted from 1.</param>
/// <param name="Message">The message as the compiler prints it.</param>
/// <param name="Entry">For a banned symbol, the entry of the list that matched.</param>
public sealed record Reported(string Id, int Line, string Message, string? Entry);

/// <summary>
/// Compiles a snippet in memory against the running .NET libraries and runs the determinism
/// analyzer on it, the way the compiler does in a build.
/// </summary>
public static class Analysis
{
    private static readonly ImmutableArray<MetadataReference> PlatformReferences =
        [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path))];

    /// <summary>A compilation of <paramref name="source"/> with the platform references.</summary>
    public static CSharpCompilation Compile(string source) =>
        CSharpCompilation.Create(
            "Snippet",
            [CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Latest))],
            PlatformReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    /// <summary>
    /// What the analyzer reports on <paramref name="source"/>, in source order. Fails if the
    /// snippet itself does not compile: a snippet with an error proves nothing.
    /// </summary>
    public static IReadOnlyList<Reported> Run(string source)
    {
        var compilation = Compile(source);

        var errors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.Empty(errors);

        var diagnostics = compilation
            .WithAnalyzers([new DeterminismAnalyzer()])
            .GetAnalyzerDiagnosticsAsync()
            .GetAwaiter()
            .GetResult();

        return diagnostics
            .OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start)
            .Select(diagnostic => new Reported(
                diagnostic.Id,
                diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1,
                diagnostic.GetMessage(),
                diagnostic.Properties.GetValueOrDefault(DeterminismAnalyzer.EntryProperty)))
            .ToList();
    }

    /// <summary>
    /// <paramref name="statement"/> placed alone on line 5, inside a method.
    /// </summary>
    public static string InMethod(string statement) =>
        $$"""
        internal sealed class Snippet
        {
            internal void Run()
            {
                {{statement}}
            }
        }
        """;

    /// <summary><paramref name="member"/> placed alone on line 3, inside a class.</summary>
    public static string InClass(string member) =>
        $$"""
        internal sealed partial class Snippet
        {
            {{member}}
        }
        """;
}
