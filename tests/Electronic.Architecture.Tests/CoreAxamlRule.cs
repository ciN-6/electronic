using System.Xml;
using System.Xml.Linq;

namespace Electronic.Architecture.Tests;

/// <summary>
/// The folders of Core kept apart in <c>.axaml</c>, which the analyzer <c>Electronic.Structure</c> does not see: a file
/// names no namespace of another folder, nor the root one, through which <c>CoreMod</c> would be a way in.
/// </summary>
internal static class CoreAxamlRule
{
    private const string Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    public static IReadOnlyList<string> Faults(string root) =>
        [.. Repository.Files(root, CoreLayout.Path)
            .Where(path => path.EndsWith(".axaml", StringComparison.OrdinalIgnoreCase))
            .SelectMany(path => FileFaults(root, path))];

    private static IEnumerable<string> FileFaults(string root, string path)
    {
        var inCore = path[(CoreLayout.Path.Length + 1)..].Split('/');
        // A file at the root has no folder: it may name none.
        var own = inCore.Length > 1 ? "Core." + inCore[0] : "Core";
        var xml = XDocument.Load(Path.Combine(root, path), LoadOptions.SetLineInfo);

        foreach (var attribute in xml.Descendants().Attributes())
        {
            var at = $"{path}:{((IXmlLineInfo)attribute).LineNumber}:";

            if (attribute.IsNamespaceDeclaration && Named(attribute.Value) is { } named && IsClosed(named, own))
            {
                yield return $"{at} {own} names {named}: a folder sees no other; "
                    + "go through the host, Core.Contract or an id.";
            }
            else if (attribute.Name == XName.Get("Class", Xaml)
                && !attribute.Value.StartsWith(own + ".", StringComparison.Ordinal))
            {
                yield return $"{at} x:Class {attribute.Value} is not in {own}, the folder of the file.";
            }
        }
    }

    /// <summary>The CLR namespace a declaration names, or null when it names a URI.</summary>
    private static string? Named(string declaration)
    {
        foreach (var scheme in (string[])["using:", "clr-namespace:"])
        {
            if (declaration.StartsWith(scheme, StringComparison.Ordinal))
                return declaration[scheme.Length..].Split(';')[0].Trim();
        }

        return null;
    }

    private static bool IsClosed(string named, string own) => named.Split('.') switch
    {
        ["Core"] => true,
        ["Core", var folder, ..] => CoreLayout.Folders.Contains(folder) && "Core." + folder != own,
        _ => false,
    };
}
