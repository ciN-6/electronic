using Avalonia.Headless.XUnit;
using Electronic.Contract;
using Electronic.Host;
using Electronic.Host.Builds;
using Electronic.Host.Logic;
using Electronic.Host.Mods;
using Electronic.Host.Saves;
using Electronic.Tests;

namespace Electronic.App.Tests.PrototypeProgrammer;

/// <summary>
/// Throwaway prototype of issue 98: a board of 28 holes joined to nothing as a programmer, with the host as it is today.
/// </summary>
public sealed class ProgrammerPrototypeTests
{
    private const int Board = 1;
    private const int Power = 2;

    private static readonly WorkbenchPoint BoardAt = new(100, 1800);
    private static readonly WorkbenchPoint ProgrammerAt = new(1500, 3900);

    private static (LoadedMods Mods, Playthrough Playthrough) Load()
    {
        var mods = ModLoader.Load(new(Path.Combine(CaptureTests.ProgramFolder, "mods"), Path.Combine(AppContext.BaseDirectory, "mods"))
        {
            Program = new AppRegistration(),
            PanelsContract = typeof(Electronic.Contract.Panels.IPanel).Assembly,
        });
        var empty = new PlaythroughSave(
            "0.0.0", "Prototype", default, new("sandbox", "sandbox"), [new("proto-programmer", "Prototype programmer", "0.1.0", ModUse.Loaded)], [],
            [new(SavedWorkbench.MainId, null, 1, [], [])], new Dictionary<string, SavedState>());
        return (mods, Playthrough.Start(mods, empty).Playthrough!);
    }

    private static PartCopy Copy(string id) => new(id, PartData.StandardGradeId);

    /// <summary>The 28 pins with pin 1 in b1 of the programmer.</summary>
    private static PlantedPin[] InProgrammer(int programmer) =>
    [
        .. Enumerable.Range(1, 28).Select(pin => new PlantedPin(pin, programmer, pin <= 14 ? $"b{pin}" : $"t{29 - pin}")),
    ];

    private static WorkbenchPoint ChipAt(WorkbenchPoint programmer) => new(programmer.X, programmer.Y + 600);

    /// <summary>A logic with no view: each command is answered at once.</summary>
    private sealed class Bench
    {
        private long _number;
        private readonly HandClock _clock = new();

        public Bench()
        {
            (_, Playthrough) = Load();
            Logic = new(Playthrough, _clock);
        }

        public Playthrough Playthrough { get; }

        public SteppedLogic Logic { get; }

        public List<LogicEvent> Events { get; } = [];

        public LogicEvent Send(Func<long, Command> command)
        {
            var number = ++_number;
            Logic.Send(command(number));
            Drain();
            return Events.Single(each => each is CommandDone done && done.Number == number
                || each is CommandRefused refused && refused.Number == number);
        }

        public void Done(Func<long, Command> command)
        {
            var answer = Send(command);
            Assert.True(answer is CommandDone, $"{Logic.Sent[^1]} {(answer as CommandRefused)?.Reason.Key}");
        }

        public string Refused(Func<long, Command> command) => Assert.IsType<CommandRefused>(Send(command)).Reason.Key;

        public void Run(double seconds)
        {
            for (var i = 0; i < seconds * 10; i++)
            {
                _clock.Advance(TimeSpan.FromMilliseconds(100));
                Drain();
            }
        }

        private void Drain()
        {
            Logic.Step();
            while (Logic.TryTakeEvent(out var each))
                Events.Add(each);
        }

        public Snapshot Snapshot()
        {
            Logic.RequestSnapshot();
            Logic.Step();
            Assert.True(Logic.TryTakeSnapshot(out var snapshot));
            return snapshot;
        }

        public BuildState Build => Snapshot().Build;

        public PlacedPart Part(int id) => Build.Parts.Single(part => part.Id == id);

        public void Place(string part, WorkbenchPoint at, params PlantedPin[] pins) =>
            Done(n => new PlacePart(n, Copy(part), at, pins));

        public void Wire(PlugPoint from, PlugPoint to) => Done(n => new AddWire(n, Copy("wire"), from, to));

