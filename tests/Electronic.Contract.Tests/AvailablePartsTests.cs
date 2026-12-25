namespace Electronic.Contract.Tests;

public sealed class AvailablePartsTests
{
    private static readonly PartCopy Led = new("led", PartData.StandardGradeId);

    [Fact]
    public void With_no_limit_there_is_no_count()
    {
        Assert.False(AvailableParts.NoLimit.HasLimit);
        Assert.Null(AvailableParts.NoLimit.Left(Led));
    }

    [Fact]
    public void A_count_is_that_of_a_part_at_a_grade_and_later_changes_do_not_reach_it()
    {
        var counts = new Dictionary<PartCopy, int> { [Led] = 3 };

        var available = AvailableParts.Counted(counts);
        counts[Led] = 1;

        Assert.True(available.HasLimit);
        Assert.Equal(3, available.Left(new("led", "standard")));
        Assert.Equal(0, available.Left(new("led", "fast")));
    }

    [Fact]
    public void A_count_is_not_negative() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => AvailableParts.Counted([new(Led, -1)]));
}
