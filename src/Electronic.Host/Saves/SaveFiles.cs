namespace Electronic.Host.Saves;

/// <summary>What a save changes on the disk, one step at a time, so that a test can stop between two.</summary>
internal interface ISaveFiles
{
    /// <summary>Writes the whole file and returns once it is on the disk.</summary>
    void Write(string path, ReadOnlySpan<byte> bytes);

    /// <summary>Takes the place of <paramref name="to"/>, if there is one.</summary>
    void Move(string from, string to);
}

internal sealed class SaveFiles : ISaveFiles
{
    public static SaveFiles Disk { get; } = new();

    public void Write(string path, ReadOnlySpan<byte> bytes)
    {
        using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        file.Write(bytes);
        file.Flush(flushToDisk: true);
    }

    public void Move(string from, string to) => File.Move(from, to, overwrite: true);
}
