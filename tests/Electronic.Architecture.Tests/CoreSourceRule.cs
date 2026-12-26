using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Electronic.Architecture.Tests;

/// <summary>
/// The sources of Core: each file that declares a type in one of the five folders, each file of Parts/ in the folder of a
/// part, and each type in the namespace of its folder. Sources are read too because the assembly does not say which folder a
/// type comes from.
/// </summary>
internal static class CoreSourceRule
{
    public static IReadOnlyList<string> Faults(string root) =>
        [.. Repository.Files(root, CoreLayout.Path)
            .Where(path => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            .SelectMany(path => FileFaults(root, path))];

    private static IEnumerable<string> FileFaults(string root, string path)
    {
        var parts = path[(CoreLayout.Path.Length + 1)..].Split('/');
        var folders = parts[..^1];

        if (folders is ["Parts"])
        {
            yield return $"{path}: a part's source file goes into its own folder under Parts/.";
            yield break;
        }

        var expected = string.Join('.', ["Core", .. folders]);
        var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(Path.Combine(root, path)));

        // Nested types follow their outer type, so the search stops at the first type.
        var types = tree.GetRoot()
            .DescendantNodes(node => node is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)
            .OfType<MemberDeclarationSyntax>()
            .Where(node => node is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax)
            .ToList();

        var isModClass = parts is ["CoreMod.cs"];
        if (!isModClass && (folders is [] || !CoreLayout.Folders.Contains(folders[0])))
        {
            if (types.Count > 0)
            {
                yield return $"{path}: a source file goes into {string.Join(", ", CoreLayout.Folders.Select(f => f + "/"))}; "
                    + "only CoreMod.cs is at the root.";
            }

            yield break;
        }

        foreach (var type in types)
        {
            var name = type is DelegateDeclarationSyntax @delegate
                ? @delegate.Identifier.Text
                : ((BaseTypeDeclarationSyntax)type).Identifier.Text;
            var space = string.Join('.', type.Ancestors().OfType<BaseNamespaceDeclarationSyntax>()
                .Reverse().Select(n => n.Name.ToString()));

            if (space != expected)
            {
                yield return $"{path}: {name} is in {(space == "" ? "no namespace" : "namespace " + space)}; "
                    + $"in this folder it goes into {expected}.";
            }
        }
    }
}
