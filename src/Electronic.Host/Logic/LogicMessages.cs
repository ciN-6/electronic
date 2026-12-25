using Electronic.Contract;

namespace Electronic.Host.Logic;

/// <summary>Why the logic cannot go on, for the text files to say.</summary>
internal static class LogicMessages
{
    public static Message Failed(string type, string message) =>
        new("logic.failed", MessageArgument.Raw("type", type), MessageArgument.Raw("message", message));

    public static Message ModeFailed(string mod, string type, string message) => new(
        "logic.mode-failed", MessageArgument.Raw("mod", mod), MessageArgument.Raw("type", type),
        MessageArgument.Raw("message", message));
}
