using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis.CSharp;

namespace Electronic.Architecture.Tests;

/// <summary>
/// The texts written in the sources of a folder: the strings of C#, and the values and texts of <c>.axaml</c>. Comments
/// are not texts. Each comes with its file and line.
/// </summary>
internal static class SourceStrings
{
    public sealed record Text(string Path, int Line, string Value);

    public static IEnumerable<Text> Under(string root, string folder)
    {
        foreach (var path in Repository.Files(root, folder))
        {
            var file = System.IO.Path.Combine(root, path);
            if (path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var text in OfCSharp(path, File.ReadAllText(file)))
                    yield return text;
            }
            else if (path.EndsWith(".axaml", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var text in OfAxaml(path, file))
                    yield return text;
            }
        }
    }

    /// <summary>The faults of the texts that are, whole, one of <paramref name="ids"/>.</summary>
    public static IReadOnlyList<string> Faults(string root, string folder, IReadOnlySet<string> ids, string why) =>
        [.. Under(root, folder)
            .Where(text => ids.Contains(text.Value))
            .Select(text => $"{text.Path}:{text.Line}: \"{text.Value}\" {why}")];

    // Comments are trivia: the tokens do not hold them.
    private static IEnumerable<Text> OfCSharp(string path, string source) =>
        CSharpSyntaxTree.ParseText(source).GetRoot().DescendantTokens()
            .Where(token => token.Kind() is SyntaxKind.StringLiteralToken
                or SyntaxKind.SingleLineRawStringLiteralToken or SyntaxKind.MultiLineRawStringLiteralToken
                or SyntaxKind.Utf8StringLiteralToken or SyntaxKind.Utf8SingleLineRawStringLiteralToken
                or SyntaxKind.Utf8MultiLineRawStringLiteralToken or SyntaxKind.InterpolatedStringTextToken)
            .Select(token => new Text(path, token.GetLocation().GetLineSpan().StartLinePosition.Line + 1, token.ValueText));

    private static IEnumerable<Text> OfAxaml(string path, string file)
    {
        var xml = XDocument.Load(file, LoadOptions.SetLineInfo | LoadOptions.PreserveWhitespace);

        foreach (var element in xml.Descendants())
        {
            foreach (var attribute in element.Attributes())
                yield return new(path, Line(attribute), attribute.Value);
        }

        // XAML trims the text of an element; the line is that of the first character left.
        foreach (var node in xml.DescendantNodes().OfType<XText>())
        {
            var leading = node.Value[..^node.Value.TrimStart().Length];
            yield return new(path, Line(node) + leading.Count(c => c == '\n'), node.Value.Trim());
        }
    }

    private static int Line(IXmlLineInfo node) => node.LineNumber;
}
