using System.Diagnostics;
using System.Runtime.Loader;
using Avalonia.VisualTree;
using Electronic.Host.Mods;

namespace Electronic.App.Panels;

/// <summary>
/// Finds the panel that threw what reached the dispatcher, which does not say: first the panel the input was on, if its
/// mod is in the stack trace; else by the mods of the trace from the outermost, and among the panels of one mod by the
/// types of the trace. A mod seen only in its contract assembly is not blamed while another mod is there.
/// </summary>
internal static class PanelBlame
{
    /// <param name="source">Where the input being handled was, if one was.</param>
    /// <returns>Null when no panel, or several, could have.</returns>
    public static PanelHost? Find(Exception error, IReadOnlyList<PanelHost> hosts, object? source, IReadOnlyList<LoadedMod> mods)
    {
        var types = Types(error).ToList();
        var traced = types.Select(Mod).OfType<string>().Distinct().ToList();
        var working = types.Where(type => !IsContract(type, mods)).Select(Mod).ToHashSet();
        List<string> blamable = traced.Count > 1 ? [.. traced.Where(working.Contains)] : traced;

        var under = (source as Avalonia.Visual)?.GetSelfAndVisualAncestors().OfType<PanelHost>().FirstOrDefault();
        if (under is not null && Mod(under.Panel.GetType()) is { } pointed && blamable.Contains(pointed))
            return under;

        foreach (var mod in blamable)
        {
            List<PanelHost> candidates = [.. hosts.Where(host => Mod(host.Panel.GetType()) == mod)];
            if (candidates.Count == 1)
                return candidates[0];

            var thrown = types.Where(type => Mod(type) == mod).Select(Outer).ToHashSet();
            List<PanelHost> matching = [.. candidates.Where(host => TypesOf(host).Any(type => thrown.Contains(Outer(type))))];
            if (matching.Count == 1)
                return matching[0];
        }

        return null;
    }

    private static bool IsContract(Type type, IReadOnlyList<LoadedMod> mods) => mods.Any(mod =>
        mod.Manifest.Id == Mod(type) && mod.Manifest.Contract is { } contract
        && Path.GetFileNameWithoutExtension(contract.Assembly) == type.Assembly.GetName().Name);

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

    // Outermost first: an exception that wraps another was thrown further out, and a trace lists its innermost frame first.
    private static IEnumerable<Type> Types(Exception error)
    {
        for (Exception? each = error; each is not null; each = each.InnerException)
        {
            foreach (var frame in new StackTrace(each).GetFrames().Reverse())
            {
                if (frame.GetMethod()?.DeclaringType is { } type)
                    yield return type;
            }
        }
    }
}
