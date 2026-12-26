using Electronic.Contract;
using Electronic.Host.Builds;
using Electronic.Host.Mods;

namespace Electronic.Host.Saves;

/// <summary>Makes the save of a playthrough as it now is, over the one it was read from.</summary>
/// <param name="states">Those of the mods loaded that keep something, by the id of the mod.</param>
internal sealed class SaveCapture(
    PlaythroughSave read, LoadedMods mods, IReadOnlyDictionary<string, PartData> parts,
    IReadOnlyDictionary<string, IReadOnlyList<string>> partGivers,
    IReadOnlyList<(string Mod, ISavedState State)> states, PlaythroughContext context)
{
    public PlaythroughContext Context { get; } = context;

    /// <summary>A state that throws lets a <see cref="SavedStateFailure"/> out.</summary>
    public PlaythroughSave Capture(BuildState build, int nextId, ulong? seed)
    {
        List<SavedModel> models = [];
        List<SavedPart> saved = [.. build.Parts.Select(part =>
        {
            var ghost = part.Ghost;
            var data = parts.Of(part);
            return new SavedPart(part.Id, Rank(ghost?.Model ?? Model(data, part.Grade)), part.Position, part.Pins)
            {
                Controls = ghost?.Controls ?? data.Controls.Select((control, i) => (control.Id, Value: part.Controls[i]))
                    .ToDictionary(control => control.Id, control => control.Value, StringComparer.Ordinal),
                Burnt = ghost?.Burnt ?? new(
                    [.. part.BurntElements.Select(rank => data.ElementIds[rank])],
                    [.. part.BurntSupplies.Select(rank => data.SupplyIds[rank])],
                    part.IsChipBurnt),
            };
        })];
        List<SavedWire> wires = [.. build.Wires.Select(wire => new SavedWire(
            wire.Id, Rank(wire.Ghost?.Model ?? Model(parts.Of(wire), wire.Grade)), wire.From, wire.To))];

        return read with
        {
            Program = PlaythroughSave.ThisProgram,
            Mods = ModsNow(),
            Models = models,
            Workbenches = [new(SavedWorkbench.MainId, seed, nextId, saved, wires)],
            States = StatesNow(),
        };

        int Rank(SavedModel model)
        {
            var rank = models.FindIndex(each => each.Part == model.Part && each.Grade == model.Grade
                && each.Shape.Equals(model.Shape) && each.Mods.SequenceEqual(model.Mods));
            if (rank < 0)
            {
                rank = models.Count;
                models.Add(model);
            }

            return rank;
        }
    }

    private SavedModel Model(PartData data, string grade) =>
        new(data.Id, grade, partGivers.GetValueOrDefault(data.Id) ?? [], Shape.Of(data));

    // Those loaded with their versions now, then the entries of the others, which still say what they were.
    private List<SavedMod> ModsNow()
    {
        List<SavedMod> now = [.. mods.Mods.Select(mod => new SavedMod(
            mod.Manifest.Id, mod.Manifest.Name, mod.Manifest.Version.Text, ModUse.Loaded))];
        var loaded = now.Select(mod => mod.Id).ToHashSet(StringComparer.Ordinal);
        now.AddRange(read.Mods.Where(mod => !loaded.Contains(mod.Id))
            .Select(mod => mod.Use == ModUse.Removed ? mod : mod with { Use = ModUse.Missing }));
        return now;
    }

    private Dictionary<string, SavedState> StatesNow()
    {
        var now = new Dictionary<string, SavedState>(read.States, StringComparer.Ordinal);
        foreach (var (mod, state) in states)
        {
            var version = mods.Mods.First(each => each.Manifest.Id == mod).Manifest.Version.Text;
            try
            {
                // Cloned and tried here, so that what a mod gives that no file can hold is its fault.
                var kept = new SavedState(version, state.Write().Clone());
                SaveCodec.Check(mod, kept);
                now[mod] = kept;
            }
            catch (Exception error)
            {
                throw new SavedStateFailure(mod, error);
            }
        }

        return now;
    }
}

/// <summary>A mod threw while it gave its state.</summary>
internal sealed class SavedStateFailure(string mod, Exception error) : Exception(error.Message, error)
{
    public string Mod { get; } = mod;
}

/// <summary>What the saved states are given of the playthrough.</summary>
internal sealed class PlaythroughContext(IGameMode mode) : IPlaythroughContext
{
    public IGameMode Mode { get; } = mode;

    /// <summary>Whether a save was asked for since the last one.</summary>
    public bool Asked { get; set; }

    public void AskToSave() => Asked = true;
}