        public PlantedPin[] InBreadboard(string first)
        {
            var board = Playthrough.Parts.Single(part => part.Id == "breadboard");
            var start = board.FindHole(first)!;
            return
            [
                .. PinLayout.Offsets(new DipPackage(28, DipWidth.Wide)).Select((offset, i) => new PlantedPin(
                    i + 1, Board, board.Holes.Single(hole => hole.X == start.X + offset.X && hole.Y == start.Y + offset.Y).Name)),
            ];
        }

        public WorkbenchPoint At(string hole)
        {
            var found = Playthrough.Parts.Single(part => part.Id == "breadboard").FindHole(hole)!;
            return new(BoardAt.X + found.X, BoardAt.Y + found.Y);
        }
    }

    /// <summary>A supply, a resistor and an LED on a breadboard, then the programmer, then four wires.</summary>
    private static (Bench Bench, int Led, int Programmer) Lit()
    {
        var bench = new Bench();
        bench.Place("breadboard", BoardAt);
        bench.Place("power-module", new(400, 1300));
        bench.Place("resistor-220", bench.At("c35"), new(1, Board, "c35"), new(2, Board, "c40"));
        bench.Place("led-red", bench.At("d40"), new(1, Board, "d40"), new(2, Board, "d42"));
        bench.Place("proto-programmer", ProgrammerAt);
        bench.Wire(PlugPoint.AtPin(Power, 1), PlugPoint.AtHole(Board, "tp1"));
        bench.Wire(PlugPoint.AtPin(Power, 2), PlugPoint.AtHole(Board, "tn1"));
        bench.Wire(PlugPoint.AtHole(Board, "tp5"), PlugPoint.AtHole(Board, "a35"));
        bench.Wire(PlugPoint.AtHole(Board, "a42"), PlugPoint.AtHole(Board, "tn42"));
        return (bench, 4, 5);
    }

    private static double Brightness(Bench bench, int led)
    {
        bench.Run(1);
        return bench.Snapshot().Run!.Elements[led][0].Brightness;
    }

    // Question 1.
    [AvaloniaFact]
    public void A_28_pin_chip_plants_in_the_programmer_and_goes_back_to_the_breadboard()
    {
        var (bench, _, programmer) = Lit();
        bench.Place("proto-eeprom", bench.At("g10"), bench.InBreadboard("g10"));
        var chip = bench.Build.Parts[^1].Id;

        bench.Done(n => new MovePart(n, chip, ChipAt(ProgrammerAt), InProgrammer(programmer)));
        Assert.All(bench.Part(chip).Pins, pin => Assert.Equal(programmer, pin.HolderId));

        bench.Done(n => new MovePart(n, chip, bench.At("g10"), bench.InBreadboard("g10")));
        Assert.All(bench.Part(chip).Pins, pin => Assert.Equal(Board, pin.HolderId));
        Assert.Equal(chip, bench.Part(chip).Id);
    }

    [AvaloniaFact]
    public void Turned_around_it_is_refused_and_other_parts_are_accepted_in_the_programmer()
    {
        var (bench, _, programmer) = Lit();
        PlantedPin[] turned = [.. InProgrammer(programmer).Select(pin => pin with { Pin = (pin.Pin + 13) % 28 + 1 })];

        Assert.Equal(
            BuildKey("WrongPins"),
            bench.Refused(n => new PlacePart(n, Copy("proto-eeprom"), ChipAt(ProgrammerAt), turned)));
        // Nothing keeps a resistor or a wire out of its holes.
        bench.Place("resistor-220", ProgrammerAt, new(1, programmer, "t1"), new(2, programmer, "t3"));
        bench.Wire(PlugPoint.AtHole(programmer, "b1"), PlugPoint.AtHole(Board, "tn10"));
    }

    private static string BuildKey(string name) => name switch
    {
        "WrongPins" => BuildMessages.WrongPins("x").Key,
        "PartNotFree" => BuildMessages.PartNotFree("x").Key,
        _ => throw new NotSupportedException(),
    };

    // Question 2.
    [AvaloniaFact]
    public void Planted_with_the_power_on_the_chip_stays_out_of_the_circuit_without_a_message()
    {
        var (bench, led, programmer) = Lit();
        bench.Done(n => new SwitchPower(n, true));
        var alone = Brightness(bench, led);

        bench.Place("proto-eeprom", ChipAt(ProgrammerAt), InProgrammer(programmer));
        var chip = bench.Build.Parts[^1].Id;

        Assert.True(alone > 0.5);
        Assert.Equal(alone, Brightness(bench, led), 3);
        Assert.False(bench.Part(chip).IsBurntOut);
        Assert.DoesNotContain(bench.Events, each => each is PartBurntOut or PowerCut or CommandRefused);
        Assert.NotNull(bench.Snapshot().Run);
    }

