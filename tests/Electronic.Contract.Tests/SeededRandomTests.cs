using Electronic.Contract.Chips;

namespace Electronic.Contract.Tests;

public sealed class SeededRandomTests
{
    [Fact]
    public void The_same_seed_gives_the_same_draws()
    {
        var first = new SeededRandom(42);
        var second = new SeededRandom(42);

        Assert.Equal(Draws(first, 100), Draws(second, 100));
    }

    [Fact]
    public void Another_seed_gives_other_draws()
    {
        Assert.NotEqual(Draws(new SeededRandom(42), 100), Draws(new SeededRandom(43), 100));
    }

    [Fact]
    public void Seed_zero_still_draws_varied_values()
    {
        var draws = Draws(new SeededRandom(0), 100);

        Assert.True(draws.Distinct().Count() > 90);
    }

    [Fact]
    public void The_algorithm_is_frozen()
    {
        // Saved playthroughs replay a seed: changing the generator changes every replay, so it is pinned here.
        var random = new SeededRandom(1);

        Assert.Equal(
            [0xB3F2AF6D0FC710C5UL, 0x853B559647364CEAUL, 0x92F89756082A4514UL],
            [random.NextUInt64(), random.NextUInt64(), random.NextUInt64()]);
    }

    [Fact]
    public void A_bounded_draw_stays_below_its_bound()
    {
        var random = new SeededRandom(7);

        for (var i = 0; i < 1000; i++)
            Assert.InRange(random.NextInt32(10), 0, 9);
    }

    [Fact]
    public void A_bounded_draw_needs_a_positive_bound()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SeededRandom(7).NextInt32(0));
    }

    [Fact]
    public void Coin_flips_give_both_sides()
    {
        var random = new SeededRandom(3);
        var heads = 0;

        for (var i = 0; i < 1000; i++)
            if (random.NextBoolean()) heads++;

        Assert.InRange(heads, 400, 600);
    }

    private static ulong[] Draws(SeededRandom random, int count)
    {
        var draws = new ulong[count];
        for (var i = 0; i < count; i++)
            draws[i] = random.NextUInt64();
        return draws;
    }
}
