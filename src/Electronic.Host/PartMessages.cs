using Electronic.Contract;

namespace Electronic.Host;

/// <summary>Why the data of a part is refused, for the text files to say.</summary>
internal static class PartMessages
{
    public static Message UnknownPackage(string kind) => Refused("unknown-package", MessageArgument.Raw("kind", kind));
    public static Message BadSpan() => Refused("bad-span");
    public static Message BadDipPins() => Refused("bad-dip-pins");
    public static Message BadWidth() => Refused("bad-width");
    public static Message BadModulePins() => Refused("bad-module-pins");

    public static Message PinCount(int expected, int given) =>
        Refused("pin-count", MessageArgument.Number("expected", expected), MessageArgument.Number("given", given));

    public static Message EmptyName() => Refused("empty-name");
    public static Message NegativePrice() => Refused("negative-price");
    public static Message NoGrade() => Refused("no-grade");
    public static Message BadGradeId(string grade) => Refused("bad-grade-id", MessageArgument.Raw("grade", grade));
    public static Message NoPrice(string grade) => Refused("no-price", MessageArgument.Raw("grade", grade));
    public static Message HolesWithoutBoard() => Refused("holes-without-board");
    public static Message NoRow() => Refused("no-row");
    public static Message BadColumns(int max) => Refused("bad-columns", MessageArgument.Number("max", max));
    public static Message BadPosition(int max) => Refused("bad-position", MessageArgument.Number("max", max));
    public static Message BadJoined() => Refused("bad-joined");
    public static Message BadGap() => Refused("bad-gap");
    public static Message DuplicateHole(string hole) => Refused("duplicate-hole", MessageArgument.Raw("hole", hole));

    public static Message BadPinKind() => Refused("bad-pin-kind");
    public static Message NoPower() => Refused("no-power");

    public static Message NoPowerPins() => Refused("no-power-pins");
    public static Message BadRange() => Refused("bad-range");
    public static Message NotPositive() => Refused("not-positive");
    public static Message NotTwoPins() => Refused("not-two-pins");
    public static Message UnknownPin(int pin) => Refused("unknown-pin", MessageArgument.Number("pin", pin));
    public static Message BadControlId(string control) => Refused("bad-control-id", MessageArgument.Raw("control", control));
    public static Message BadControlKind() => Refused("bad-control-kind");
    public static Message BadPositions(int max) => Refused("bad-positions", MessageArgument.Number("max", max));
    public static Message UnknownControl(string control) => Refused("unknown-control", MessageArgument.Raw("control", control));

    public static Message BadControlPosition(string control, int positions) => Refused(
        "bad-control-position", MessageArgument.Raw("control", control), MessageArgument.Number("last", positions - 1));

    public static Message BadOpenPositions(string control, int positions) => Refused(
        "bad-open-positions", MessageArgument.Raw("control", control), MessageArgument.Number("positions", positions));

    private static Message Refused(string why, params MessageArgument[] arguments) => new("parts." + why, arguments);
}
