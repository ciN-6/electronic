using Electronic.Host.Mods;

namespace Electronic.App;

/// <summary>What the player chooses for a new playthrough, before it is made: its name, its mods and its game mode.</summary>
internal sealed class NewPlaythroughChoices
{
    private readonly ModCatalog _catalog;
    private readonly string _proposed;
    private readonly HashSet<string> _ticked;
    private string? _mode;

    /// <summary>Starts with the shipped mods that load, and the first name that no playthrough has.</summary>
    /// <param name="taken">The names of the saved playthroughs.</param>
    /// <param name="nameOf">The name to propose with a number.</param>
    public NewPlaythroughChoices(ModCatalog catalog, IEnumerable<string?> taken, Func<int, string> nameOf)
    {
        _catalog = catalog;
        var names = taken.ToHashSet(StringComparer.Ordinal);
        var number = 1;
        while (names.Contains(nameOf(number)))
            number++;
        Name = _proposed = nameOf(number);
        _ticked = [.. catalog.WithDependencies(
            catalog.Mods.Where(mod => mod.Shipped && mod.Refusal is null).Select(mod => mod.Id))];
    }

    /// <summary>As typed.</summary>
    public string Name { get; set; }

    /// <summary>The name the playthrough gets.</summary>
    public string FinalName => string.IsNullOrWhiteSpace(Name) ? _proposed : Name.Trim();

    public IReadOnlySet<string> Ticked => _ticked;

    /// <summary>Those the ticked mods bring.</summary>
    public IReadOnlyList<CatalogMode> Modes => _catalog.Modes(_ticked);

    /// <summary>The one chosen while its mod is ticked, else the first; null when the mods bring none.</summary>
    public string? Mode
    {
        get
        {
            var modes = Modes;
            return modes.Any(mode => mode.Id == _mode) ? _mode : modes.FirstOrDefault()?.Id;
        }
        set => _mode = value;
    }

    /// <summary>Ticks a mod with what it depends on, or unticks it with what depends on it.</summary>
    public void Toggle(string id)
    {
        if (_ticked.Contains(id))
            _ticked.ExceptWith(_catalog.WithDependents([id]));
        else
            _ticked.UnionWith(_catalog.WithDependencies([id]));
    }
}
