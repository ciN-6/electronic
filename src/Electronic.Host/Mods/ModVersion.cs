using System.Globalization;
using System.Text.RegularExpressions;

namespace Electronic.Host.Mods;

/// <summary>A semantic version. What follows the patch is kept to be shown, and otherwise ignored.</summary>
public sealed partial record ModVersion(int Major, int Minor, int Patch, string Text)
{
    public override string ToString() => Text;

    /// <summary>Whether this version, installed, serves a mod written for <paramref name="asked"/>.</summary>
    internal bool Accepts(ModVersion asked) => Major == asked.Major && Minor >= asked.Minor;

    internal static ModVersion? Parse(string text)
    {
        var match = Semantic().Match(text);
        return match.Success && Number(match.Groups[1], out var major) && Number(match.Groups[2], out var minor)
            && Number(match.Groups[3], out var patch)
            ? new(major, minor, patch, text)
            : null;
    }

    private static bool Number(Group group, out int number) =>
        int.TryParse(group.ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out number);

    [GeneratedRegex(@"^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(-[0-9A-Za-z.-]+)?(\+[0-9A-Za-z.-]+)?\z")]
    private static partial Regex Semantic();
}
