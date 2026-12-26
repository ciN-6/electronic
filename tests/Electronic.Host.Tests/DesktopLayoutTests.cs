using Electronic.Contract;
using Electronic.Host.Logic;
using Electronic.Host.Saves;

namespace Electronic.Host.Tests;

/// <summary>Where the panels of the drawers sit: part of a playthrough, saved with it.</summary>
public sealed class DesktopLayoutTests : IDisposable
{
    private readonly PlaythroughFolder _folder = new();

    public DesktopLayoutTests() => _folder.Base();

    public void Dispose() => _folder.Dispose();

    private static DesktopLayout Layout(double size = 300) => new(
        [
            new(DrawerSide.Left, [new(["shop", "gone"], "gone", 1), new([], null, 2.5)], true, size),
            new(DrawerSide.Bottom, [new(["console"], null, 1)], false, 120),
        ])
    {
        ClosedPanels = ["inventory"],
    };

    private static string Text(DesktopLayout layout) =>
        System.Text.Encoding.UTF8.GetString(SaveCodec.Write(SaveSample.Save() with { Layout = layout }));

    private static SaveStatus Status(string json) => SaveCodec.Read(SaveSample.Bytes(json)).Status;

    [Fact]
    public void A_layout_is_written_and_read_again()
    {
        var read = SaveCodec.Read(SaveCodec.Write(SaveSample.Save() with { Layout = Layout() })).Save!.Layout!;

        Assert.Equal(Text(Layout()), Text(read));
        Assert.Equal(["shop", "gone"], read.Drawers[0].Groups[0].Panels);
        Assert.Equal((DrawerSide.Left, true, 300d), (read.Drawers[0].Side, read.Drawers[0].IsOpen, read.Drawers[0].Size));
        Assert.Equal(("gone", 1d), (read.Drawers[0].Groups[0].ActivePanel, read.Drawers[0].Groups[0].Share));
        Assert.Equal(["inventory"], read.ClosedPanels);
    }

    [Fact]
    public void A_file_without_a_layout_has_none_and_writes_none()
    {
        var save = SaveSample.Save();

        Assert.Null(save.Layout);
        Assert.DoesNotContain("layout", System.Text.Encoding.UTF8.GetString(SaveCodec.Write(save)));
    }

    [Theory]
    [InlineData("\"size\": 300", "\"size\": 1201")]
    [InlineData("\"size\": 300", "\"size\": 10")]
    [InlineData("\"share\": 2.5", "\"share\": 0")]
    [InlineData("\"side\": \"left\"", "\"side\": \"middle\"")]
    [InlineData("\"side\": \"left\"", "\"side\": \"bottom\"")]
    [InlineData("\"console\"", "\"shop\"")]
    [InlineData("\"open\": true", "\"open\": true, \"extra\": 1")]
    [InlineData("\"active\": \"gone\"", "\"active\": \"console\"")]
    public void A_layout_the_host_does_not_expect_makes_the_file_unreadable(string from, string to)
    {
        var json = Text(Layout());
        Assert.Contains(from, json);

        Assert.Equal(SaveStatus.Ready, Status(json));
        Assert.Equal(SaveStatus.Unreadable, Status(json.Replace(from, to)));
    }

    [Fact]
    public void A_kept_layout_is_in_the_next_save_and_given_back_to_the_view()
    {
        var id = _folder.Create("base");
        using (var played = _folder.Open(id))
        {
            Assert.Null(played.Opened.Playthrough.Layout);
            played.Do(n => new KeepLayout(n, Layout(5000)));
            played.Leave();
        }

        Assert.Equal(DesktopLayout.MaximumSize, _folder.Read(id).Layout!.Drawers[0].Size);
        using var again = _folder.Open(id);
        Assert.Equal(["inventory"], again.Opened.Playthrough.Layout!.ClosedPanels);
        again.Leave();
        Assert.NotNull(_folder.Read(id).Layout);
    }

    [Fact]
    public void A_layout_no_file_could_give_back_is_refused()
    {
        var id = _folder.Create("base");
        using var played = _folder.Open(id);

        var refusal = played.Refusal(n => new KeepLayout(
            n, new([new(DrawerSide.Left, [], true, 300)])));

        Assert.Equal("layout.refused", refusal);
    }
}
