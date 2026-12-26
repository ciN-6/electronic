using Electronic.App;

namespace Electronic.Integration.Tests;

/// <summary>How the program starts again, to open a playthrough with other mods than those it loaded.</summary>
public sealed class RestartTests
{
    private static readonly Restart Asked = new("playthrough-3", new HashSet<string> { "lcd", "cheap-parts" });

    private static readonly string[] Rest =
        ["--data", "/home/a player/data", "--open", "playthrough-3", "--accept", "cheap-parts,lcd"];

    [Fact]
    public void Its_own_executable_is_started_with_what_to_open()
    {
        var (file, arguments) = Launch.Again("/app/Electronic.App", "/app/Electronic.App.dll", "/home/a player/data", Asked);

        Assert.Equal("/app/Electronic.App", file);
        Assert.Equal(Rest, arguments);
    }

    [Theory]
    [InlineData("/usr/share/dotnet/dotnet")]
    [InlineData("dotnet.exe")]
    public void Started_by_dotnet_it_is_given_the_assembly_again(string process)
    {
        var (file, arguments) = Launch.Again(process, "/app/Electronic.App.dll", "/home/a player/data", Asked);

        Assert.Equal(process, file);
        Assert.Equal(["/app/Electronic.App.dll", .. Rest], arguments);
    }

    [Fact]
    public void What_it_is_started_again_with_it_reads()
    {
        var launch = Launch.Parse(Launch.Again("app", "app.dll", "data", Asked).Arguments)!;

        Assert.Equal(("data", "playthrough-3", false), (launch.Data, launch.Open, launch.ReportOnly));
        Assert.Equal(Asked.Accepted.Order(), launch.Accepted.Order());
    }

    [Theory]
    [InlineData("--data")]
    [InlineData("--accept", "a")]
    [InlineData("--open", "a", "--open", "b")]
    [InlineData("extra")]
    public void Another_line_is_refused(params string[] args) => Assert.Null(Launch.Parse(args));
}
