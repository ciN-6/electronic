namespace Electronic.Allocation.Tests;

public sealed class RuntimeSettingsTests
{
    /// <summary>
    /// The zero-allocation guard needs every method fully optimised from its first call, or its result depends on when the
    /// background tier-up finishes (from V1).
    /// </summary>
    [Fact]
    public void Tiered_compilation_is_off_in_the_guard_process()
    {
        var setting = AppContext.GetData("System.Runtime.TieredCompilation");

        Assert.Equal("false", setting?.ToString(), ignoreCase: true);
    }
}
