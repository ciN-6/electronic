namespace Electronic.Host.Mods;

/// <summary>
/// Loads the mods of the two folders (Docs/Spec/v2.md, "Contracts between mods"). A mod loads whole or not at all: its
/// first fault refuses it, and everything starts again without it and those that depend on it.
/// </summary>
/// <remarks>Brought over from ModLoader.cs in V1 (6502-builder, c25b817).</remarks>
public static class ModLoader
{
    /// <summary>Never throws for a faulty mod; it does for a fault of the program's own class or readers.</summary>
    public static LoadedMods Load(ModLoaderOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var mods = ModDiscovery.Find(options);
        AssemblyCheck.Run(mods);
        var classes = new ModClasses(options.PanelsContract);
        var failed = new Dictionary<ModCandidate, ModFault>();
        while (true)
        {
            var plan = LoadPlan.Make(mods, failed);
            var attempt = new Attempt();
            try
            {
                attempt.Run(options.Program, plan.Order, classes);
                return Result(plan, attempt);
            }
            catch (ModFault fault) when (plan.Order.Find(mod => mod.Id == fault.Mod) is { } faulty)
            {
                fault.Spent = true;
                failed.Add(faulty, fault);
            }
        }
    }

    private static LoadedMods Result(LoadPlan plan, Attempt attempt) => new(
        [.. plan.Order.Select(mod => new LoadedMod(mod.Manifest!, mod.Folder, mod.Shipped))],
        [.. plan.Refused
            .OrderBy(pair => pair.Key.Id, StringComparer.Ordinal)
            .ThenByDescending(pair => pair.Key.Shipped)
            .Select(pair => new RefusedMod(
                pair.Key.Id, pair.Key.Name, pair.Key.Version, pair.Key.Folder, pair.Value.File, pair.Value.Reason))],
        attempt.Log,
        attempt.Store,
        attempt.Texts,
        attempt.Documents);
}
