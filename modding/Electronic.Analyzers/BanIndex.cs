using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Electronic.Analyzers;

/// <summary>
/// The symbol lists resolved against one compilation. A symbol is checked from the most specific
/// entry outwards (the symbol, the members it overrides, its containing types, its namespaces), and
/// the first entry found decides: banned, or allowed when it comes from the exception list.
/// </summary>
internal sealed class BanIndex
{
    // A null value marks an allowed symbol.
    private readonly Dictionary<ISymbol, SymbolListEntry?> _symbols = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<string, SymbolListEntry?> _namespaces = new(StringComparer.Ordinal);

    public static BanIndex Build(Compilation compilation)
    {
        var index = new BanIndex();
        foreach (var entry in SymbolLists.Banned)
            index.Add(compilation, entry.DocumentationId, entry);
        foreach (var entry in SymbolLists.Allowed)
            index.Add(compilation, entry.DocumentationId, null);
        return index;
    }

    private void Add(Compilation compilation, string documentationId, SymbolListEntry? entry)
    {
        foreach (var symbol in DocumentationCommentId.GetSymbolsForDeclarationId(documentationId, compilation))
        {
            if (symbol is INamespaceSymbol)
                _namespaces[symbol.ToDisplayString()] = entry;
            else
                _symbols[symbol] = entry;
        }
    }

    /// <summary>The operations <see cref="CheckOperation"/> looks at: the same as BannedApiAnalyzers.</summary>
    public static ImmutableArray<OperationKind> CheckedOperations { get; } =
    [
        OperationKind.ObjectCreation,
        OperationKind.Invocation,
        OperationKind.MethodReference,
        OperationKind.FieldReference,
        OperationKind.PropertyReference,
        OperationKind.EventReference,
        OperationKind.UnaryOperator,
        OperationKind.BinaryOperator,
        OperationKind.Increment,
        OperationKind.Decrement,
        OperationKind.CompoundAssignment,
        OperationKind.Conversion,
        OperationKind.TypeOf,
        OperationKind.ArrayCreation,
    ];

    /// <summary>The banned entry an operation uses, if any.</summary>
    public SymbolListEntry? CheckOperation(IOperation operation) => operation switch
    {
        IObjectCreationOperation creation => creation.Constructor is { } constructor ? CheckSymbol(constructor) : CheckType(creation.Type),
        IInvocationOperation invocation => CheckSymbol(invocation.TargetMethod),
        IMemberReferenceOperation reference => CheckSymbol(reference.Member),
        IUnaryOperation unary => CheckSymbol(unary.OperatorMethod),
        IBinaryOperation binary => CheckSymbol(binary.OperatorMethod),
        IIncrementOrDecrementOperation step => CheckSymbol(step.OperatorMethod),
        ICompoundAssignmentOperation compound => CheckSymbol(compound.OperatorMethod),
        IConversionOperation conversion => CheckSymbol(conversion.OperatorMethod),
        ITypeOfOperation typeOf => CheckType(typeOf.TypeOperand),
        IArrayCreationOperation array => CheckType(array.Type),
        _ => null,
    };

    /// <summary>The banned entry a symbol, or one of the types in its signature's type arguments, matches.</summary>
    public SymbolListEntry? CheckSymbol(ISymbol? symbol)
    {
        switch (symbol)
        {
            case null:
                return null;
            case ITypeSymbol type:
                return CheckType(type);
            case IMethodSymbol method:
                method = method.ReducedFrom ?? method;
                return Find(method) ?? CheckTypeArguments(method.TypeArguments) ?? CheckContainingTypeArguments(method);
            default:
                return Find(symbol) ?? CheckContainingTypeArguments(symbol);
        }
    }

    /// <summary>The banned entry a type matches, its element types and type arguments included.</summary>
    public SymbolListEntry? CheckType(ITypeSymbol? type) => type switch
    {
        IArrayTypeSymbol array => CheckType(array.ElementType),
        IPointerTypeSymbol pointer => CheckType(pointer.PointedAtType),
        INamedTypeSymbol named => Find(named) ?? CheckTypeArguments(named.TypeArguments) ?? CheckContainingTypeArguments(named),
        _ => null,
    };

    private SymbolListEntry? CheckTypeArguments(IEnumerable<ITypeSymbol> arguments)
    {
        foreach (var argument in arguments)
        {
            if (CheckType(argument) is { } entry)
                return entry;
        }

        return null;
    }

    private SymbolListEntry? CheckContainingTypeArguments(ISymbol symbol)
    {
        for (var type = symbol.ContainingType; type is not null; type = type.ContainingType)
        {
            if (CheckTypeArguments(type.TypeArguments) is { } entry)
                return entry;
        }

        return null;
    }

    private SymbolListEntry? Find(ISymbol symbol)
    {
        for (var member = symbol.OriginalDefinition; member is not null; member = Overridden(member))
        {
            if (_symbols.TryGetValue(member, out var entry))
                return entry;
        }

        for (var type = symbol.ContainingType; type is not null; type = type.ContainingType)
        {
            if (_symbols.TryGetValue(type.OriginalDefinition, out var entry))
                return entry;
        }

        for (var space = symbol.ContainingNamespace; space is { IsGlobalNamespace: false }; space = space.ContainingNamespace)
        {
            if (_namespaces.TryGetValue(space.ToDisplayString(), out var entry))
                return entry;
        }

        return null;
    }

    private static ISymbol? Overridden(ISymbol symbol) => symbol switch
    {
        IMethodSymbol method => method.OverriddenMethod?.OriginalDefinition,
        IPropertySymbol property => property.OverriddenProperty?.OriginalDefinition,
        IEventSymbol @event => @event.OverriddenEvent?.OriginalDefinition,
        _ => null,
    };
}
