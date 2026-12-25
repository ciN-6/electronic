using Electronic.Contract;

namespace Electronic.Host;

internal sealed class GameModeReader : IItemReader<GameModeData>
{
    public GameModeData Read(ItemFields item)
    {
        var made = item.Class<IGameMode>("class");
        // Made once now, so that a constructor that throws refuses its mod while mods can still be refused.
        made.Create();
        return new(item.Id, made);
    }
}
