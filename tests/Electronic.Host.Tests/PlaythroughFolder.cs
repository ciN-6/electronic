using System.Text.Json;
using Electronic.Contract;
using Electronic.Host.Builds;
using Electronic.Host.Logic;
using Electronic.Host.Mods;
using Electronic.Host.Saves;
using Electronic.Tests;

namespace Electronic.Host.Tests;

/// <summary>Test mods and the saves of a player, opened as the program opens them.</summary>
internal sealed class PlaythroughFolder : IDisposable
{
    private readonly TemporaryFolder _saves = new("saves-");

    public PlaythroughFolder()
    {
        Saves = new(_saves.Path, new HandClock());
        Opener = NewProcess();
    }

    public TestMods Mods { get; } = new();

    public SaveFolder Saves { get; }

    public PlaythroughOpener Opener { get; private set; }

    /// <summary>As after a restart: no mod is loaded.</summary>
    public PlaythroughOpener NewProcess() => Opener = new(
        new ModLoaderOptions(Mods.Shipped, Mods.Player) { Program = new HostRegistration() }, Saves);

    /// <summary>
    /// The mod <c>base</c>: a board, a resistor, a cell, a lamp, a weak lamp that burns out, a switch, a dial and a wire.
    /// </summary>
    public void Base()
    {
        Mods.Mod("base");
        Part("board", """
            { "package": { "kind": "board" }, "price": 1,
              "holes": { "main": { "rows": ["a", "b"], "columns": 10, "x": 0, "y": 0, "joined": "column" } } }
            """);
        Part("resistor", Resistor(5));
        Part("cell", """
            { "package": { "kind": "module", "pins": 2 }, "price": 1, "pins": ["+", "-"],
              "supplies": { "out": { "plus": 1, "minus": 2, "volts": 5 } } }
            """);
        Part("lamp", Lamp(300));
        Part("weak-lamp", Lamp(10));
        Part("switch", """
            { "package": { "kind": "module", "pins": 2 }, "price": 1, "pins": ["1", "2"],
              "controls": { "lever": { "kind": "switch", "bounds": { "x": 0, "y": 0, "width": 10, "height": 10 } } },
              "contacts": { "c": { "pins": [1, 2], "control": "lever" } } }
            """);
        Part("dial", Dial(4));
        Part("wire", """{ "package": { "kind": "wire" }, "price": 0 }""");
    }

    public static string Resistor(int span) => $$"""
        { "package": { "kind": "two-lead", "maxSpan": {{span}} }, "price": 1, "pins": ["1", "2"],
          "resistors": { "r": { "pins": [1, 2], "ohms": 220 } } }
        """;

    public static string Lamp(int ohms, string element = "led") => $$"""
        { "package": { "kind": "module", "pins": 2 }, "price": 1, "pins": ["A", "K"],
          "oneWayElements": { "{{element}}": { "anode": 1, "cathode": 2, "thresholdVolts": 2, "ohms": {{ohms}},
                                              "maxAmperes": 0.03, "light": { "litAmperes": 0.001, "fullAmperes": 0.02 } } } }
        """;

    public static string Dial(int positions, string control = "speed") => $$"""
        { "package": { "kind": "module", "pins": 1 }, "price": 1, "pins": ["1"],
          "controls": { "{{control}}": { "kind": "selector", "positions": {{positions}},
                                       "bounds": { "x": 0, "y": 0, "width": 10, "height": 10 } } } }
        """;

    public void Part(string id, string json, string mod = "base") => Mods.Write(mod, $"parts/{id}.json", json);

    public string Create(params string[] mods)
    {
        Assert.Null(Opener.Create("Game", mods.ToHashSet(), null, out var id));
        return id!;
    }

    public PlayedPlaythrough Open(string id, params string[] accepted) =>
        new(Assert.IsType<PlaythroughOpened>(Opener.Open(id, accepted.ToHashSet())));

    public string File(string id) => Path.Combine(_saves.Path, id + ".json");

    public PlaythroughSave Read(string id) => SaveCodec.Read(System.IO.File.ReadAllBytes(File(id))).Save!;

    /// <summary>Changes the file as something else than the program would.</summary>
    public void Rewrite(string id, Func<PlaythroughSave, PlaythroughSave> change)
    {
        Assert.Null(Saves.Open(id, out var open));
        using (open)
            Assert.Null(open!.Write(change(open.Save)));
    }

    public void Dispose()
    {
        Mods.Dispose();
        _saves.Dispose();
    }
}

/// <summary>A playthrough open, its logic run by hand and saving to its file.</summary>
internal sealed class PlayedPlaythrough : IDisposable
{
    public PlayedPlaythrough(PlaythroughOpened opened)
    {
        Opened = opened;
        Logic = new(opened.Playthrough, opened.File.Write);
    }

    public PlaythroughOpened Opened { get; }

    public LogicDriver Logic { get; }

    public BuildState Build => Logic.Slice().Build;

    /// <summary>Does these commands, none of which may be refused.</summary>
    public void Do(params Func<long, Command>[] commands)
    {
        foreach (var command in commands)
            Logic.Send(command);
        Logic.RunSlice();
        Assert.All(Logic.Events(), each => Assert.IsType<CommandDone>(each));
    }

    /// <summary>Sends one command and gives the refusal it gets.</summary>
    public string Refusal(Func<long, Command> command)
    {
        Logic.Send(command);
        Logic.RunSlice();
        return Assert.Single(Logic.Events().OfType<CommandRefused>()).Reason.Key;
    }

    public void Place(string part, params PlantedPin[] pins) => Do(n => TestParts.Place(n, part, new(0, 0), pins));

    /// <summary>Saves and closes, as the player leaves.</summary>
    public void Leave()
    {
        Logic.Send(n => new Leave(n));
        Logic.RunSlice();
        Assert.Single(Logic.Events().OfType<PlaythroughLeft>());
        Dispose();
    }

    public void Dispose() => Opened.File.Dispose();
}
