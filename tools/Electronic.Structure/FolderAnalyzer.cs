using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Electronic.Structure;

/// <summary>
/// No folder of Core sees another, nor the root, through which the mod's class would be a way in. Symbols are read, not
/// text: a <c>var</c> or an alias hides the name. The mod's class, at the root, sees every folder.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FolderAnalyzer : DiagnosticAnalyzer
{
    private const string Advice = "go through the host, Core.Contract or an id";

    private static readonly DiagnosticDescriptor Rule = new(
        "ELS0001",
        "A folder of Core sees no other",
        "{0}; " + Advice,
        "Structure",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        // Neither NoWarn, a #pragma nor an .editorconfig can silence it: a folder that sees another is not a style.
        customTags: WellKnownDiagnosticTags.NotConfigurable);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        // What Avalonia and MSBuild generate is not written by hand: nobody could correct it.
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterSemanticModelAction(Analyze);
    }

    private static void Analyze(SemanticModelAnalysisContext context)
    {
        var model = context.SemanticModel;
        var root = model.SyntaxTree.GetRoot(context.CancellationToken);
        // What is outside any namespace, such as a using, belongs to the folders its file declares.
        var ofFile = root.DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>()
            .Select(FolderAt).OfType<string>().Distinct().ToList();
        var reported = new HashSet<(int Line, string Target)>();

        // Trivia is left out, and with it the crefs of XML docs.
        foreach (var node in root.DescendantNodes())
        {
            if (node is UsingDirectiveSyntax { GlobalKeyword.RawKind: not 0 } global
                && model.GetSymbolInfo(global.NamespaceOrType, context.CancellationToken).Symbol
                    is INamespaceSymbol opened
                && Folders.Of(opened) is { } open)
            {
                Report(node, open, $"A global using opens Core.{open} to every folder, and a folder sees no other");
                continue;
            }

            var from = node.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Any()
                ? FolderAt(node) is { } folder ? [folder] : []
                : (IReadOnlyList<string>)ofFile;
            if (from.Count == 0)
                continue;

            foreach (var target in Mentions.Of(model, node, context.CancellationToken))
            {
                if (from.FirstOrDefault(f => f != target) is not { } other)
                    continue;

                Report(node, target, target == Folders.Root
                    ? $"Core.{other} names CoreMod at the root of Core, which no folder sees"
                    : $"Core.{other} names Core.{target}: a folder sees no other");
            }
        }

        void Report(SyntaxNode node, string target, string what)
        {
            var location = node.GetLocation();
            if (reported.Add((location.GetLineSpan().StartLinePosition.Line, target)))
                context.ReportDiagnostic(Diagnostic.Create(Rule, location, what));
        }
    }

    /// <summary>The folder of the namespace a node is written in, or null at the root or outside Core.</summary>
    private static string? FolderAt(SyntaxNode node)
    {
        var space = string.Join(".", node.AncestorsAndSelf().OfType<BaseNamespaceDeclarationSyntax>()
            .Reverse().Select(declaration => declaration.Name.ToString()));

        return space.Split('.') is { Length: > 1 } parts && parts[0] == "Core" && Folders.All.Contains(parts[1])
            ? parts[1]
            : null;
    }
}
