using Electronic.Contract;

namespace Electronic.Host.Saves;

/// <summary>A playthrough held by this program until disposed: no other opens it meanwhile.</summary>
public sealed class OpenPlaythrough : IDisposable
{
    private readonly SaveFolder _folder;
    private FileStream? _lock;

    internal OpenPlaythrough(SaveFolder folder, string id, PlaythroughSave save, bool fromBackup, FileStream held)
    {
        _folder = folder;
        _lock = held;
        Id = id;
        Save = save;
        FromBackup = fromBackup;
    }

    public string Id { get; }

    /// <summary>As read when it opened.</summary>
    public PlaythroughSave Save { get; }

    /// <summary>The file could not be read: <see cref="Save"/> is the one before, of its <c>SavedAt</c>.</summary>
    public bool FromBackup { get; }

    /// <summary>Writes it as saved now; the one before is kept.</summary>
    /// <returns>Null, or why the disk refused: the next write tries again.</returns>
    public Message? Write(PlaythroughSave save)
    {
        ObjectDisposedException.ThrowIf(_lock is null, this);
        return _folder.Write(Id, save);
    }

    public void Dispose()
    {
        _lock?.Dispose();
        _lock = null;
    }
}
