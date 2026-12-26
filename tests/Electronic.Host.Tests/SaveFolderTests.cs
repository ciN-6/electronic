using Electronic.Contract;
using Electronic.Host.Saves;
using Electronic.Tests;

namespace Electronic.Host.Tests;

public sealed class SaveFolderTests : IDisposable
{
    private static readonly DateTimeOffset Noon = new(2027, 1, 8, 12, 0, 0, TimeSpan.Zero);

    private readonly TemporaryFolder _folder = new("saves-");
    private readonly Now _now = new();

    public void Dispose() => _folder.Dispose();

    private SaveFolder Saves(ISaveFiles? files = null) =>
        files is null ? new(Root, _now) : new(Root, _now, files);

    private string Root => Path.Combine(_folder.Path, "saves");

    private string At(string name) => Path.Combine(Root, name);

    private string Create(string name)
    {
        Assert.Null(Saves().Create(SaveSample.Save(name), out var id));
        return id!;
    }

    private OpenPlaythrough Open(string id, ISaveFiles? files = null)
    {
        var refusal = Saves(files).Open(id, out var open);
        Assert.Null(refusal);
        return open!;
    }

    private void Write(string id, string name)
    {
        using var open = Open(id);
        Assert.Null(open.Write(SaveSample.Save(name)));
    }

    private string NameOpened(string id)
    {
        using var open = Open(id);
        return open.Save.Name;
    }

    private string Refusal(string id)
    {
        var refusal = Saves().Open(id, out var open);
        Assert.Null(open);
        return refusal!.Key;
    }

    /// <summary>Every file of the folder and its bytes, the locks excepted.</summary>
    private Dictionary<string, string> Disk() => Directory.GetFiles(Root)
        .Where(path => !path.EndsWith(".lock"))
        .ToDictionary(path => Path.GetFileName(path), path => Convert.ToBase64String(File.ReadAllBytes(path)));

    /// <summary>A playthrough saved twice: "new" in its file, "old" in its .bak.</summary>
    private string Twice()
    {
        var id = Create("old");
        Write(id, "new");
        return id;
    }

    [Fact]
    public void A_playthrough_created_opens_with_what_was_saved_at_the_time_of_the_write()
    {
        _now.Utc = Noon;
        var id = Create("Game 1");

        using var open = Open(id);

        Assert.Equal(("playthrough-1", "playthrough-1", "Game 1", Noon), (id, open.Id, open.Save.Name, open.Save.SavedAt));
        Assert.False(open.FromBackup);
        Assert.Equal(
            SaveCodec.Write(SaveSample.Save("Game 1") with { SavedAt = Noon }), File.ReadAllBytes(At(id + ".json")));
    }

    [Fact]
    public void Each_write_keeps_the_one_before_as_bak()
    {
        var id = Twice();

        Assert.Equal("new", SaveCodec.Read(File.ReadAllBytes(At(id + ".json"))).Save!.Name);
        Assert.Equal("old", SaveCodec.Read(File.ReadAllBytes(At(id + ".bak"))).Save!.Name);
        Assert.False(File.Exists(At(id + ".new")));
    }

    [Fact]
    public void A_number_is_never_given_again()
    {
        var first = Create("a");
        foreach (var file in Directory.GetFiles(Root, first + ".*").Where(file => !file.EndsWith(".lock")))
            File.Delete(file);

        Assert.Equal("playthrough-2", Create("b"));
    }

    [Theory]
    [InlineData("playthrough-7")]
    [InlineData("../saves/playthrough-1")]
    [InlineData("other")]
    public void What_is_not_there_is_gone(string id)
    {
        Create("a");
        var files = Directory.GetFiles(Root);

        Assert.Equal("saves.gone", Refusal(id));
        Assert.Equal("saves.gone", Saves().Rename(id, "b")!.Key);
        Assert.Equal(files, Directory.GetFiles(Root));
    }

