using System.Globalization;
using System.Text;

namespace Core.Panels.Shared;

/// <summary>
/// The matching rule of the search field, shared by the Shop and the Inventory: it looks at the name shown in the
/// player's language, never at a part's id nor its Datasheet.
/// </summary>
/// <remarks>Brought over from ListSearch.cs in V1 (6502-builder, c25b817).</remarks>
internal static class ListSearch
{
    /// <summary>
    /// Whether <paramref name="name"/> holds every word of <paramref name="typed"/>, in any order and even in the middle of
    /// a word. Case, accents and spaces of the name are ignored; there is no tolerance for typing mistakes. Text that is
    /// empty or made of spaces matches every name.
    /// </summary>
    public static bool Matches(string typed, string name)
    {
        var words = typed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
            return true;
        var folded = Fold(name);
        return words.All(word => folded.Contains(Fold(word), StringComparison.Ordinal));
    }

    /// <summary>Lower case, accents removed, spaces removed.</summary>
    private static string Fold(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (!char.IsWhiteSpace(c) && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }
}
