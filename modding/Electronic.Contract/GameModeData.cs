namespace Electronic.Contract;

/// <summary>The data of a game mode: enough for the menu to list it without making it.</summary>
public sealed class GameModeData(string id, ItemClass<IGameMode> @class)
{
    public string Id { get; } = id;

    public ItemClass<IGameMode> Class { get; } = @class;

    public string NameKey => $"mode.{Id}";
}
