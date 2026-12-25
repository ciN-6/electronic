using Microsoft.CodeAnalysis;

namespace Electronic.Analyzers;

/// <summary>
/// Whether a value held in a read-only field can still change: an array, a known mutable
/// collection, or a type of the compilation with settable state. Immutable and frozen collections
/// pass when what they hold does.
/// </summary>
internal static class MutableTypes
{
    // A type that is, derives from or implements one of these can be changed through a read-only
    // field. Read-only wrappers implement the same interfaces, so they are listed apart.
    private static readonly HashSet<string> Mutable = new(StringComparer.Ordinal)
    {
        "System.Collections.Generic.ICollection`1",
        "System.Collections.Generic.Queue`1",
        "System.Collections.Generic.Stack`1",
        "System.Collections.Generic.PriorityQueue`2",
        "System.Collections.Concurrent.IProducerConsumerCollection`1",
        "System.Collections.IList",
        "System.Collections.IDictionary",
        "System.Collections.Queue",
        "System.Collections.Stack",
        "System.Collections.BitArray",
        "System.Text.StringBuilder",
        "System.Memory`1",
        // From a referenced assembly, so its fields are not looked at: every draw changes it.
        "Electronic.Contract.Chips.SeededRandom",
    };

    private static readonly HashSet<string> ReadOnlyWrappers = new(StringComparer.Ordinal)
    {
        "System.Collections.ObjectModel.ReadOnlyCollection`1",
        "System.Collections.ObjectModel.ReadOnlyDictionary`2",
        "System.Collections.ObjectModel.ReadOnlySet`1",
    };

    private static readonly HashSet<string> ImmutableNamespaces = new(StringComparer.Ordinal)
    {
        "System.Collections.Immutable",
        "System.Collections.Frozen",
    };

    public static bool IsMutable(ITypeSymbol type) => IsMutable(type, new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default));

    private static bool IsMutable(ITypeSymbol type, HashSet<ITypeSymbol> visited)
    {
        if (type is IArrayTypeSymbol)
            return true;

        if (type is not INamedTypeSymbol named
            || named.SpecialType != SpecialType.None
            || named.TypeKind is TypeKind.Enum or TypeKind.Delegate)
            return false;

        if (ImmutableNamespaces.Contains(named.ContainingNamespace.ToDisplayString()) || ReadOnlyWrappers.Contains(FullName(named)))
            return HoldsMutable(named, visited);

        if (IsOrInherits(named, Mutable))
            return true;

        return named.DeclaringSyntaxReferences.Length > 0 && visited.Add(named) && HasSettableState(named, visited);
    }

    private static bool HoldsMutable(INamedTypeSymbol type, HashSet<ITypeSymbol> visited)
    {
        foreach (var argument in type.TypeArguments)
        {
            if (IsMutable(argument, visited))
                return true;
        }

        return false;
    }

    /// <summary>
    /// A class with a field that is not read-only, or any type with a field whose value can change.
    /// A struct read through a read-only field is a copy, so only what its fields refer to counts.
    /// </summary>
    private static bool HasSettableState(INamedTypeSymbol type, HashSet<ITypeSymbol> visited)
    {
        foreach (var member in type.GetMembers())
        {
            if (member is not IFieldSymbol { IsStatic: false, IsConst: false } field)
                continue;

            if ((type.IsReferenceType && !field.IsReadOnly) || IsMutable(field.Type, visited))
                return true;
        }

        return false;
    }

    private static bool IsOrInherits(INamedTypeSymbol type, HashSet<string> names)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (names.Contains(FullName(current)))
                return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (names.Contains(FullName(contract)))
                return true;
        }

        return false;
    }

    private static string FullName(INamedTypeSymbol type) =>
        type.ContainingNamespace.IsGlobalNamespace
            ? type.MetadataName
            : $"{type.ContainingNamespace.ToDisplayString()}.{type.MetadataName}";
}