    [AvaloniaFact]
    public void A_hole_of_the_programmer_takes_a_wire_or_a_pin_of_the_chip_never_both()
    {
        var (bench, _, programmer) = Lit();
        var wire = bench.Send(n => new AddWire(n, Copy("wire"), PlugPoint.AtHole(programmer, "t1"), PlugPoint.AtHole(Board, "tp10")));
        var id = Assert.IsType<CommandDone>(wire).PlacedId!.Value;

        // The wire first: the chip no longer goes in.
        Assert.Equal(
            "build.refused.hole-occupied",
            bench.Refused(n => new PlacePart(n, Copy("proto-eeprom"), ChipAt(ProgrammerAt), InProgrammer(programmer))));

        // The chip first: no wire reaches its pins through the holes.
        bench.Done(n => new RemoveItem(n, id));
        bench.Place("proto-eeprom", ChipAt(ProgrammerAt), InProgrammer(programmer));
        Assert.Equal(
            "build.refused.hole-occupied",
            bench.Refused(n => new AddWire(n, Copy("wire"), PlugPoint.AtHole(programmer, "t1"), PlugPoint.AtHole(Board, "tp10"))));
    }

    [AvaloniaTheory]
    [InlineData("tp10", null, false, false)]
    [InlineData(null, "tn10", false, false)]
    [InlineData("tp10", "tn10", true, false)]
    [InlineData("tn10", "tp10", false, true)]
    public void Wires_plugged_onto_the_pins_of_a_loose_chip_follow_it_into_the_programmer(
        string? vcc, string? ground, bool runs, bool burns)
    {
        var (bench, led, programmer) = Lit();
        bench.Place("proto-eeprom", new(3500, 4500));
        var chip = bench.Build.Parts[^1].Id;
        if (vcc is not null)
            bench.Wire(PlugPoint.AtPin(chip, 28), PlugPoint.AtHole(Board, vcc));
        if (ground is not null)
            bench.Wire(PlugPoint.AtPin(chip, 14), PlugPoint.AtHole(Board, ground));
        // A second LED on D0, behind its resistor, to see whether the chip runs.
        bench.Place("resistor-220", bench.At("c50"), new(1, Board, "c50"), new(2, Board, "c55"));
        bench.Place("led-red", bench.At("d55"), new(1, Board, "d55"), new(2, Board, "d57"));
        var witness = bench.Build.Parts[^1].Id;
        bench.Wire(PlugPoint.AtPin(chip, 11), PlugPoint.AtHole(Board, "a50"));
        bench.Wire(PlugPoint.AtHole(Board, "a57"), PlugPoint.AtHole(Board, "tn44"));

        bench.Done(n => new MovePart(n, chip, ChipAt(ProgrammerAt), InProgrammer(programmer)));
        bench.Done(n => new SwitchPower(n, true));
        bench.Run(2);

        Assert.True(Brightness(bench, led) > 0.5);
        Assert.Equal(runs, Brightness(bench, witness) > 0);
        Assert.Equal(burns, bench.Part(chip).IsChipBurnt);
        Assert.Equal(burns ? 1 : 0, bench.Events.OfType<PartBurntOut>().Count());
        Assert.DoesNotContain(bench.Events, each => each is PowerCut);
    }

    // Question 3.
    [AvaloniaFact]
    public void Todays_contract_says_nothing_of_where_the_chip_is()
    {
        var (bench, _, programmer) = Lit();
        bench.Place("proto-eeprom", bench.At("g10"), bench.InBreadboard("g10"));
        var chip = bench.Build.Parts[^1].Id;
        var onBoard = bench.Snapshot().Summary;

        bench.Done(n => new MovePart(n, chip, ChipAt(ProgrammerAt), InProgrammer(programmer)));
        var inProgrammer = bench.Snapshot().Summary;

        // Id, copy and condition alone: only the version moved.
        Assert.Equal(onBoard.Parts, inProgrammer.Parts);
        Assert.NotEqual(onBoard.Version, inProgrammer.Version);
    }

