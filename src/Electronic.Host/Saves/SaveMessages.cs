using Electronic.Contract;

namespace Electronic.Host.Saves;

/// <summary>Why a playthrough is not made, does not open or is not written, for the text files to say.</summary>
internal static class SaveMessages
{
    public static Message AlreadyOpen() => Refused("already-open");

    /// <param name="version">The program that wrote the file; empty if it does not say.</param>
    public static Message TooNew(string version) => Refused("too-new", MessageArgument.Raw("version", version));

    public static Message Unreadable() => Refused("unreadable");
    public static Message Gone() => Refused("gone");

    public static Message WriteRefused(string message) => Refused("write-refused", MessageArgument.Raw("message", message));
    public static Message ReadRefused(string message) => Refused("read-refused", MessageArgument.Raw("message", message));

    public static Message ModRefused(string mod, Message reason) =>
        Refused("mod-refused", MessageArgument.Raw("mod", mod), MessageArgument.Nested("reason", reason));

    public static Message ModNotInstalled() => Refused("mod-not-installed");
    public static Message NoSuchMode(string mode) => Refused("no-such-mode", MessageArgument.Raw("mode", mode));
    public static Message ModeMissing(string mod) => Refused("mode-missing", MessageArgument.Raw("mod", mod));
    /// <summary>The mod of the mode is installed, and will not load.</summary>
    public static Message ModeOut(string mod, Message reason) =>
        Refused("mode-out", MessageArgument.Raw("mod", mod), MessageArgument.Nested("reason", reason));

    public static Message ModeOtherMod(string mod) => Refused("mode-other-mod", MessageArgument.Raw("mod", mod));

    public static Message ModeNotMade(string mod, string type, string message) => Refused(
        "mode-not-made", MessageArgument.Raw("mod", mod), MessageArgument.Raw("type", type),
        MessageArgument.Raw("message", message));

    /// <param name="state">The version of the mod that wrote what it keeps.</param>
    public static Message StateTooNew(string state, string installed) => Refused(
        "state-too-new", MessageArgument.Raw("version", state), MessageArgument.Raw("installed", installed));

    public static Message StateUnread(string type, string message) =>
        Refused("state-unread", MessageArgument.Raw("type", type), MessageArgument.Raw("message", message));

    public static Message CommandTaken(string first, string second, string type) =>
        Claimed("command-taken", first, second, type);

    public static Message StateTypeTaken(string first, string second, string type) =>
        Claimed("state-type-taken", first, second, type);

    private static Message Claimed(string why, string first, string second, string type) => Refused(
        why, MessageArgument.Raw("first", first), MessageArgument.Raw("second", second), MessageArgument.Raw("type", type));

    private static Message Refused(string why, params MessageArgument[] arguments) => new("saves." + why, arguments);
}