    [Fact]
    public void A_playthrough_open_once_is_not_open_twice()
    {
        var id = Create("a");
        var open = Open(id);

        Assert.Equal("saves.already-open", Refusal(id));
        Assert.Equal("saves.already-open", Saves().Rename(id, "b")!.Key);

        open.Dispose();
        Assert.Equal("a", NameOpened(id));
        Assert.True(File.Exists(At(id + ".lock")));
        Assert.Throws<ObjectDisposedException>(() => open.Write(SaveSample.Save()));
    }

    /// <param name="step">The step before which the program stops: the .new, .json to .bak, .new to .json.</param>
    [Theory]
    [InlineData(1, "new")]
    [InlineData(2, "new")]
    [InlineData(3, "newer")]
    [InlineData(4, "newer")]
    public void A_write_stopped_between_two_steps_leaves_a_playthrough_that_opens(int step, string expected)
    {
        var id = Twice();
        var files = new Stopping { Before = step };
        using (var open = Open(id, files))
        {
            var error = Record.Exception(() => open.Write(SaveSample.Save("newer")));
            Assert.Equal(step <= 3, error is Stopped);
        }

        using var again = Open(id);
        Assert.Equal((expected, false), (again.Save.Name, again.FromBackup));
    }

    [Fact]
    public void A_new_cut_at_any_byte_leaves_the_old_content_or_the_new()
    {
        var id = Twice();
        _now.Utc = Noon;
        var length = SaveCodec.Write(SaveSample.Save("newer") with { SavedAt = Noon }).Length;
        var before = Directory.GetFiles(Root).ToDictionary(path => path, File.ReadAllBytes);

        // With .json there, and without it, as after a damaged one was set aside.
        foreach (var damaged in new[] { false, true })
        {
            for (var cut = 0; cut <= length; cut++)
            {
                Restore(before);
                if (damaged)
                    File.Delete(At(id + ".json"));
                var files = new Stopping { Cut = cut };
                using (var open = Open(id, files))
                    Assert.Throws<Stopped>(() => open.Write(SaveSample.Save("newer")));

                var whole = cut == length;
                Assert.Equal(damaged ? whole ? "newer" : "old" : "new", NameOpened(id));
            }
        }
    }

    private void Restore(Dictionary<string, byte[]> files)
    {
        foreach (var path in Directory.GetFiles(Root))
            File.Delete(path);
        foreach (var (path, bytes) in files)
            File.WriteAllBytes(path, bytes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ \"format\": 1, \"progr")]
    public void A_damaged_file_opens_from_its_bak_and_is_set_aside(string damage)
    {
        var id = Twice();
        var bak = File.ReadAllBytes(At(id + ".bak"));
        File.WriteAllText(At(id + ".json"), damage);

        using (var open = Open(id))
        {
            Assert.Equal(("old", true), (open.Save.Name, open.FromBackup));
            Assert.Equal(SaveCodec.Read(bak).Save!.SavedAt, open.Save.SavedAt);
        }

        Assert.Equal(damage, File.ReadAllText(At(id + ".json.damaged")));
        Assert.Equal(bak, File.ReadAllBytes(At(id + ".bak")));
        Assert.False(File.Exists(At(id + ".json")));

        // Nothing written since: it is still the .bak, and it is said again.
        File.WriteAllText(At(id + ".json"), "again");
        using (var open = Open(id))
            Assert.True(open.FromBackup);
        File.WriteAllText(At(id + ".json"), "and again");
        using (var open = Open(id))
            Assert.True(open.FromBackup);

        Assert.Equal("again", File.ReadAllText(At(id + ".json.damaged-2")));
        Assert.Equal("and again", File.ReadAllText(At(id + ".json.damaged-3")));
        using (var open = Open(id))
        {
            Assert.True(open.FromBackup);
            Assert.Null(open.Write(SaveSample.Save("newer")));
        }

        Assert.Equal(bak, File.ReadAllBytes(At(id + ".bak")));
        Assert.Equal("newer", NameOpened(id));
    }

