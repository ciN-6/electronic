using System.Collections.Immutable;
using System.Reflection;

namespace Electronic.Analyzers;

/// <summary>
/// One line of an embedded symbol list: a documentation ID in the format of
/// <c>BannedSymbols.txt</c> (<c>T:</c>, <c>M:</c>, <c>P:</c>, <c>F:</c>, <c>E:</c>, <c>N:</c>), and
/// for a banned symbol the reason, which names what to use instead.
/// </summary>
internal sealed class SymbolListEntry(string documentationId, string reason)
{
    public string DocumentationId { get; } = documentationId;

    public string Reason { get; } = reason;

    /// <summary>The entry as the diagnostic names it: the documentation ID without its prefix.</summary>
    public string Name => DocumentationId.Substring(2);
}

/// <summary>The two lists embedded in the analyzer: what is banned, and the exceptions to it.</summary>
internal static class SymbolLists
{
    /// <summary>Symbols parts and the engine must not use, each with the reason.</summary>
    public static ImmutableArray<SymbolListEntry> Banned { get; } = Read("BannedSymbols.txt");

    /// <summary>Symbols inside a banned namespace or type that stay allowed.</summary>
    public static ImmutableArray<SymbolListEntry> Allowed { get; } = Read("AllowedSymbols.txt");

    /// <summary>
    /// Reads an embedded list. Each line is a documentation ID, optionally followed by <c>;</c> and
    /// a reason; <c>//</c> starts a comment and blank lines are skipped.
    /// </summary>
    private static ImmutableArray<SymbolListEntry> Read(string resource)
    {
        using var stream = typeof(SymbolLists).GetTypeInfo().Assembly.GetManifestResourceStream($"Electronic.Analyzers.{resource}")
            ?? throw new InvalidOperationException($"The embedded list {resource} is missing.");
        using var reader = new StreamReader(stream);

        var entries = ImmutableArray.CreateBuilder<SymbolListEntry>();
        for (var line = reader.ReadLine(); line is not null; line = reader.ReadLine())
        {
            var comment = line.IndexOf("//", StringComparison.Ordinal);
            var content = (comment >= 0 ? line.Substring(0, comment) : line).Trim();
            if (content.Length == 0)
                continue;

            var separator = content.IndexOf(';');
            entries.Add(separator >= 0
                ? new SymbolListEntry(content.Substring(0, separator).Trim(), content.Substring(separator + 1).Trim())
                : new SymbolListEntry(content, ""));
        }

        return entries.ToImmutable();
    }
}
