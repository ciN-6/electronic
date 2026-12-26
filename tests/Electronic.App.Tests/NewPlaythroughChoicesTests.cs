namespace Electronic.App.Tests;

/// <summary>What a player chooses for a new playthrough: its mods, its name and its game mode.</summary>
public sealed class NewPlaythroughChoicesTests : IDisposable
{
    private readonly MenuFolders _folders = new();

    public void Dispose() => _folders.Dispose();

    private NewPlaythroughChoices Choose(params string[] taken) =>
        new(_folders.Catalog, taken, number => $"Game {number}");

    [Fact]
    public void The_shipped_mods_that_load_are_ticked_with_what_they_depend_on()
    {
        _folders.Player("extra", "Extra");
        _folders.Player("base", "Base");
        _folders.Shipped("shipped", "Shipped", more: """, "dependencies": { "base": "1.0.0" }""");
        _folders.Shipped("broken", "Broken", more: """, "dependencies": { "gone": "1.0.0" }""");

        Assert.Equal(["base", "shipped"], Choose().Ticked.Order());
    }

    [Fact]
    public void Ticking_takes_the_dependencies_and_unticking_the_dependents()
    {
        _folders.Player("base", "Base");
        _folders.Player("more", "More", more: """, "dependencies": { "base": "1.0.0" }""");
        var choices = Choose();

        choices.Toggle("more");
        Assert.Equal(["base", "more"], choices.Ticked.Order());

        choices.Toggle("base");
        Assert.Empty(choices.Ticked);
    }

    [Fact]
    public void The_name_proposed_is_the_first_free_one_and_stands_for_an_empty_one()
    {
        var choices = Choose("Game 1", "Game 3");
        Assert.Equal(("Game 2", "Game 2"), (choices.Name, choices.FinalName));

        choices.Name = "  Mine ";
        Assert.Equal("Mine", choices.FinalName);

        choices.Name = "   ";
        Assert.Equal("Game 2", choices.FinalName);
    }

    [Fact]
    public void The_mode_is_the_one_chosen_while_its_mod_is_ticked_else_the_first()
    {
        _folders.Player("alpha", "Alpha", modes: [("sandbox", "Sandbox")]);
        _folders.Player("bravo", "Bravo", modes: [("career", "Career")]);
        var choices = Choose();
        Assert.Null(choices.Mode);

        choices.Toggle("alpha");
        choices.Toggle("bravo");
        Assert.Equal((2, "sandbox"), (choices.Modes.Count, choices.Mode));

        choices.Mode = "career";
        Assert.Equal("career", choices.Mode);

        choices.Toggle("bravo");
        Assert.Equal("sandbox", choices.Mode);
    }
}
