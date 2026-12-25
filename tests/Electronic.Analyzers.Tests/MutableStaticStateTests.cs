namespace Electronic.Analyzers.Tests;

/// <summary>
/// Static state is shared by every workbench and outlives a run, so the same seed would not give
/// the same run: a static field must be constant, or read-only and of a type that cannot change.
/// </summary>
public sealed class MutableStaticStateTests
{
    [Theory]
    [InlineData("private static int _count;")]
    [InlineData("internal static string Name = \"a\";")]
    [InlineData("internal static int Count { get; set; }")]
    [InlineData("internal static event System.Action? Changed;")]
    [InlineData("private static readonly int[] Opcodes = [1, 2];")]
    [InlineData("private static readonly System.Collections.Generic.List<int> Items = [];")]
    [InlineData("private static readonly System.Collections.Generic.Dictionary<int, int> Table = [];")]
    [InlineData("private static readonly System.Collections.Generic.HashSet<int> Seen = [];")]
    [InlineData("private static readonly System.Collections.Generic.Queue<int> Waiting = new();")]
    [InlineData("private static readonly System.Text.StringBuilder Text = new();")]
    [InlineData("private static readonly System.Collections.Generic.IList<int> Items = [];")]
    [InlineData("internal static System.Collections.Generic.List<int> Items { get; } = [];")]
    [InlineData("private static readonly System.Collections.Immutable.ImmutableArray<int[]> Rows = [];")]
    [InlineData("private static readonly Counter Shared = new();")]
    [InlineData("private static readonly Electronic.Contract.Chips.SeededRandom Random = new(1);")]
    public void Mutable_static_state_is_an_error_on_its_line(string member)
    {
        var reported = Analysis.Run(WithCounter(member));

        var diagnostic = Assert.Single(reported);
        Assert.Equal(DeterminismAnalyzer.MutableStaticStateId, diagnostic.Id);
        Assert.Equal(3, diagnostic.Line);
    }

    [Theory]
    [InlineData("private const int Size = 4;")]
    [InlineData("private static readonly int Size = 4;")]
    [InlineData("private static readonly string Name = \"a\";")]
    [InlineData("private static readonly System.DayOfWeek Day = System.DayOfWeek.Monday;")]
    [InlineData("private static readonly System.Func<int, int> Twice = value => value * 2;")]
    [InlineData("private static readonly System.Collections.Immutable.ImmutableArray<byte> Opcodes = [1, 2];")]
    [InlineData("private static readonly System.Collections.Immutable.ImmutableDictionary<int, string> Names = System.Collections.Immutable.ImmutableDictionary<int, string>.Empty;")]
    [InlineData("private static readonly System.Collections.Frozen.FrozenDictionary<int, string> Names = System.Collections.Frozen.FrozenDictionary<int, string>.Empty;")]
    [InlineData("private static readonly System.Collections.Frozen.FrozenSet<int> Seen = System.Collections.Frozen.FrozenSet<int>.Empty;")]
    [InlineData("private static readonly System.Collections.Generic.IReadOnlyList<int> Items = [];")]
    [InlineData("private static readonly Point Origin = new(0, 0);")]
    [InlineData("internal static System.ReadOnlySpan<byte> Table => [1, 2];")]
    [InlineData("internal static int Size { get; } = 4;")]
    [InlineData("private readonly System.Collections.Generic.List<int> _items = [];")]
    [InlineData("private int _count;")]
    public void Constant_or_immutable_static_state_passes(string member)
    {
        Assert.Empty(Analysis.Run(WithCounter(member)));
    }

    [Fact]
    public void The_message_says_where_to_keep_the_state()
    {
        var diagnostic = Assert.Single(Analysis.Run(WithCounter("private static int _count;")));

        Assert.Equal("'Snippet._count' is mutable static state, shared by every workbench and every run: keep it in an instance, or make it an immutable table (ImmutableArray, FrozenDictionary)", diagnostic.Message);
    }

    /// <summary>
    /// <paramref name="member"/> on line 3, beside a mutable class <c>Counter</c> and an immutable
    /// struct <c>Point</c> declared in the snippet.
    /// </summary>
    private static string WithCounter(string member) =>
        $$"""
        internal sealed partial class Snippet
        {
            {{member}}
        }

        internal sealed class Counter
        {
            public int Value;
        }

        internal readonly record struct Point(int X, int Y);
        """;
}
