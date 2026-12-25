namespace Electronic.Host.Tests;

/// <summary>A damaged assembly refuses its mod, or is left alone: it never gets out of the loader.</summary>
public sealed class CorruptAssemblyTests : IDisposable
{
    private readonly TestMods _mods = new();

    public void Dispose() => _mods.Dispose();

    /// <summary>The bytes of an assembly with a class, a reference and a few names to damage.</summary>
    private byte[] Sound()
    {
        _mods.Mod("sound");
        var path = _mods.CompileClass("sound", "Sound", register: "Console.WriteLine(\"x\");");
        var bytes = File.ReadAllBytes(path);
        File.Delete(path);
        return bytes;
    }

    private void Damaged(string id, byte[] bytes, bool named)
    {
        _mods.Mod(id, named ? [TestMods.Code("A" + id)] : []);
        File.WriteAllBytes(Path.Combine(_mods.Folder(id), "A" + id + ".dll"), bytes);
    }

    /// <summary>The same damage at each run: the seed is the case.</summary>
    private static byte[] Scramble(byte[] sound, int seed)
    {
        var random = new Random(seed);
        var bytes = sound.ToArray();
        // Past the headers of the file, where the metadata and its names lie.
        var metadata = bytes.AsSpan().IndexOf("BSJB"u8);
        for (var i = 0; i < 8; i++)
            bytes[random.Next(metadata, bytes.Length)] = (byte)random.Next(256);
        return bytes;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Truncated_and_scrambled_assemblies_never_get_out_of_the_loader(bool named)
    {
        var sound = Sound();
        var cases = 0;
        for (var length = 0; length < sound.Length; length += 487)
            Damaged($"cut-{length}", sound[..length], named && ++cases > 0);
        for (var seed = 0; seed < 40; seed++)
            Damaged($"scrambled-{seed}", Scramble(sound, seed), named && ++cases > 0);
        // Words all along the metadata overwritten: the sizes and offsets its reader trusts.
        var start = sound.AsSpan().IndexOf("BSJB"u8);
        for (var at = start; at + 4 <= sound.Length; at += 36)
        {
            foreach (var word in (uint[])[0, 0x7FFFFFFF, 0xFFFFFFFF])
            {
                var bytes = sound.ToArray();
                BitConverter.TryWriteBytes(bytes.AsSpan(at), word);
                Damaged($"word-{at}-{word}", bytes, named && ++cases > 0);
            }
        }

        _mods.Mod("zulu");

        var loaded = _mods.Load();

        Assert.Contains("zulu", loaded.Ids());
        Assert.All(loaded.Refused, mod => Assert.StartsWith("mods.refused.", mod.Reason.Key));
    }
}
