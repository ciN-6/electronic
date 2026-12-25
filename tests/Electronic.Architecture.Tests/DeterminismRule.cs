using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Electronic.Architecture.Tests;

/// <summary>
/// The engine and Core run the determinism analyzer, and nothing silences it there but the exemption of Core.Panels
/// (Docs/Spec/v2.md, "Projects and dependencies"). The files are read: a silenced analyzer leaves no trace in an assembly.
/// </summary>
internal static partial class DeterminismRule
{
    private const string Analyzer = "Electronic.Analyzers";

    private static readonly string[] Projects =
        ["src/Electronic.Simulation/Electronic.Simulation.csproj", CoreLayout.Path + "/Core.csproj"];

    private const string Panels = CoreLayout.Path + "/Panels/";
    private const string ExemptionFile = CoreLayout.Path + "/.editorconfig";
    private const string ExemptionSection = "[Panels/**.cs]";

    public static IReadOnlyList<string> Faults(string root)
    {
        var files = Repository.Files(root).ToList();
        return
        [
            .. Projects.Where(project => !RunsAnalyzer(root, project))
                .Select(project => $"{project}: it must run {Analyzer}, referenced with OutputItemType=\"Analyzer\"."),
            .. files.Where(IsConfiguration).SelectMany(path => ConfigurationFaults(root, path)),
            .. files.Where(IsMsBuild).SelectMany(path => MsBuildFaults(root, path)),
            .. files.Where(IsCheckedSource).SelectMany(path => SourceFaults(root, path)),
        ];
    }

    private static bool RunsAnalyzer(string root, string project) =>
        File.Exists(Path.Combine(root, project))
        && XDocument.Load(Path.Combine(root, project)).Descendants().Any(item =>
            item.Name.LocalName == "ProjectReference"
            && (string?)item.Attribute("OutputItemType") == "Analyzer"
            && Path.GetFileNameWithoutExtension(((string?)item.Attribute("Include") ?? "").Replace('\\', '/')) == Analyzer);

    // A .globalconfig may be included from anywhere; an .editorconfig only reaches the files beneath it.
    private static bool IsConfiguration(string path) =>
        path.EndsWith(".globalconfig", StringComparison.OrdinalIgnoreCase)
        || (Path.GetFileName(path).Equals(".editorconfig", StringComparison.OrdinalIgnoreCase) && Reaches(path));

    /// <summary>Whether the file is inside one of the two projects, or in a folder above one.</summary>
    private static bool Reaches(string path)
    {
        var folder = path[..(path.LastIndexOf('/') + 1)];

        return Projects.Select(project => project[..(project.LastIndexOf('/') + 1)])
            .Any(project => project.StartsWith(folder, StringComparison.Ordinal)
                || folder.StartsWith(project, StringComparison.Ordinal));
    }

    private static IEnumerable<string> ConfigurationFaults(string root, string path)
    {
        var section = "";
        foreach (var (line, number) in File.ReadLines(Path.Combine(root, path)).Select((line, index) => (line.Trim(), index + 1)))
        {
            if (line.StartsWith('['))
                section = line;
            else if (!line.StartsWith('#') && !line.StartsWith(';') && Silencing().IsMatch(line)
                && !(path == ExemptionFile && section == ExemptionSection))
            {
                yield return $"{path}: line {number} silences the determinism analyzer; only {ExemptionFile} may, "
                    + $"in its section {ExemptionSection}.";
            }
        }
    }

    private static bool IsMsBuild(string path) =>
        path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".props", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".targets", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> MsBuildFaults(string root, string path)
    {
        var xml = XDocument.Load(Path.Combine(root, path));

        // A property is an element; NoWarn may also be an attribute of a reference.
        var values = xml.Descendants().Select(e => (e.Name.LocalName, e.Value))
            .Concat(xml.Descendants().Attributes().Select(a => (a.Name.LocalName, a.Value)));

        foreach (var (name, value) in values)
        {
            var quiets = name is "NoWarn" or "WarningsNotAsErrors" && DiagnosticId().IsMatch(value);
            var turnsOff = name is "RunAnalyzers" or "RunAnalyzersDuringBuild" && Reaches(path)
                && value.Trim().Equals("false", StringComparison.OrdinalIgnoreCase);
            if (quiets || turnsOff)
                yield return $"{path}: {name} silences the determinism analyzer; remove it.";
        }
    }

    private static bool IsCheckedSource(string path) =>
        path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
        && !path.StartsWith(Panels, StringComparison.Ordinal)
        && Projects.Any(project => path.StartsWith(project[..(project.LastIndexOf('/') + 1)], StringComparison.Ordinal));

    private static IEnumerable<string> SourceFaults(string root, string path)
    {
        var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(Path.Combine(root, path)));
        var nodes = tree.GetRoot().DescendantNodes(descendIntoTrivia: true).ToList();

        // A disable with no id disables everything.
        var pragma = nodes.OfType<PragmaWarningDirectiveTriviaSyntax>().Any(directive =>
            directive.DisableOrRestoreKeyword.IsKind(SyntaxKind.DisableKeyword)
            && (directive.ErrorCodes.Count == 0 || directive.ErrorCodes.Any(code => DiagnosticId().IsMatch(code.ToString()))));
        if (pragma)
            yield return $"{path}: #pragma warning disable silences the determinism analyzer; remove it.";

        var attribute = nodes.OfType<AttributeSyntax>().Any(a =>
            a.Name.ToString().Contains("SuppressMessage", StringComparison.Ordinal)
            && DiagnosticId().IsMatch(a.ArgumentList?.ToString() ?? ""));
        if (attribute)
            yield return $"{path}: SuppressMessage silences the determinism analyzer; remove it.";
    }

    [GeneratedRegex(@"(?<![A-Za-z])ELD\d{4}", RegexOptions.IgnoreCase)]
    private static partial Regex DiagnosticId();

    // Besides an id: the severity of every analyzer or of the category, and marking code as generated, which is not analyzed.
    [GeneratedRegex(@"(?<![A-Za-z])ELD\d{4}|^dotnet_analyzer_diagnostic\.|^generated_code\s*=\s*true", RegexOptions.IgnoreCase)]
    private static partial Regex Silencing();
}
