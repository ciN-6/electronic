namespace Electronic.Contract;

/// <summary>What a saved state knows of the playthrough it is made for.</summary>
public interface IPlaythroughContext
{
    IGameMode Mode { get; }

    /// <summary>Asks for a save, heard at the end of the current slice.</summary>
    void AskToSave();
}
