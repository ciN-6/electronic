using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace Electronic.Structure;

/// <summary>The five folders of Core: the segment after <c>Core</c> in a namespace.</summary>
internal static class Folders
{
    /// <summary>Stands for the root namespace <c>Core</c>, where only the mod's class belongs.</summary>
    public const string Root = "";

    // The five of the architecture rules, written again: an analyzer cannot reference a test project.
    public static readonly ImmutableHashSet<string> All = ["Panels", "Parts", "Rules", "Techs", "Validations"];

    /// <summary>The folder of a namespace, or null when it is in none, such as <c>Core.Contract</c>.</summary>
    public static string? Of(INamespaceSymbol? space)
    {
        var names = new Stack<string>();
        for (; space is { IsGlobalNamespace: false }; space = space.ContainingNamespace)
            names.Push(space.Name);

        var parts = names.ToArray();
        return parts.Length > 1 && parts[0] == "Core" && All.Contains(parts[1]) ? parts[1] : null;
    }

    /// <summary>As <see cref="Of"/>, for the namespace of a type, where the root counts too.</summary>
    public static string? OfType(ITypeSymbol type) =>
        type.ContainingNamespace is { Name: "Core", ContainingNamespace.IsGlobalNamespace: true }
            ? Root
            : Of(type.ContainingNamespace);
}
