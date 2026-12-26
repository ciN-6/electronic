using Electronic.Contract;

namespace Electronic.Host.Builds;

/// <summary>
/// Why the host refuses a command, and why something of a part burnt out, for the text files to say. A game mode's refusals
/// are its own.
/// </summary>
public static class BuildMessages
{
    public static Message NoSuchItem(int id) => Refused("no-such-item", MessageArgument.Number("id", id));
    public static Message UnknownPart(string part) => Refused("unknown-part", MessageArgument.Raw("part", part));

    public static Message UnknownGrade(string partKey, string grade) =>
        Refused("unknown-grade", Part(partKey), MessageArgument.Raw("grade", grade));

    public static Message NotPlaced(string partKey) => Refused("not-placed", Part(partKey));
    public static Message NotAWire(string partKey) => Refused("not-a-wire", Part(partKey));
    public static Message WrongPins(string partKey) => Refused("wrong-pins", Part(partKey));
    public static Message NoSuchHole(string hole) => Refused("no-such-hole", MessageArgument.Raw("hole", hole));
    public static Message HoleOccupied(string hole) => Refused("hole-occupied", MessageArgument.Raw("hole", hole));
    public static Message SameMetal(string partKey) => Refused("same-metal", Part(partKey));

    public static Message LeadsTooFar(string partKey, int span) =>
        Refused("leads-too-far", Part(partKey), MessageArgument.Number("span", span));

    public static Message NoSuchPin(int pin) => Refused("no-such-pin", MessageArgument.Number("pin", pin));
    public static Message WireEndsTogether() => Refused("wire-ends-together");
    public static Message PartNotFree(string partKey) => Refused("part-not-free", Part(partKey));
    public static Message PartStraddles(string partKey) => Refused("part-straddles", Part(partKey));

    public static Message NoSuchControl(string partKey, int control) =>
        Refused("no-such-control", Part(partKey), MessageArgument.Number("control", control));

    public static Message ClosedPosition(string partKey, int value) =>
        Refused("closed-position", Part(partKey), MessageArgument.Number("value", value));

    public static Message GhostParts() => Refused("ghost-parts");

    public static Message ElementBurnt(string partKey) => Burnt("element", partKey);
    public static Message ChipBurnt(string partKey) => Burnt("chip", partKey);
    public static Message SupplyBurnt(string partKey) => Burnt("supply", partKey);

    private static Message Burnt(string why, string partKey) => new("build.burnt." + why, Part(partKey));

    private static MessageArgument Part(string key) => MessageArgument.Key("part", key);

    private static Message Refused(string why, params MessageArgument[] arguments) => new("build.refused." + why, arguments);
}
