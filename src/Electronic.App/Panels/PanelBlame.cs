using System.Diagnostics;
using System.Runtime.Loader;
using Avalonia.VisualTree;

namespace Electronic.App.Panels;

/// <summary>
/// Finds the panel that threw what reached the dispatcher, which does not say: by the mods whose assemblies are in the
/// stack trace; among the panels of one mod, by the types of the trace, then by where the input was.
/// </summary>
internal static class PanelBlame
{
    /// <returns>Null when no panel, or several, could have.</returns>
    public static PanelHost? Find(Exception error, IReadOnlyList<PanelHost> hosts, object? source)
    {
        var types = Types(error).ToList();
        foreach (var mod in types.Select(Mod).OfType<string>().Distinct())
        {
            List<PanelHost> candidates = [.. hosts.Where(host => Mod(host.Panel.GetType()) == mod)];
            if (candidates.Count == 0)
                continue;
            if (candidates.Count == 1)
                return candidates[0];

            var thrown = types.Where(type => Mod(type) == mod).Select(Outer).ToHashSet();
            List<PanelHost> traced = [.. candidates.Where(host => TypesOf(host).Any(type => thrown.Contains(Outer(type))))];
            if (traced.Count == 1)
                return traced[0];
            if (traced.Count > 1)
                candidates = traced;

            var under = (source as Avalonia.Visual)?.GetSelfAndVisualAncestors().OfType<PanelHost>().FirstOrDefault();
            return under is not null && candidates.Contains(under) ? under : null;
        }

        return null;
    }

    /// <summary>The mod that loaded an assembly, by the name of its load context; null for the program's.</summary>
    public static string? Mod(Type type)
    {
        const string prefix = "mod:";
        var name = AssemblyLoadContext.GetLoadContext(type.Assembly)?.Name;
        return name?.StartsWith(prefix, StringComparison.Ordinal) == true ? name[prefix.Length..] : null;
    }

    // Lambdas and async methods are in types nested in the one that wrote them.
    private static Type Outer(Type type)
    {
        while (type.DeclaringType is { } outer)
            type = outer;
        return type;
    }

    private static IEnumerable<Type> TypesOf(PanelHost host)
    {
        yield return host.Panel.GetType();
        if (host.View is not { } view)
            yield break;

        foreach (var control in view.GetSelfAndVisualDescendants())
            yield return control.GetType();
    }

    private static IEnumerable<Type> Types(Exception error)
    {
        for (Exception? each = error; each is not null; each = each.InnerException)
        {
            foreach (var frame in new StackTrace(each).GetFrames())
            {
                if (frame.GetMethod()?.DeclaringType is { } type)
                    yield return type;
            }
        }
    }
}
