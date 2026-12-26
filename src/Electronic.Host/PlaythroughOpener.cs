using Electronic.Contract;
using Electronic.Host.Builds;
using Electronic.Host.Mods;
using Electronic.Host.Saves;

namespace Electronic.Host;

/// <summary>What opening a playthrough comes to. Only <see cref="PlaythroughOpened"/> holds it.</summary>
public abstract record OpenResult;

public sealed record PlaythroughRefused(Message Reason) : OpenResult;

/// <param name="Name">The one the player reads.</param>
public sealed record ModOut(string Id, string Name, Message Reason);

/// <summary>The player opens without these mods, or cancels, which needs no call.</summary>
/// <param name="Accepting">What to open the playthrough again with to go on.</param>
public sealed record PlaythroughAsks(IReadOnlyList<ModOut> Mods, IReadOnlySet<string> Accepting) : OpenResult;

/// <summary>Other mods are loaded: the program starts again, then opens <paramref name="Id"/> with these accepted.</summary>
public sealed record PlaythroughRestarts(string Id, IReadOnlySet<string> Accepted) : OpenResult;

/// <param name="File">Holds the playthrough until disposed, after the logic has stopped; it writes the saves.</param>
/// <param name="GhostMods">The mods that ghosts of the build wait for.</param>
public sealed record PlaythroughOpened(
    Playthrough Playthrough, LoadedMods Mods, OpenPlaythrough File, IReadOnlyList<SavedMod> GhostMods) : OpenResult;

/// <summary>
/// Makes and opens the playthroughs of a player (<c>Docs/Spec/v2.md</c>, "Which mods a playthrough runs"). It keeps the
/// mods it loaded, which no program unloads: one opener for the whole program. Opening runs code of the mods, before any
/// logic thread starts.
/// </summary>
/// <param name="options">Where the mods are, without <c>Only</c>.</param>
public sealed class PlaythroughOpener(ModLoaderOptions options, SaveFolder saves)
{
    // Why a version of a mod could not read the state it keeps in a playthrough, so that it is not run on it again.
    private readonly Dictionary<(string Playthrough, string Mod, string Version), Message> _unread = [];

    // With the selection they were loaded for, as ids and versions.
    private (string Selection, LoadedMods Mods)? _loaded;

    /// <summary>The last mods loaded; null before the first.</summary>
    public LoadedMods? Loaded => _loaded?.Mods;

