using System.Xml.Linq;

namespace Electronic.Architecture.Tests;

/// <summary>
/// Core is built with <c>Electronic.Structure</c>, which keeps its folders apart. Without this reference the build would
/// pass and nothing would say so.
/// </summary>
internal static class StructureAnalyzerRule
{
    private const string Project = CoreLayout.Path + "/Core.csproj";

    public static IReadOnlyList<string> Faults(string root)
    {
        var xml = XDocument.Load(Path.Combine(root, Project));
        var wired = xml.Descendants().Any(item => item.Name.LocalName == "ProjectReference"
            && ((string?)item.Attribute("Include") ?? "").Replace('\\', '/').Split('/')[^1]
                == "Electronic.Structure.csproj"
            && Has(item, "OutputItemType", "Analyzer")
            && Has(item, "ReferenceOutputAssembly", "false"));

        return wired
            ? []
            : [$"{Project}:1: Core does not run Electronic.Structure: reference it with "
                + "OutputItemType=\"Analyzer\" and ReferenceOutputAssembly=\"false\"."];
    }

    private static bool Has(XElement item, string metadata, string value) =>
        string.Equals((string?)item.Attribute(metadata), value, StringComparison.OrdinalIgnoreCase);
}