    /// <summary>
    /// Stands in for the decided query on a free package whose holes are joined to pins of the programmer: the chip pins
    /// joined to one hole by holes and wires.
    /// </summary>
    private static List<(int Part, int Pin)> Joined(BuildState build, IReadOnlyCollection<PartData> parts, int chip, PlugPoint from)
    {
        var board = parts.Single(part => part.Id == "breadboard");
        (int, string) Metal(int holder, string hole) =>
            holder == Board ? (holder, $"g{board.FindHole(hole)!.Group}") : (holder, hole);
        var seen = new HashSet<(int, string)> { Metal(from.PartId, from.Hole!) };
        bool grew;
        do
        {
            grew = false;
            foreach (var wire in build.Wires.Where(wire => wire.From.Hole is not null && wire.To.Hole is not null))
            {
                var (a, b) = (Metal(wire.From.PartId, wire.From.Hole!), Metal(wire.To.PartId, wire.To.Hole!));
                if (seen.Contains(a) != seen.Contains(b))
                    grew = seen.Add(a) | seen.Add(b);
            }
        }
        while (grew);

        return
        [
            .. build.Parts.Where(part => part.Id == chip)
                .SelectMany(part => part.Pins.Where(pin => seen.Contains(Metal(pin.HolderId, pin.Hole))).Select(pin => (part.Id, pin.Pin))),
        ];
    }

    [AvaloniaFact]
    public void Joined_pins_name_the_chip_and_its_way_round_but_a_wire_answers_the_same()
    {
        var (bench, _, programmer) = Lit();
        bench.Place("proto-eeprom", bench.At("g10"), bench.InBreadboard("g10"));
        var chip = bench.Build.Parts[^1].Id;
        var hole = PlugPoint.AtHole(programmer, "b1");

        Assert.Empty(Joined(bench.Build, bench.Playthrough.Parts, chip, hole));

        // Still on the breadboard, its pin 1 wired to the programmer's first hole: the same answer as planted there.
        bench.Wire(hole, PlugPoint.AtHole(Board, "j10"));
        Assert.Equal([(chip, 1)], Joined(bench.Build, bench.Playthrough.Parts, chip, hole));
        // Its place tells them apart.
        Assert.NotEqual(ChipAt(ProgrammerAt), bench.Part(chip).Position);

        bench.Done(n => new RemoveItem(n, bench.Build.Wires[^1].Id));
        bench.Done(n => new MovePart(n, chip, ChipAt(ProgrammerAt), InProgrammer(programmer)));
        Assert.Equal([(chip, 1)], Joined(bench.Build, bench.Playthrough.Parts, chip, hole));
        Assert.Equal(ChipAt(ProgrammerAt), bench.Part(chip).Position);
    }

    [AvaloniaFact]
    public void A_chip_can_straddle_the_programmer_and_a_breadboard_and_then_neither_can_move()
    {
        var bench = new Bench();
        var board = bench.Playthrough.Parts.Single(part => part.Id == "breadboard");
        var a10 = board.FindHole("a10")!;
        bench.Place("breadboard", BoardAt);
        // Its top row 600 mils above row a of the breadboard.
        WorkbenchPoint at = new(BoardAt.X + a10.X, BoardAt.Y + a10.Y - 600);
        bench.Place("proto-programmer", at);
        PlantedPin[] pins =
        [
            .. InProgrammer(2).Select(pin => pin.Pin <= 14
                ? new PlantedPin(pin.Pin, Board, $"a{9 + pin.Pin}")
                : pin),
        ];

        bench.Place("proto-eeprom", new(at.X, BoardAt.Y + a10.Y), pins);

        Assert.Equal("build.refused.part-straddles", bench.Refused(n => new MovePart(n, 2, new(at.X + 2000, at.Y), [])));
    }

