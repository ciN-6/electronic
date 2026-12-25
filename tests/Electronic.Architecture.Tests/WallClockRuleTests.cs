namespace Electronic.Architecture.Tests;

public sealed class WallClockRuleTests : IDisposable
{
    private readonly FaultyRepository _repository = new();

    public void Dispose() => _repository.Dispose();

    [Fact]
    public void No_test_waits_on_the_wall_clock()
    {
        Repository.AssertNoFault(WallClockRule.Faults(Repository.Root));
    }

    [Fact]
    public void Each_allowed_path_exists_and_says_why()
    {
        Assert.All(WallClockRule.Allowed, allowed =>
        {
            var path = Path.Combine(Repository.Root, allowed.Path);
            Assert.True(allowed.Path.EndsWith('/') ? Directory.Exists(path) : File.Exists(path), allowed.Path);
            Assert.NotEmpty(allowed.Reason);
        });
    }

    [Theory]
    [InlineData("Thread.Sleep(100);")]
    [InlineData("await Task.Delay(100);")]
    [InlineData("var now = DateTime.Now;")]
    [InlineData("var now = DateTime.UtcNow;")]
    [InlineData("var now = DateTime.Today;")]
    [InlineData("var now = DateTimeOffset.Now;")]
    [InlineData("var now = DateTimeOffset.UtcNow;")]
    [InlineData("var watch = Stopwatch.StartNew();")]
    [InlineData("var ticks = Environment.TickCount64;")]
    [InlineData("var time = TimeProvider.System;")]
    public void A_wait_on_the_wall_clock_is_a_fault(string line)
    {
        _repository.Write("tests/Some.Tests/SomeTests.cs", $"var a = 1;\n        {line}\n");

        Assert.Equal(
            ["tests/Some.Tests/SomeTests.cs:2: a test does not wait on the wall clock: advance simulated time or step the logic."],
            Faults());
    }

    [Fact]
    public void The_tests_of_the_analyzer_may_name_the_banned_members()
    {
        _repository.Write("tests/Electronic.Analyzers.Tests/SymbolListTests.cs", "Thread.Sleep(1);");
        _repository.Write("tests/Electronic.Analyzers.Tests.Other/SomeTests.cs", "Thread.Sleep(1);");

        Assert.StartsWith("tests/Electronic.Analyzers.Tests.Other/", Assert.Single(Faults()));
    }

    [Fact]
    public void The_files_of_the_rule_build_outputs_and_the_program_are_not_read()
    {
        foreach (var (path, _) in WallClockRule.Allowed)
            _repository.Write(path.EndsWith('/') ? path + "SomeTests.cs" : path, "Thread.Sleep(1);");
        _repository.Write("tests/Some.Tests/obj/Generated.cs", "Thread.Sleep(1);");
        _repository.Write("src/Electronic.Host/LogicThread.cs", "Thread.Sleep(1);");

        Assert.Empty(Faults());
    }

    private IReadOnlyList<string> Faults() => WallClockRule.Faults(_repository.Root);
}
