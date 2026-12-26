using System.Text.Json;

namespace Electronic.Contract;

/// <summary>What a mod keeps in the save of a playthrough, which the host never reads.</summary>
public interface ISavedState
{
    /// <summary>
    /// Called once, before anything else, only if the file holds a state of this mod. Throwing refuses the mod.
    /// </summary>
    void Read(SavedData data);

    /// <summary>
    /// Called on the logic thread between two slices. Throwing closes the playthrough without saving.
    /// </summary>
    JsonElement Write();
}

/// <param name="Version">The version of the mod that wrote the state.</param>
public sealed record SavedData(string Version, JsonElement Json);
