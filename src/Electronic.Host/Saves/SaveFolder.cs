using System.Globalization;
using System.Text.RegularExpressions;
using Electronic.Contract;

namespace Electronic.Host.Saves;

/// <summary>One playthrough as the menu lists it.</summary>
/// <param name="Name">Null, as <paramref name="SavedAt"/> and <paramref name="Mode"/>, unless ready.</param>
/// <param name="Refusal">Why it does not open, unless ready.</param>
public sealed record SavedPlaythrough(
    string Id, string? Name, DateTimeOffset? SavedAt, SavedMode? Mode, SaveStatus Status, Message? Refusal);

/// <summary>
/// The playthroughs of a folder. Each is <c>playthrough-n.json</c>; the one before is its <c>.bak</c>, a write under way
/// its <c>.new</c>, and its <c>.lock</c> is held by whoever has it open. Nothing the disk refuses is thrown.
/// </summary>
public sealed partial class SaveFolder
{
    private const string Prefix = "playthrough-";
    private const string Json = ".json";
    private const string Bak = ".bak";
    private const string New = ".new";

    /// <summary>The file a playthrough opens with, or none.</summary>
    private enum Source
    {
        None,
        Json,
        Backup,
        Written,
    }

    private enum LockStatus
    {
        Held,
        HeldElsewhere,
        Refused,
    }

    private readonly string _folder;
    private readonly TimeProvider _time;
    private readonly ISaveFiles _files;

    public SaveFolder(string folder, TimeProvider time)
        : this(folder, time, SaveFiles.Disk)
    {
    }

    internal SaveFolder(string folder, TimeProvider time, ISaveFiles files)
    {
        _folder = folder;
        _time = time;
        _files = files;
    }

    /// <summary>The most recently saved first. It changes nothing, and lists those open elsewhere too.</summary>
    public IReadOnlyList<SavedPlaythrough> List()
    {
        List<string> ids;
        try
        {
            ids = [.. Directory.EnumerateFiles(_folder)
                .Where(path => Path.GetExtension(path) is Json or Bak or New)
                .Select(path => Path.GetFileNameWithoutExtension(path))
                .Where(IsId)
                .Distinct()];
        }
        catch (Exception error) when (IsRefusal(error))
        {
            return [];
        }

        return [.. ids.Select(Entry)
            .OrderByDescending(each => each.SavedAt ?? DateTimeOffset.MinValue)
            .ThenByDescending(each => Number(each.Id))];
    }

    /// <summary>Writes a new playthrough, under a number never given before.</summary>
    public Message? Create(PlaythroughSave save, out string? id)
    {
        id = null;
        int number;
        try
        {
            Directory.CreateDirectory(_folder);
            number = Directory.EnumerateFiles(_folder)
                .Select(path => Number(Path.GetFileName(path).Split('.')[0]))
                .DefaultIfEmpty()
                .Max();
        }
        catch (Exception error) when (IsRefusal(error))
        {
            return SaveMessages.WriteRefused(error.Message);
        }

        while (true)
        {
            var next = Prefix + (++number).ToString(CultureInfo.InvariantCulture);
            var status = Lock(next, out var held, out var locked);
            if (status == LockStatus.HeldElsewhere)
                continue;
            if (status == LockStatus.Refused)
                return locked;

            using (held!)
            {
                // Another program may have made it since the folder was read.
                if (Exists(next))
                    continue;

                if (Write(next, save) is { } refusal)
                {
                    Discard(At(next, New));
                    return refusal;
                }

                id = next;
                return null;
            }
        }
    }

    /// <returns>Null, with the playthrough held until disposed, or why it does not open.</returns>
    public Message? Open(string id, out OpenPlaythrough? open)
    {
        open = null;
        if (Hold(id, out var held, out var save, out var from) is { } refusal)
            return refusal;

        var damaged = At(id, Json);
        var recovery = from switch
        {
            Source.Written => Promote(id),
            Source.Backup when File.Exists(damaged) => Change(() => _files.Move(damaged, Aside(damaged))),
            _ => null,
        };
        if (recovery is not null)
        {
            held.Dispose();
            return recovery;
        }

        open = new(this, id, save, from == Source.Backup, held);
        return null;
    }

    /// <summary>Changes the name the player gave it, and nothing else.</summary>
    public Message? Rename(string id, string name)
    {
        if (Hold(id, out var held, out var save, out var from) is { } refusal)
            return refusal;

        using (held)
        {
            var renamed = save with { Name = name };
            // A damaged file is left for the opening to say so: the name goes into the copy that opens.
            if (from == Source.Backup)
            {
                return Change(() =>
                {
                    _files.Write(At(id, New), SaveCodec.Write(renamed));
                    _files.Move(At(id, New), At(id, Bak));
                });
            }

            // Writing over the only copy of the last content would risk it.
            return (from == Source.Written ? Promote(id) : null) ?? Replace(id, renamed);
        }
    }

    internal Message? Write(string id, PlaythroughSave save) => Replace(id, save with { SavedAt = _time.GetUtcNow() });

