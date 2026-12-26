using Electronic.App.Drawers;
using Electronic.Contract;
using Electronic.Host.Saves;

namespace Electronic.App.Tests;

/// <summary>Where the panels sit in the four drawers, with no window.</summary>
/// <remarks>Brought over from DrawersViewModelTests.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class DrawersModelTests
{
    private static DrawersModel Make(DesktopLayout? layout = null)
    {
        var model = new DrawersModel(
            [("shop", DrawerSide.Left), ("inventory", DrawerSide.Left), ("tech", DrawerSide.Right)], layout);
        foreach (var id in new[] { "shop", "inventory", "tech" })
            model.SetAvailable(id, true);
        return model;
    }

    private static TabGroup Left(DrawersModel model) => model[DrawerSide.Left].Groups[0];

    [Fact]
    public void Each_panel_starts_in_its_default_drawer_with_the_first_shown()
    {
        var model = Make();

        Assert.Equal(["shop", "inventory"], model.Tabs(Left(model)));
        Assert.Equal("shop", model.Active(Left(model)));
        Assert.Equal(["tech"], model.Tabs(model[DrawerSide.Right].Groups[0]));
        Assert.False(model[DrawerSide.Top].IsOpen);
    }

    [Fact]
    public void A_panel_not_available_has_no_tab_and_keeps_its_place()
    {
        var model = Make();

        model.SetAvailable("shop", false);

        Assert.Equal(["inventory"], model.Tabs(Left(model)));
        Assert.Equal(["shop", "inventory"], model.ToLayout().Drawers[0].Groups[0].Panels);

        model.SetAvailable("shop", true);

        Assert.Equal(["shop", "inventory"], model.Tabs(Left(model)));
    }

    [Fact]
    public void A_click_on_the_tab_shown_folds_its_drawer_and_another_opens_it()
    {
        var model = Make();

        model.Click("shop");
        Assert.False(model[DrawerSide.Left].IsOpen);

        model.Click("inventory");
        Assert.True(model[DrawerSide.Left].IsOpen);
        Assert.Equal("inventory", model.Active(Left(model)));
    }

    [Fact]
    public void A_closed_panel_stays_closed_until_reopened()
    {
        var model = Make();
        model.Close("shop");

        var again = Make(model.ToLayout());

        Assert.False(again.HasTab("shop"));
        again.Open("shop");
        Assert.Equal("shop", again.Active(Left(again)));
    }

    [Fact]
    public void An_id_nobody_brings_keeps_its_place_through_the_layout()
    {
        var model = Make(new(
        [
            new(DrawerSide.Bottom, [new(["gone"], "gone", 1), new(["tech"], "tech", 3)], true, 300),
        ]) { ClosedPanels = ["gone-too"] });

        var layout = model.ToLayout();

        var bottom = layout.Drawers.Single(drawer => drawer.Side == DrawerSide.Bottom);
        Assert.Equal([["gone"], ["tech"]], bottom.Groups.Select(group => group.Panels));
        Assert.Equal(["gone-too"], layout.ClosedPanels);
        Assert.Equal(["tech"], model.Visible(model[DrawerSide.Bottom]).SelectMany(model.Tabs));
    }

    [Fact]
    public void A_split_gives_the_new_group_an_equal_share_and_an_emptied_group_goes()
    {
        var model = Make();

        model.Split("tech", DrawerSide.Left, DrawerEnd.Start);

        Assert.Equal([["tech"], ["shop", "inventory"]], model[DrawerSide.Left].Groups.Select(model.Tabs));
        Assert.Equal([0.5, 0.5], model[DrawerSide.Left].Groups.Select(group => group.Share));

        model.Move("tech", DrawerSide.Right);

        // Its first group, now.
        Assert.Single(model[DrawerSide.Left].Groups);
        Assert.Equal(1, Left(model).Share);
    }

    [Fact]
    public void A_split_that_would_leave_a_group_too_short_is_not_offered()
    {
        var model = Make();

        Assert.True(model.CanSplit("tech", DrawerSide.Left, DrawerEnd.End, 2 * DesktopLayout.MinimumSize));
        Assert.False(model.CanSplit("tech", DrawerSide.Left, DrawerEnd.End, 2 * DesktopLayout.MinimumSize - 1));
        // The only tab of the only group: nothing would change.
        Assert.False(model.CanSplit("tech", DrawerSide.Right, DrawerEnd.End, 1000));
    }

    [Fact]
    public void Sizes_are_kept_between_the_bounds_of_the_save()
    {
        var model = Make();

        model.Resize(DrawerSide.Left, 5);
        model.Resize(DrawerSide.Right, 5000);

        Assert.Equal(DesktopLayout.MinimumSize, model[DrawerSide.Left].Size);
        Assert.Equal(DesktopLayout.MaximumSize, model[DrawerSide.Right].Size);
    }
}
