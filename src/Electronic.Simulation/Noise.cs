using Electronic.Simulation.Nets;

namespace Electronic.Simulation;

/// <summary>What the seed draws without a sequence: the same for the same arguments, whoever asks and however often.</summary>
internal static class Noise
{
    public static ulong Hash(ulong seed, ulong a, ulong b = 0, ulong c = 0) => Mix(Mix(Mix(Mix(seed) ^ a) ^ b) ^ c);

    /// <summary>
    /// What an undefined level of a net reads at an instant (ADR-0018): the same for every reader, on every net joined to it.
    /// </summary>
    public static int Level(ulong seed, Net net, long now)
    {
        net = net.Merged;
        return net.PrivatePin == 0
            ? Level(seed, (ulong)net.Index, 0, now, isPin: false)
            : Level(seed, (ulong)net.PrivatePart, (ulong)net.PrivatePin, now, isPin: true);
    }

    /// <summary>The same for a pin joined to nothing.</summary>
    public static int Level(ulong seed, int part, int pin, long now) => Level(seed, (ulong)part, (ulong)pin, now, isPin: true);

    private static int Level(ulong seed, ulong a, ulong b, long now, bool isPin) =>
        (int)((isPin ? Hash(seed, a, b, (ulong)now) : Hash(seed, a, (ulong)now)) & 1);

    private static ulong Mix(ulong x)
    {
        x += 0x9E3779B97F4A7C15UL;
        x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
        x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
        return x ^ (x >> 31);
    }
}
