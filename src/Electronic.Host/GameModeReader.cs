using Electronic.Contract;

namespace Electronic.Host;

internal sealed class GameModeReader : IItemReader<GameModeData>
{
    public GameModeData Read(ItemFields item) => new(item.Id, item.Class<IGameMode>("class"));
}
