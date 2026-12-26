using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>
/// One attempt to load: both passes, with registries, instances and a log of its own. Its first fault throws
/// <see cref="ModFault"/>, and the next attempt goes without that mod.
/// </summary>
internal sealed class Attempt
{
    private readonly List<(ModCandidate? Mod, IModClass Class)> _classes = [];
    private readonly TextFiles _texts = new();

    public ItemStore Store { get; } = new();
    public List<Message> Log { get; } = [];
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Texts => _texts.Texts;

    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Documents => _texts.Documents;

    public void Run(IModClass? program, IReadOnlyList<ModCandidate> order, ModClasses classes)
    {
        if (program is not null)
            Register(null, program);

        for (var i = 0; i < order.Count; i++)
        {
            var mod = order[i];
            classes.Prepare(mod, [.. order.Take(i)]);
            if (ModCode.Run(mod.Id, mod.PrivateAssembly?.Path, () => classes.Make(mod)) is { } made)
                Register(mod, made);
            DataFolders.Read(Store, mod.Id, mod.Folder, Log);
            _texts.Read(mod.Id, mod.Folder, Log);
        }

        CheckSavedStates();
        var itemClasses = new ItemClasses(classes, order);
        ItemResolver.Resolve(Store, itemClasses, Log);
        foreach (var (mod, made) in _classes)
            Check(mod, made);
        itemClasses.EndLoading();
    }

    // One state for each mod, so that its block of the file is found by its id. Who gave an item is only known here.
    private void CheckSavedStates()
    {
        foreach (var item in Store.Find(HostPoints.SavedStates.Id)?.Entries ?? [])
        {
            if (item.Layers.Find(layer => layer.Mod != item.Id) is { } other)
                throw new ModFault(other.Mod, ModMessages.SavedStateId(item.Id));
        }
    }

    private void Register(ModCandidate? mod, IModClass made)
    {
        _classes.Add((mod, made));
        var registry = new ModRegistry(Store, mod?.Id);
        Pass(mod, () => made.Register(registry), () => registry.Fault);
        registry.Close();
    }

    private void Check(ModCandidate? mod, IModClass made)
    {
        var items = new ModItems(Store, mod?.Id);
        Pass(mod, () => made.Check(items), () => items.Fault);
        items.Close();
    }

    private static void Pass(ModCandidate? mod, Action code, Func<ModFault?> recorded)
    {
        try
        {
            ModCode.Run(mod?.Id, mod?.PrivateAssembly?.Path, () =>
            {
                code();
                return true;
            });
        }
        catch (ModFault) when (recorded() is not null)
        {
            // The fault the host saw comes first, whatever the mod threw after it.
        }

        if (recorded() is { } fault)
            throw fault;
    }
}
