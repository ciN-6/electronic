namespace Electronic.Contract;

/// <summary>The extension points of the host. No mod opens them.</summary>
public static class HostPoints
{
    /// <summary>Also fed by the files of <c>parts/</c>.</summary>
    public static readonly ExtensionPoint<PartData> Parts = new("parts");

    /// <summary>Also fed by the files of <c>modes/</c>.</summary>
    public static readonly ExtensionPoint<GameModeData> GameModes = new("game-modes");

    /// <summary>Code only. A mod gives one item at most, under its own id.</summary>
    public static readonly ExtensionPoint<SavedStateData> SavedStates = new("saved-states");
}
