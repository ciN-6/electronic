using Electronic.Contract;
using Electronic.Host.Logic;
using Electronic.Simulation;

namespace Electronic.Host.Builds;

/// <summary>
/// What is placed on one workbench, and the only way it changes: <see cref="Apply"/>, where undo steps will be noted.
/// The host checks everything first, then asks the game mode once, then applies (ADR-0026).
/// </summary>
/// <remarks>Brought over from Build.cs and LogicLoop.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class Workbench
{
    private readonly Dictionary<string, PartData> _parts;
    private readonly IGameMode _mode;
    private readonly PlaythroughHub _hub;

    // Parts and wires share the numbers, and none is given twice: an undo will give one back its own.
    private int _lastId;

    public Workbench(Playthrough playthrough)
    {
        _parts = playthrough.Parts.ToDictionary(part => part.Id, StringComparer.Ordinal);
        _mode = playthrough.Mode;
        _hub = playthrough.Hub;
        State = playthrough.Build;
        _hub.Build = BuildSummaries.Of(State);
        _lastId = playthrough.NextId - 1;
    }

    /// <summary>The same instance while nothing changed.</summary>
    public BuildState State { get; private set; }

    /// <summary>Above every id given.</summary>
    public int NextId => _lastId + 1;

    public bool HasGhosts => State.HasGhosts;

    /// <summary>What the mode had left after the last change; null until first asked.</summary>
    public AvailableParts? Available { get; private set; }

    // Without Ask, whose lambda would be made anew at each asking: a slice that raised something asks.
    public void AskAvailable()
    {
        try
        {
            Available = _mode.Available;
        }
        catch (Exception error)
        {
            throw new GameModeFailure(error);
        }
    }

    /// <summary>
    /// Applies a command, whole or not at all. A game mode that throws lets a <see cref="GameModeFailure"/> out, and the
    /// build stays as it was.
    /// </summary>
    public LogicEvent Apply(Command command)
    {
        var change = command switch
        {
            PlacePart place => Place(place),
            AddWire wire => Add(wire),
            RemoveItem remove => Remove(remove.Id),
            MovePart move => Move(move),
            SetControl set => Set(set),
            _ => throw new NotSupportedException($"No command {command.GetType().Name}."),
        };
        if (change.Refusal is { } refusal)
            return new CommandRefused(command.Number, refusal);
        if (change.Parts is null)
            return new CommandDone(command.Number, null);

        // Operating a control is no change of the build: the mode is neither asked nor told (ADR-0026).
        if (command is SetControl)
        {
            // Nor is the summary of the build made again.
            State = new(State.Version + 1, change.Parts, State.Wires);
            return new CommandDone(command.Number, null);
        }

        if (change.Exchange is { } exchange && Ask(() => _mode.Exchange(exchange)) is { } denied && exchange.Taken.Count > 0)
            return new CommandRefused(command.Number, denied);

        var (before, summary) = (State, _hub.Build);
        Commit(change.Parts, change.Wires!);
        // The mode watches the new circuit anew.
        _hub.Watches.DropAll();
        try
        {
            Ask(() => _hub.Watches.During(WatchTiming.OnceLoaded, () =>
            {
                _mode.BuildChanged();
                return true;
            }));
            Available = Ask(() => _mode.Available);
        }
        catch
        {
            (State, _hub.Build) = (before, summary);
            throw;
        }

        if (change.PlacedId is { } id)
            _lastId = id;
        return new CommandDone(command.Number, change.PlacedId);
    }

    public void PowerChanged(bool on)
    {
        Ask(() => _hub.Watches.During(on ? WatchTiming.OnceLoaded : WatchTiming.Refused, () =>
        {
            _mode.PowerChanged(on);
            return true;
        }));
        AskAvailable();
    }

    /// <summary>Keeps that something of a part burnt out. No mode is told.</summary>
    /// <param name="rank">Of the one-way element or the supply.</param>
    public void Burn(int id, SimulationReportKind kind, int rank)
    {
        if (Find(id) is not { } part)
            return;

        // The engine reports each once.
        var burnt = kind switch
        {
            SimulationReportKind.ElementBurnOut => part with { BurntElements = [.. part.BurntElements.Append(rank).Order()] },
            SimulationReportKind.SupplyBurnOut => part with { BurntSupplies = [.. part.BurntSupplies.Append(rank).Order()] },
            SimulationReportKind.ChipBurnOut => part with { IsChipBurnt = true },
            _ => throw new NotSupportedException($"No burn-out {kind}."),
        };
        Commit([.. State.Parts.Select(each => each == part ? burnt : each)], State.Wires);
    }

    private void Commit(IReadOnlyList<PlacedPart> parts, IReadOnlyList<PlacedWire> wires)
    {
        State = new(State.Version + 1, parts, wires);
        _hub.Build = BuildSummaries.Of(State);
    }

    // So that what a game mode throws is told apart from a fault of the host.
    private static T Ask<T>(Func<T> mode)
    {
        try
        {
            return mode();
        }
        catch (Exception error)
        {
            throw new GameModeFailure(error);
        }
    }

    /// <summary>What a command comes to: a refusal, nothing to do, or the parts and wires after it.</summary>
    private readonly record struct Change(
        Message? Refusal = null,
        IReadOnlyList<PlacedPart>? Parts = null,
        IReadOnlyList<PlacedWire>? Wires = null,
        CopyExchange? Exchange = null,
        int? PlacedId = null)
    {
        public static implicit operator Change(Message refusal) => new(refusal);
    }

    private Change Place(PlacePart command)
    {
        if (CheckCopy(command.Copy, out var data) is { } refusal)
            return refusal;
        if (data.Package is WirePackage)
            return BuildMessages.NotPlaced(data.NameKey);

        PlantedPin[] pins = [.. command.Pins.OrderBy(pin => pin.Pin)];
        if (CheckPins(data, command.Position, pins, movedId: null) is { } wrong)
            return wrong;

        var id = _lastId + 1;
        var placed = new PlacedPart(id, data.Id, command.Copy.Grade, command.Position, [.. pins])
        {
            Controls = new int[data.Controls.Count],
        };
        return new(Parts: [.. State.Parts, placed], Wires: State.Wires, Exchange: new([command.Copy], []), PlacedId: id);
    }

    private Change Add(AddWire command)
    {
        if (CheckCopy(command.Copy, out var data) is { } refusal)
            return refusal;
        if (data.Package is not WirePackage)
            return BuildMessages.NotAWire(data.NameKey);

        var (from, to) = (Plug(command.From), Plug(command.To));
        if (from == to)
            return BuildMessages.WireEndsTogether();
        if ((CheckPlug(from) ?? CheckPlug(to)) is { } wrong)
            return wrong;

        var id = _lastId + 1;
        var wire = new PlacedWire(id, data.Id, command.Copy.Grade, from, to);
        return new(Parts: State.Parts, Wires: [.. State.Wires, wire], Exchange: new([command.Copy], []), PlacedId: id);

        // A hole has no pin number: two plugs in one hole must compare equal.
        static PlugPoint Plug(PlugPoint plug) => plug.Hole is null ? plug : plug with { Pin = 0 };
    }

    private Change Remove(int id)
    {
        if (State.Wires.FirstOrDefault(wire => wire.Id == id) is { } wire)
            return new(Parts: State.Parts, Wires: [.. State.Wires.Where(each => each != wire)], Exchange: GiveBack(wire.PartId, wire.Grade, CopyCondition.Intact));

        if (Find(id) is not { } part)
            return BuildMessages.NoSuchItem(id);
        // Only a part nothing hangs on: no pin in its holes, no wire in its holes or on its pins.
        if (State.Parts.Any(other => other.Pins.Any(pin => pin.HolderId == id))
            || State.Wires.Any(each => each.From.PartId == id || each.To.PartId == id))
            return BuildMessages.PartNotFree(_parts.Of(part).NameKey);

        var condition = part.IsBurntOut ? CopyCondition.BurntOut : CopyCondition.Intact;
        return new(Parts: [.. State.Parts.Where(each => each != part)], Wires: State.Wires, Exchange: GiveBack(part.PartId, part.Grade, condition));

        static CopyExchange GiveBack(string partId, string grade, CopyCondition condition) =>
            new([], [new(new(partId, grade), condition)]);
    }

    private Change Set(SetControl command)
    {
        if (Find(command.Id) is not { } part)
            return BuildMessages.NoSuchItem(command.Id);

        var data = _parts.Of(part);
        if (command.Control < 0 || command.Control >= data.Controls.Count)
            return BuildMessages.NoSuchControl(data.NameKey, command.Control);
        if (command.Value < 0 || command.Value >= data.OpenPositions(command.Control, part.Grade))
            return BuildMessages.ClosedPosition(data.NameKey, command.Value);
        if (part.Controls[command.Control] == command.Value)
            return default;

        int[] controls = [.. part.Controls];
        controls[command.Control] = command.Value;
        return new(Parts: [.. State.Parts.Select(each => each == part ? part with { Controls = controls } : each)]);
    }

    /// <summary>
    /// A part with holes carries the parts planted in it alone; a part with two leads held by it and by another one
    /// stretches, any other held so refuses the move. Wires keep their plugs, so they follow.
    /// </summary>
    private Change Move(MovePart command)
    {
        if (Find(command.Id) is not { } part)
            return BuildMessages.NoSuchItem(command.Id);

        var data = _parts.Of(part);
        PlantedPin[] pins = [.. command.Pins.OrderBy(pin => pin.Pin)];
        if (CheckPins(data, command.Position, pins, movedId: part.Id) is { } wrong)
            return wrong;
        if (command.Position == part.Position && pins.SequenceEqual(part.Pins))
            return default;

        var (dx, dy) = (command.Position.X - part.Position.X, command.Position.Y - part.Position.Y);
        var carried = Moves.Carried(State.Parts, part.Id, each => each, each => _parts.Of(each).Package)
            .ToDictionary(each => each.Part.Id, each => each.Hold);
        var parts = new List<PlacedPart>(State.Parts.Count);
        foreach (var other in State.Parts)
        {
            if (other == part)
            {
                parts.Add(part with { Position = command.Position, Pins = [.. pins] });
                continue;
            }

            if (!carried.TryGetValue(other.Id, out var hold))
            {
                parts.Add(other);
                continue;
            }
            if (hold == Hold.Whole)
            {
                parts.Add(other with { Position = new(other.Position.X + dx, other.Position.Y + dy) });
                continue;
            }

            var otherData = _parts.Of(other);
            if (hold == Hold.Straddling)
                return BuildMessages.PartStraddles(otherData.NameKey);

            var leads = (TwoLeadPackage)otherData.Package;
            var ends = other.Pins.Select(pin =>
            {
                var at = At(pin);
                return pin.HolderId == part.Id ? new(at.X + dx, at.Y + dy) : at;
            }).ToList();
            if (!Reaches(leads, ends[0], ends[1]))
                return BuildMessages.LeadsTooFar(otherData.NameKey, leads.MaxSpan!.Value);

            // It lies where its first lead is.
            parts.Add(other with { Position = ends[0] });
        }

        return new(Parts: [.. parts], Wires: State.Wires);
    }

    private PlacedPart? Find(int id) => State.Parts.FirstOrDefault(part => part.Id == id);

    private Message? CheckCopy(PartCopy copy, out PartData data)
    {
        if (!_parts.TryGetValue(copy.PartId, out data!))
            return BuildMessages.UnknownPart(copy.PartId);

        return data.FindGrade(copy.Grade) is null ? BuildMessages.UnknownGrade(data.NameKey, copy.Grade) : null;
    }

    /// <summary>
    /// A board takes no pin; two leads go in two holes; a DIP or a module has all its pins in the holes its package puts
    /// them over, each on its own piece of metal, or lies loose.
    /// </summary>
    /// <param name="pins">In the order of the pins.</param>
    /// <param name="movedId">The part moved, whose own holes count as free.</param>
    private Message? CheckPins(PartData data, WorkbenchPoint position, PlantedPin[] pins, int? movedId)
    {
        var complete = data.Package is TwoLeadPackage
            ? pins.Length == 2
            : pins.Length == 0 || pins.Length == data.Package.PinCount;
        // Sorted, so a pin given twice or unknown shows as a gap in the numbers.
        if (!complete || pins.Where((pin, i) => pin.Pin != i + 1).Any())
            return BuildMessages.WrongPins(data.NameKey);

        var holes = new HashSet<(int, string)>();
        foreach (var pin in pins)
        {
            if (pin.HolderId == movedId || !holes.Add((pin.HolderId, pin.Hole)))
                return BuildMessages.HoleOccupied(pin.Hole);
            if (CheckFreeHole(pin.HolderId, pin.Hole, movedId) is { } wrong)
                return wrong;
        }

        switch (data.Package)
        {
            case TwoLeadPackage leads when !Reaches(leads, At(pins[0]), At(pins[1])):
                return BuildMessages.LeadsTooFar(data.NameKey, leads.MaxSpan!.Value);
            case DipPackage or ModulePackage:
                var offsets = PinLayout.Offsets(data.Package);
                var metal = new HashSet<(int, int)>();
                foreach (var pin in pins)
                {
                    var (at, offset) = (At(pin), offsets[pin.Pin - 1]);
                    if (at.X != position.X + offset.X || at.Y != position.Y + offset.Y)
                        return BuildMessages.WrongPins(data.NameKey);
                    if (!metal.Add((pin.HolderId, _parts.Of(Find(pin.HolderId)!).FindHole(pin.Hole)!.Group)))
                        return BuildMessages.SameMetal(data.NameKey);
                }

                break;
        }

        return null;
    }

    private Message? CheckPlug(PlugPoint plug)
    {
        if (plug.Hole is not null)
            return CheckFreeHole(plug.PartId, plug.Hole, movedId: null);
        if (Find(plug.PartId) is not { } part)
            return BuildMessages.NoSuchItem(plug.PartId);

        // A pin takes as many wires as the player likes.
        return plug.Pin < 1 || plug.Pin > _parts.Of(part).Pins.Count ? BuildMessages.NoSuchPin(plug.Pin) : null;
    }

    private Message? CheckFreeHole(int holderId, string hole, int? movedId)
    {
        if (Find(holderId) is not { } holder)
            return BuildMessages.NoSuchItem(holderId);
        if (_parts.Of(holder).FindHole(hole) is null)
            return BuildMessages.NoSuchHole(hole);

        var taken = State.Parts.Any(part => part.Id != movedId && part.Pins.Any(pin => pin.HolderId == holderId && pin.Hole == hole))
            || State.Wires.Any(wire => Plugged(wire.From) || Plugged(wire.To));
        return taken ? BuildMessages.HoleOccupied(hole) : null;

        bool Plugged(PlugPoint plug) => plug.PartId == holderId && plug.Hole == hole;
    }

    /// <summary>Where a planted pin is: its hole.</summary>
    private WorkbenchPoint At(PlantedPin pin)
    {
        var holder = Find(pin.HolderId)!;
        var hole = _parts.Of(holder).FindHole(pin.Hole)!;
        return new(holder.Position.X + hole.X, holder.Position.Y + hole.Y);
    }

    private static bool Reaches(TwoLeadPackage leads, WorkbenchPoint first, WorkbenchPoint second) =>
        Moves.LeadsReach(leads, (double)first.X - second.X, (double)first.Y - second.Y);
}

/// <summary>A game mode threw.</summary>
internal sealed class GameModeFailure(Exception error) : Exception(error.Message, error);
