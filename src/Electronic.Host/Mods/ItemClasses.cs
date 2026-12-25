using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>The classes that data fields name, each looked up in the assembly of the mod that gave the field.</summary>
internal sealed class ItemClasses(ModClasses classes, IReadOnlyList<ModCandidate> mods)
{
    private bool _loading = true;

    /// <summary>From then on, what a constructor throws goes to who calls it.</summary>
    public void EndLoading() => _loading = false;

    public ItemClass<T> Find<T>(string point, string item, string path, MergedNode node, string name)
        where T : class
    {
        var (mod, file) = (node.Mod, node.File);
        var type = ModCode.Run(mod, file, () =>
        {
            var found = classes.Find(mods.Single(candidate => candidate.Id == mod), name)
                ?? throw new ModFault(mod, ModMessages.ItemClassAbsent(point, item, path, name), file);
            return found.IsVisible && !found.IsAbstract && !found.ContainsGenericParameters
                && typeof(T).IsAssignableFrom(found) && found.GetConstructor(Type.EmptyTypes) is not null
                    ? found
                    : throw new ModFault(
                        mod, ModMessages.ItemClassUnfit(point, item, path, name, typeof(T).Name), file);
        });

        T Make() => (T)Activator.CreateInstance(type)!;

        return new(() => _loading ? ModCode.Run(mod, file, Make) : Make());
    }
}