    // The new file is whole on the disk before anything moves: each stop between two steps leaves one that opens.
    private Message? Replace(string id, PlaythroughSave save)
    {
        var bytes = SaveCodec.Write(save);
        return Change(() =>
        {
            _files.Write(At(id, New), bytes);
            if (File.Exists(At(id, Json)))
                _files.Move(At(id, Json), At(id, Bak));
            try
            {
                _files.Move(At(id, New), At(id, Json));
            }
            catch (Exception error) when (IsRefusal(error))
            {
                // Best effort: with no .json, the next save would write over the .new, or an opening take it.
                if (File.Exists(At(id, Bak)))
                    Change(() => _files.Move(At(id, Bak), At(id, Json)));
                throw;
            }
        });
    }

    private Message? Promote(string id) => Change(() => _files.Move(At(id, New), At(id, Json)));

    /// <summary>Locks a playthrough and reads what it opens with, changing nothing.</summary>
    private Message? Hold(string id, out FileStream held, out PlaythroughSave save, out Source from)
    {
        held = null!;
        save = null!;
        from = Source.None;
        if (!IsId(id) || !Exists(id))
            return SaveMessages.Gone();
        if (Lock(id, out var taken, out var locked) != LockStatus.Held)
            return locked;

        Message refusal;
        try
        {
            (var reading, from) = Pick(id);
            if (reading.Save is { } read)
            {
                (held, save) = (taken!, read);
                return null;
            }

            refusal = Why(reading);
        }
        catch (Exception error) when (IsRefusal(error))
        {
            refusal = SaveMessages.ReadRefused(error.Message);
        }

        taken!.Dispose();
        return refusal;
    }

    /// <summary>The file a playthrough opens with: the one that says whether it can.</summary>
    private (SaveReading Reading, Source From) Pick(string id)
    {
        var json = Read(At(id, Json));
        if (json is { Status: not SaveStatus.Unreadable })
            return (json, Source.Json);

        // With no file, a write was stopped before its last step.
        if (json is null && Read(At(id, New)) is { Status: not SaveStatus.Unreadable } written)
            return (written, Source.Written);

        return Read(At(id, Bak)) is { Status: not SaveStatus.Unreadable } backup
            ? (backup, Source.Backup)
            : (new(SaveStatus.Unreadable), Source.None);
    }

    private static SaveReading? Read(string path)
    {
        if (!File.Exists(path))
            return null;

        // Sharing all: a list must not get in the way of whoever is writing.
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var bytes = new MemoryStream();
        file.CopyTo(bytes);
        return SaveCodec.Read(bytes.ToArray());
    }

    private SavedPlaythrough Entry(string id)
    {
        Message refusal;
        var status = SaveStatus.Unreadable;
        try
        {
            var reading = Pick(id).Reading;
            if (reading.Save is { } save)
                return new(id, save.Name, save.SavedAt, save.Mode, SaveStatus.Ready, null);

            status = reading.Status;
            refusal = Why(reading);
        }
        catch (Exception error) when (IsRefusal(error))
        {
            refusal = SaveMessages.ReadRefused(error.Message);
        }

        return new(id, null, null, null, status, refusal);
    }

    private static Message Why(SaveReading reading) => reading.Status == SaveStatus.TooNew
        ? SaveMessages.TooNew(reading.Program ?? "")
        : SaveMessages.Unreadable();

    /// <param name="refusal">Null when held.</param>
    private LockStatus Lock(string id, out FileStream? held, out Message? refusal)
    {
        held = null;
        refusal = null;
        var path = At(id, ".lock");
        try
        {
            held = new(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            return LockStatus.Held;
        }
        // Held by another: the file is there. A disk that refuses to make it leaves none.
        catch (IOException) when (File.Exists(path))
        {
            refusal = SaveMessages.AlreadyOpen();
            return LockStatus.HeldElsewhere;
        }
        catch (Exception error) when (IsRefusal(error))
        {
            refusal = SaveMessages.WriteRefused(error.Message);
            return LockStatus.Refused;
        }
    }

    private static Message? Change(Action change)
    {
        try
        {
            change();
            return null;
        }
        catch (Exception error) when (IsRefusal(error))
        {
            return SaveMessages.WriteRefused(error.Message);
        }
    }

    private static void Discard(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception error) when (IsRefusal(error))
        {
            // It stays, and is listed as unreadable.
        }
    }

    private static bool IsRefusal(Exception error) => error is IOException or UnauthorizedAccessException;

    private static string Aside(string path)
    {
        var aside = path + ".damaged";
        for (var n = 2; Path.Exists(aside); n++)
            aside = $"{path}.damaged-{n.ToString(CultureInfo.InvariantCulture)}";
        return aside;
    }

    private bool Exists(string id) => File.Exists(At(id, Json)) || File.Exists(At(id, Bak)) || File.Exists(At(id, New));

    private string At(string id, string extension) => Path.Combine(_folder, id + extension);

    private static bool IsId(string id) => IdPattern().IsMatch(id);

    /// <summary>0 for what is no id.</summary>
    private static int Number(string id) => IsId(id) ? int.Parse(id.AsSpan(Prefix.Length), CultureInfo.InvariantCulture) : 0;

    [GeneratedRegex(@"^playthrough-[1-9][0-9]{0,8}\z")]
    private static partial Regex IdPattern();
}