    /// <summary>Writes a new playthrough, without loading a mod.</summary>
    /// <param name="modIds">Those ticked; what they depend on comes with them.</param>
    /// <param name="modeId">Null for the first mode these mods bring, or the program's if they bring none.</param>
    /// <returns>Null, with its id, or why it is not made.</returns>
    public Message? Create(string name, IReadOnlyCollection<string> modIds, string? modeId, out string? id)
    {
        id = null;
        var catalog = ModCatalog.Read(options);
        var selection = catalog.Select(catalog.WithDependencies(modIds));
        foreach (var (mod, reason) in selection.Out.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            return SaveMessages.ModRefused(catalog.Find(mod)?.Name ?? mod, reason ?? SaveMessages.ModNotInstalled());

        var modes = catalog.Modes(selection.Loading.ToHashSet(StringComparer.Ordinal));
        var mode = modeId is null ? modes.FirstOrDefault() : modes.FirstOrDefault(each => each.Id == modeId);
        if (modeId is not null && mode is null)
            return SaveMessages.NoSuchMode(modeId);

        List<SavedMod> mods = [.. selection.Loading.Select(each => catalog.Find(each)!)
            .Select(mod => new SavedMod(mod.Id, mod.Name, mod.Version!, ModUse.Loaded))];
        return saves.Create(
            new(
                PlaythroughSave.ThisProgram, name, default, mode is null ? null : new(mode.Id, mode.Mod), mods, [],
                [new(SavedWorkbench.MainId, null, 1, [], [])], new Dictionary<string, SavedState>()),
            out id);
    }

    /// <param name="accepted">The mods the player said to open without.</param>
    public OpenResult Open(string id, IReadOnlySet<string>? accepted = null)
    {
        accepted ??= new HashSet<string>();
        if (saves.Open(id, out var file) is { } refusal)
            return new PlaythroughRefused(refusal);

        OpenResult? result = null;
        try
        {
            return result = Open(file!, accepted);
        }
        finally
        {
            if (result is not PlaythroughOpened)
                file!.Dispose();
        }
    }

    private OpenResult Open(OpenPlaythrough file, IReadOnlySet<string> accepted)
    {
        var save = file.Save;
        var asked = save.Mods.Where(mod => mod.Use != ModUse.Removed).Select(mod => mod.Id)
            .ToHashSet(StringComparer.Ordinal);

        // Set once a mod failed to read: the rest then loads again here, before anything is asked.
        var again = false;
        while (true)
        {
            var catalog = ModCatalog.Read(options);
            var all = catalog.WithDependencies(asked);
            var without = Without(file.Id, save, catalog, all);
            var selection = ModCatalog.Read(options with { Without = without }).Select(all);
            if (!again && Judge(save, catalog, selection.Out, accepted) is { } before)
                return before;

            if (Load(catalog, all, without, selection, again) is not { } mods)
                return new PlaythroughRestarts(file.Id, accepted);

            var loaded = mods.Mods.Select(mod => mod.Manifest.Id).ToHashSet(StringComparer.Ordinal);
            if (Judge(save, catalog, LeftOut(all, loaded, selection, mods), accepted) is { } after)
                return after;

            var start = Playthrough.Start(mods, save);
            if (start.FailedMod is { } failed)
            {
                _unread[(file.Id, failed, catalog.Find(failed)!.Version!)] = start.Refusal!;
                again = true;
                continue;
            }

            return start.Playthrough is { } playthrough
                ? new PlaythroughOpened(playthrough, mods, file, Awaited(save, playthrough.Build, loaded))
                : new PlaythroughRefused(start.Refusal!);
        }
    }

    /// <returns>
    /// The mods of the selection, loaded now or already there; null when others are loaded, which only a new process can
    /// change.
    /// </returns>
    /// <param name="again">Whether to load anew in this process, after a mod that failed to read.</param>
    private LoadedMods? Load(
        ModCatalog catalog, IReadOnlySet<string> all, IReadOnlyDictionary<string, Message> without,
        ModSelection selection, bool again)
    {
        var key = string.Join(' ', selection.Loading.Order(StringComparer.Ordinal)
            .Select(mod => $"{mod}@{catalog.Find(mod)!.Version}"));
        if (_loaded is { } kept && kept.Selection == key)
            return kept.Mods;
        if (_loaded is not null && !again)
            return null;

        var mods = ModLoader.Load(options with { Only = all, Without = without });
        _loaded = (key, mods);
        return mods;
    }

    /// <summary>The mods refused before loading: for the state this playthrough keeps of them.</summary>
    private Dictionary<string, Message> Without(
        string playthrough, PlaythroughSave save, ModCatalog catalog, IReadOnlySet<string> ids)
    {
        var without = new Dictionary<string, Message>(options.Without, StringComparer.Ordinal);
        foreach (var (mod, state) in save.States)
        {
            // Of a newer major version than the one installed, which could only overwrite what it does not know.
            if (ids.Contains(mod) && catalog.Find(mod)?.Version is { } installed
                && ModVersion.Parse(installed) is { } have
                && (ModVersion.Parse(state.Version) is not { } wrote || wrote.Major > have.Major))
                without[mod] = SaveMessages.StateTooNew(state.Version, installed);
        }

        foreach (var ((of, mod, version), reason) in _unread)
        {
            if (of == playthrough && catalog.Find(mod)?.Version == version)
                without[mod] = reason;
        }

        return without;
    }

    /// <summary>By id, why each of these mods is not loaded; null for one not installed.</summary>
    private static Dictionary<string, Message?> LeftOut(
        IReadOnlySet<string> all, IReadOnlySet<string> loaded, ModSelection selection, LoadedMods mods) =>
        all.Except(loaded).ToDictionary(
            mod => mod,
            mod => selection.Out.GetValueOrDefault(mod) ?? mods.Refused.FirstOrDefault(each => each.Id == mod)?.Reason,
            StringComparer.Ordinal);

    /// <summary>What the mods that will not load come to: nothing, a refusal, or a question.</summary>
    /// <param name="left">By id, why; null for one not installed.</param>
    private static OpenResult? Judge(
        PlaythroughSave save, ModCatalog catalog, IReadOnlyDictionary<string, Message?> left,
        IReadOnlySet<string> accepted)
    {
        if (save.Mode is { } mode && left.TryGetValue(mode.Mod, out var why))
        {
            return new PlaythroughRefused(why is null
                ? SaveMessages.ModeMissing(Name(mode.Mod))
                : SaveMessages.ModeOut(Name(mode.Mod), why));
        }

        List<ModOut> asked = [.. left.Where(pair => !accepted.Contains(pair.Key))
            .Select(pair => new ModOut(pair.Key, Name(pair.Key), pair.Value ?? SaveMessages.ModNotInstalled()))
            .OrderBy(mod => mod.Name, StringComparer.OrdinalIgnoreCase)];
        return asked.Count > 0
            ? new PlaythroughAsks(asked, accepted.Concat(left.Keys).ToHashSet(StringComparer.Ordinal))
            : null;

        string Name(string id) => save.Mods.FirstOrDefault(mod => mod.Id == id)?.Name ?? catalog.Find(id)?.Name ?? id;
    }

    private static List<SavedMod> Awaited(PlaythroughSave save, BuildState build, IReadOnlySet<string> loaded)
    {
        var awaited = build.Parts.Select(part => part.Ghost).Concat(build.Wires.Select(wire => wire.Ghost))
            .SelectMany(ghost => ghost?.Mods ?? [])
            .ToHashSet(StringComparer.Ordinal);
        awaited.ExceptWith(loaded);
        return [.. save.Mods.Where(mod => awaited.Contains(mod.Id))];
    }
}
