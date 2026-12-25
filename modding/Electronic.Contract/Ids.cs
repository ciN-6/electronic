namespace Electronic.Contract;

/// <summary>The one rule for ids: lowercase letters, digits and hyphens.</summary>
internal static class Ids
{
    public static bool IsValid(string? id) =>
        !string.IsNullOrEmpty(id) && id.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-');
}