    // Question 4.
    [AvaloniaFact]
    public void The_chip_follows_the_programmer_which_is_removed_only_once_empty()
    {
        var (bench, _, programmer) = Lit();
        bench.Place("proto-eeprom", ChipAt(ProgrammerAt), InProgrammer(programmer));
        var chip = bench.Build.Parts[^1].Id;
        var planted = bench.Part(chip).Pins;
        WorkbenchPoint elsewhere = new(3000, 4200);

        bench.Done(n => new MovePart(n, programmer, elsewhere, []));
        Assert.Equal(ChipAt(elsewhere), bench.Part(chip).Position);
        Assert.Equal(planted, bench.Part(chip).Pins);

        Assert.Equal(BuildKey("PartNotFree"), bench.Refused(n => new RemoveItem(n, programmer)));
        bench.Done(n => new RemoveItem(n, chip));
        bench.Done(n => new RemoveItem(n, programmer));

        // Placed again, both are new: an undo would have to give the old numbers back, the programmer's first.
        bench.Place("proto-programmer", elsewhere);
        var next = bench.Build.Parts[^1].Id;
        bench.Place("proto-eeprom", ChipAt(elsewhere), InProgrammer(next));
        Assert.True(next > chip);
        Assert.True(bench.Build.Parts[^1].Id > next);
    }

    // Question 5: a stand-in for kept data, held by the test under the placed part's number.
    [AvaloniaFact]
    public void The_number_of_a_chip_holds_through_a_move_but_not_through_the_Inventory()
    {
        var (bench, _, programmer) = Lit();
        bench.Place("proto-eeprom", ChipAt(ProgrammerAt), InProgrammer(programmer));
        var chip = bench.Build.Parts[^1].Id;
        var kept = new Dictionary<int, byte[]> { [chip] = [0xEA] };

        bench.Done(n => new MovePart(n, chip, bench.At("g10"), bench.InBreadboard("g10")));
        Assert.Equal([0xEA], kept[bench.Part(chip).Id]);

        bench.Done(n => new RemoveItem(n, chip));
        bench.Place("proto-eeprom", ChipAt(ProgrammerAt), InProgrammer(programmer));
        Assert.False(kept.ContainsKey(bench.Build.Parts[^1].Id));
    }

    // The player's own gestures, and the pictures.
    [AvaloniaFact]
    public void With_the_mouse_the_chip_goes_from_the_breadboard_to_the_programmer_and_back()
    {
        var (mods, playthrough) = Load();
        var ui = new Ui(playthrough, mods.Texts["en"]);
        var board = playthrough.Parts.Single(part => part.Id == "breadboard");
        PaintPoint Hole(string name)
        {
            var hole = board.FindHole(name)!;
            return new(BoardAt.X + hole.X, BoardAt.Y + hole.Y);
        }

        ui.Take("breadboard");
        ui.Click(new PaintPoint(3200, BoardAt.Y + 850));
        ui.Settle();
        ui.Take("proto-programmer");
        ui.Click(new PaintPoint(5500, 4200));
        ui.Settle();
        var programmer = ui.Build.Parts[^1];
        ui.Drag(Hole("tp5"), Hole("a35"));
        ui.Take("resistor-220");
        ui.Drag(Hole("c35"), Hole("c40"));
        ui.Take("led-red");
        ui.Drag(Hole("d40"), Hole("d42"));
        ui.Drag(Hole("a42"), Hole("tn42"));

        // Where the pointer takes a chip: the middle of its body.
        var fromPin1 = new PaintPoint(650, -300);
        ui.Take("proto-eeprom");
        ui.Click(Hole("g10") + fromPin1);
        ui.Settle();
        var chip = ui.Build.Parts[^1];
        Assert.All(chip.Pins, pin => Assert.Equal(Board, pin.HolderId));

        var slot = new PaintPoint(programmer.Position.X, programmer.Position.Y + 600);
        ui.Drag(Hole("g10") + fromPin1, slot + fromPin1);
        ui.Settle();
        var planted = ui.Build.Parts.Single(part => part.Id == chip.Id);
        Assert.Equal(InProgrammer(programmer.Id), planted.Pins);
        ui.Move(new PaintPoint(200, 5500));
        ui.Settle();
        CaptureTests.Capture(ui.Window, "programmer-with-chip.png");

        ui.Drag(slot + fromPin1, Hole("g10") + fromPin1);
        ui.Settle();
        Assert.All(ui.Build.Parts.Single(part => part.Id == chip.Id).Pins, pin => Assert.Equal(Board, pin.HolderId));
        Assert.Empty(ui.Log);
        ui.Move(new PaintPoint(200, 5500));
        ui.Settle();
        CaptureTests.Capture(ui.Window, "programmer-empty.png");
    }
}
