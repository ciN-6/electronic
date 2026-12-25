namespace Electronic.Contract.Chips;

/// <summary>
/// The random source drawn from the seed: the same seed gives the same draws, on every machine, in every
/// version of the game. Parts draw from nothing else, so a seed can be replayed.
/// </summary>
/// <remarks>
/// xoshiro256** (Blackman and Vigna), its state filled from the seed by SplitMix64. The algorithm is part
/// of the contract: changing it changes every replay. No draw allocates.
/// </remarks>
public sealed class SeededRandom
{
    private ulong _s0, _s1, _s2, _s3;

    /// <summary>Starts the sequence of draws for this seed.</summary>
    public SeededRandom(ulong seed)
    {
        var x = seed;
        _s0 = SplitMix64(ref x);
        _s1 = SplitMix64(ref x);
        _s2 = SplitMix64(ref x);
        _s3 = SplitMix64(ref x);
    }

    /// <summary>The next 64 random bits.</summary>
    public ulong NextUInt64()
    {
        var result = ulong.RotateLeft(_s1 * 5, 7) * 9;
        var t = _s1 << 17;

        _s2 ^= _s0;
        _s3 ^= _s1;
        _s1 ^= _s2;
        _s0 ^= _s3;
        _s2 ^= t;
        _s3 = ulong.RotateLeft(_s3, 45);

        return result;
    }

    /// <summary>A number from 0 to <paramref name="maxExclusive"/> − 1, without bias.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxExclusive"/> is not positive.</exception>
    public int NextInt32(int maxExclusive)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxExclusive);

        // Lemire's multiply-and-reject on 32 bits.
        var bound = (uint)maxExclusive;
        var product = (ulong)(uint)(NextUInt64() >> 32) * bound;
        if ((uint)product < bound)
        {
            var threshold = (uint)-bound % bound;
            while ((uint)product < threshold)
                product = (ulong)(uint)(NextUInt64() >> 32) * bound;
        }
        return (int)(product >> 32);
    }

    /// <summary>A coin flip.</summary>
    public bool NextBoolean() => (NextUInt64() >> 63) != 0;

    private static ulong SplitMix64(ref ulong x)
    {
        x += 0x9E3779B97F4A7C15UL;
        var z = x;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}
