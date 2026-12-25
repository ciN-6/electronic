using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Electronic.Structure;

/// <summary>The folders whose types or members a node mentions, by name or by inference.</summary>
internal static class Mentions
{
    public static IEnumerable<string> Of(SemanticModel model, SyntaxNode node, CancellationToken cancellation)
    {
        switch (node)
        {
            case UsingDirectiveSyntax directive:
                // A type named by a using is found as any name; a namespace only counts here.
                return model.GetSymbolInfo(directive.NamespaceOrType, cancellation).Symbol is INamespaceSymbol space
                    && Folders.Of(space) is { } folder ? [folder] : [];

            case SimpleNameSyntax name:
                var info = model.GetSymbolInfo(name, cancellation);
                // A method group, as in nameof, has candidates and no symbol.
                var symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
                // Neither var nor an alias writes the type arguments: they are read from the type.
                var hidden = name is IdentifierNameSyntax { IsVar: true }
                    || model.GetAliasInfo(name, cancellation) is not null;
                return symbol is ITypeSymbol type
                    ? hidden ? OfWhole(type) : OfOne(type)
                    : OfMember(symbol);

            // What follows mentions without any name.
            case ImplicitObjectCreationExpressionSyntax or ImplicitArrayCreationExpressionSyntax:
                return model.GetTypeInfo(node, cancellation).Type is { } created ? OfWhole(created) : [];

            case ElementAccessExpressionSyntax:
                return OfMember(model.GetSymbolInfo(node, cancellation).Symbol);

            case SingleVariableDesignationSyntax:
                return model.GetDeclaredSymbol(node, cancellation) is ILocalSymbol local ? OfWhole(local.Type) : [];

            default:
                return [];
        }
    }

    private static IEnumerable<string> OfMember(ISymbol? symbol) =>
        symbol is IMethodSymbol or IPropertySymbol or IFieldSymbol or IEventSymbol && symbol.ContainingType is { } type
            ? OfOne(type)
            : [];

    private static IEnumerable<string> OfOne(ITypeSymbol type) =>
        type is not ITypeParameterSymbol && Folders.OfType(type) is { } folder ? [folder] : [];

    /// <summary>A type with those it is made of: elements and type arguments.</summary>
    private static IEnumerable<string> OfWhole(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => OfWhole(array.ElementType),
        IPointerTypeSymbol pointer => OfWhole(pointer.PointedAtType),
        INamedTypeSymbol named => OfOne(named).Concat(named.TypeArguments.SelectMany(OfWhole)),
        _ => [],
    };
}
