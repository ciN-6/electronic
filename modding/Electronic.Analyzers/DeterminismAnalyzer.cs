using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Electronic.Analyzers;

/// <summary>
/// Keeps parts and the engine deterministic (ADR-0006): reports the use of a banned symbol
/// (unseeded randomness, wall-clock time, files, network, threads) and mutable static state.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DeterminismAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The id of the diagnostic for a banned symbol.</summary>
    public const string BannedSymbolId = "ELD0001";

    /// <summary>The id of the diagnostic for mutable static state.</summary>
    public const string MutableStaticStateId = "ELD0002";

    /// <summary>The diagnostic property holding the list entry a banned symbol matched.</summary>
    public const string EntryProperty = "Entry";

    private const string Category = "Determinism";

    private static readonly DiagnosticDescriptor BannedSymbol = new(
        BannedSymbolId,
        "Nondeterministic API",
        "'{0}' is banned in parts and the engine: {1}",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Parts and the engine take time and randomness from the contract, and touch no files, network or threads, so that the same build and the same seed give the same run.");

    private static readonly DiagnosticDescriptor MutableStaticState = new(
        MutableStaticStateId,
        "Mutable static state",
        "'{0}' is mutable static state, shared by every workbench and every run: keep it in an instance, or make it an immutable table (ImmutableArray, FrozenDictionary)",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A static field outlives a run and is shared by every workbench, so the same build and the same seed would not give the same run. Static fields are constant, or read-only and of a type that cannot change.");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [BannedSymbol, MutableStaticState];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterSymbolAction(ReportMutableStaticState, SymbolKind.NamedType);

        context.RegisterCompilationStartAction(start =>
        {
            var index = BanIndex.Build(start.Compilation);

            start.RegisterOperationAction(
                operation => ReportBanned(operation.ReportDiagnostic, operation.Operation.Syntax.GetLocation(), index.CheckOperation(operation.Operation)),
                BanIndex.CheckedOperations);

            // Base lists are the one use the operation tree does not hold; attributes are object
            // creations inside it.
            start.RegisterSyntaxNodeAction(
                node => ReportBanned(node.ReportDiagnostic, node.Node.GetLocation(), index.CheckType(node.SemanticModel.GetTypeInfo(((BaseTypeSyntax)node.Node).Type, node.CancellationToken).Type)),
                SyntaxKind.SimpleBaseType,
                SyntaxKind.PrimaryConstructorBaseType);
        });
    }

    // Members of the type, not field symbols one by one: the fields behind auto-properties are
    // among them. A field-like event hides its field, so it is recognised by its declaration.
    private static void ReportMutableStaticState(SymbolAnalysisContext context)
    {
        foreach (var member in ((INamedTypeSymbol)context.Symbol).GetMembers())
        {
            var mutable = member switch
            {
                IFieldSymbol { IsStatic: true, IsConst: false } field => !field.IsReadOnly || MutableTypes.IsMutable(field.Type),
                IEventSymbol { IsStatic: true } @event => IsFieldLike(@event, context.CancellationToken),
                _ => false,
            };
            if (!mutable)
                continue;

            var declared = (member as IFieldSymbol)?.AssociatedSymbol ?? member;
            if (declared.Locations.FirstOrDefault(location => location.IsInSource) is not { } location)
                continue;

            context.ReportDiagnostic(Diagnostic.Create(MutableStaticState, location, $"{declared.ContainingType.Name}.{declared.Name}"));
        }
    }

    private static bool IsFieldLike(IEventSymbol @event, CancellationToken cancellation) =>
        @event.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax(cancellation) is VariableDeclaratorSyntax);

    private static void ReportBanned(Action<Diagnostic> report, Location location, SymbolListEntry? entry)
    {
        if (entry is null)
            return;

        var properties = ImmutableDictionary<string, string?>.Empty.Add(EntryProperty, entry.DocumentationId);
        report(Diagnostic.Create(BannedSymbol, location, properties, entry.Name, entry.Reason));
    }
}