    [Theory]
    [InlineData("json")]
    [InlineData("bak")]
    public void A_newer_format_is_refused_and_left_as_it_is(string newer)
    {
        var id = Twice();
        File.WriteAllText(At($"{id}.{newer}"), """{ "format": 2, "program": "9.0.0" }""");
        if (newer == "bak")
            File.WriteAllText(At(id + ".json"), "damaged");
        var disk = Disk();

        var refusal = Saves().Open(id, out var open)!;

        Assert.Null(open);
        Assert.Equal(("saves.too-new", "9.0.0"), (refusal.Key, refusal.Arg("version")));
        Assert.Equal("saves.too-new", Saves().Rename(id, "b")!.Key);
        Assert.Equal(disk, Disk());
    }

    [Fact]
    public void Nothing_readable_is_refused_and_nothing_changes()
    {
        var id = Twice();
        File.WriteAllText(At(id + ".json"), "damaged");
        File.WriteAllText(At(id + ".bak"), "damaged too");
        var disk = Disk();

        Assert.Equal("saves.unreadable", Refusal(id));
        Assert.Equal("saves.unreadable", Saves().Rename(id, "b")!.Key);
        Assert.Equal(disk, Disk());
    }

    [Fact]
    public void A_write_the_disk_refuses_is_said_and_the_next_one_tries_again()
    {
        var id = Create("old");
        using var open = Open(id);
        // A folder where the file goes: refused on every system.
        Directory.CreateDirectory(At(id + ".new"));

        var refusal = open.Write(SaveSample.Save("new"))!;

        Assert.Equal("saves.write-refused", refusal.Key);
        Assert.NotEmpty(refusal.Arg("message"));
        Directory.Delete(At(id + ".new"));
        Assert.Null(open.Write(SaveSample.Save("new")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_write_refused_at_its_last_step_leaves_the_last_good_file_in_its_place(bool damaged)
    {
        var id = Twice();
        var good = File.ReadAllBytes(At(id + (damaged ? ".bak" : ".json")));
        if (damaged)
            File.WriteAllText(At(id + ".json"), "damaged");

        using (var open = Open(id, new RefusingLastStep()))
            Assert.Equal("saves.write-refused", open.Write(SaveSample.Save("newer"))!.Key);

        // Left without saving: what was refused does not come back.
        Assert.Equal(good, File.ReadAllBytes(At(id + ".json")));
        Assert.Equal(damaged ? "old" : "new", NameOpened(id));
    }

    [Fact]
    public void A_disk_that_refuses_is_a_message_never_an_exception()
    {
        var id = Twice();
        File.WriteAllText(At(id + ".json"), "damaged");

        // Setting aside, then creating.
        Assert.Equal("saves.write-refused", Saves(new Refusing()).Open(id, out var open)!.Key);
        Assert.Null(open);
        Assert.Equal("saves.write-refused", Saves(new Refusing()).Create(SaveSample.Save(), out var created)!.Key);
        Assert.Null(created);
        Assert.Equal("damaged", File.ReadAllText(At(id + ".json")));

        File.WriteAllText(Path.Combine(_folder.Path, "a-file"), "");
        var blocked = new SaveFolder(Path.Combine(_folder.Path, "a-file"), _now);
        Assert.Equal("saves.write-refused", blocked.Create(SaveSample.Save(), out _)!.Key);
        Assert.Empty(blocked.List());
    }

    [Fact]
    public void A_folder_where_a_file_would_be_is_no_file()
    {
        var id = Twice();
        File.Delete(At(id + ".json"));
        Directory.CreateDirectory(At(id + ".json"));

        Assert.Equal("old", Assert.Single(Saves().List()).Name);
    }

    [Fact]
    public void The_list_has_the_most_recent_first_with_what_can_open()
    {
        Assert.Empty(Saves().List());
        _now.Utc = Noon.AddHours(1);
        var recent = Create("recent");
        _now.Utc = Noon;
        var older = Create("older");
        var damaged = Create("damaged");
        File.WriteAllText(At(damaged + ".json"), "damaged");
        var newer = Create("newer");
        File.WriteAllText(At(newer + ".json"), """{ "format": 2 }""");
        var bak = Create("only a bak");
        File.Move(At(bak + ".json"), At(bak + ".bak"));
        var halfway = Create("only a new");
        File.Move(At(halfway + ".json"), At(halfway + ".new"));
        File.WriteAllText(At("notes.json"), "");
        using var open = Open(older);
        var disk = Disk();

        var list = Saves().List();

        Assert.Equal(
            [
                (recent, "recent", SaveStatus.Ready),
                (halfway, "only a new", SaveStatus.Ready),
                (bak, "only a bak", SaveStatus.Ready),
                (older, "older", SaveStatus.Ready),
                (newer, null, SaveStatus.TooNew),
                (damaged, null, SaveStatus.Unreadable),
            ],
            list.Select(each => (each.Id, each.Name, each.Status)));
        Assert.Equal((Noon.AddHours(1), new SavedMode("career", "core")), (list[0].SavedAt, list[0].Mode));
        Assert.Equal(disk, Disk());
    }

    [Fact]
    public void A_new_name_keeps_everything_else()
    {
        _now.Utc = Noon;
        var id = Create("old");
        _now.Utc = Noon.AddDays(1);

        Assert.Null(Saves().Rename(id, "Named"));

        Assert.Equal(
            SaveCodec.Write(SaveSample.Save("Named") with { SavedAt = Noon }), File.ReadAllBytes(At(id + ".json")));
    }

    [Fact]
    public void A_new_name_on_a_damaged_file_leaves_the_message_to_the_opening()
    {
        var id = Twice();
        File.WriteAllText(At(id + ".json"), "damaged");

        Assert.Null(Saves().Rename(id, "Named"));

        using var open = Open(id);
        Assert.Equal(("Named", true), (open.Save.Name, open.FromBackup));
    }

    [Fact]
    public void A_new_name_on_a_playthrough_left_halfway_keeps_its_last_content()
    {
        var id = Twice();
        File.Move(At(id + ".json"), At(id + ".new"));

        Assert.Null(Saves().Rename(id, "Named"));

        Assert.Equal("Named", NameOpened(id));
        Assert.Equal("new", SaveCodec.Read(File.ReadAllBytes(At(id + ".bak"))).Save!.Name);
    }

    private sealed class Now : TimeProvider
    {
        public DateTimeOffset Utc { get; set; } = Noon;

        public override DateTimeOffset GetUtcNow() => Utc;
    }

    private sealed class Stopped : Exception;

    /// <summary>The program stops before a step, or partway through the first write.</summary>
    private sealed class Stopping : ISaveFiles
    {
        private int _step;

        public int Before { get; init; }

        public int? Cut { get; init; }

        public void Write(string path, ReadOnlySpan<byte> bytes)
        {
            Step();
            if (Cut is not { } cut)
            {
                SaveFiles.Disk.Write(path, bytes);
                return;
            }

            SaveFiles.Disk.Write(path, bytes[..cut]);
            throw new Stopped();
        }

        public void Move(string from, string to)
        {
            Step();
            SaveFiles.Disk.Move(from, to);
        }

        private void Step()
        {
            if (++_step == Before)
                throw new Stopped();
        }
    }

    /// <summary>The disk refuses to put the new file in place.</summary>
    private sealed class RefusingLastStep : ISaveFiles
    {
        public void Write(string path, ReadOnlySpan<byte> bytes) => SaveFiles.Disk.Write(path, bytes);

        public void Move(string from, string to)
        {
            if (from.EndsWith(".new", StringComparison.Ordinal))
                throw new IOException("Not now.");
            SaveFiles.Disk.Move(from, to);
        }
    }

    private sealed class Refusing : ISaveFiles
    {
        public void Write(string path, ReadOnlySpan<byte> bytes) => throw new IOException("The disk is full.");

        public void Move(string from, string to) => throw new UnauthorizedAccessException("Not allowed.");
    }
}
