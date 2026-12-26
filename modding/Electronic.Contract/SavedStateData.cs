namespace Electronic.Contract;

/// <summary>
/// Makes the saved state of one mod. The id of its item is that of the mod. It is made once for each playthrough, with the
/// context of its own mod, so that a mod with no game mode takes its commands and publishes its states there.
/// </summary>
public sealed class SavedStateData(Func<IPlaythroughContext, ISavedState?> make)
{
    /// <returns>
    /// Null when the mod keeps nothing in this playthrough, such as when its mode does not rule it: a state already in
    /// the file then stays as it is. Null means "saves nothing", not "takes no part".
    /// </returns>
    public ISavedState? Create(IPlaythroughContext context) => make(context);
}
