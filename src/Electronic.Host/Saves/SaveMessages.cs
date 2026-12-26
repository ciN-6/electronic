using Electronic.Contract;

namespace Electronic.Host.Saves;

/// <summary>Why a playthrough does not open or is not written, for the text files to say.</summary>
internal static class SaveMessages
{
    public static Message AlreadyOpen() => Refused("already-open");

    /// <param name="version">The program that wrote the file; empty if it does not say.</param>
    public static Message TooNew(string version) => Refused("too-new", MessageArgument.Raw("version", version));

    public static Message Unreadable() => Refused("unreadable");
    public static Message Gone() => Refused("gone");

    public static Message WriteRefused(string message) => Refused("write-refused", MessageArgument.Raw("message", message));
    public static Message ReadRefused(string message) => Refused("read-refused", MessageArgument.Raw("message", message));

    private static Message Refused(string why, params MessageArgument[] arguments) => new("saves." + why, arguments);
}
