using Electronic.Contract;

namespace Electronic.Host.Logic;

/// <summary>Why the logic cannot go on, or the power was cut, for the text files to say.</summary>
internal static class LogicMessages
{
    public static Message Failed(string type, string message) =>
        new("logic.failed", MessageArgument.Raw("type", type), MessageArgument.Raw("message", message));

    public static Message ModeFailed(string mod, string type, string message) => new(
        "logic.mode-failed", MessageArgument.Raw("mod", mod), MessageArgument.Raw("type", type),
        MessageArgument.Raw("message", message));

    public static Message StateFailed(string mod, string type, string message) => new(
        "logic.state-failed", MessageArgument.Raw("mod", mod), MessageArgument.Raw("type", type),
        MessageArgument.Raw("message", message));

    public static Message HandlerFailed(string mod, string type, string message) => new(
        "logic.handler-failed", MessageArgument.Raw("mod", mod), MessageArgument.Raw("type", type),
        MessageArgument.Raw("message", message));

    public static Message NoHandler(string type) => new("command.no-handler", MessageArgument.Raw("type", type));

    public static Message LayoutRefused() => new("layout.refused");

    public static Message ObserverFailed(string mod, string type, string message) => new(
        "logic.observer-failed", MessageArgument.Raw("mod", mod), MessageArgument.Raw("type", type),
        MessageArgument.Raw("message", message));

    public static Message PartFailed(string mod, string partKey, string type, string message) => new(
        "logic.part-failed", MessageArgument.Raw("mod", mod), MessageArgument.Key("part", partKey),
        MessageArgument.Raw("type", type), MessageArgument.Raw("message", message));

    public static Message PartFailedUnknown(string partKey, string type, string message) => new(
        "logic.part-failed-unknown", MessageArgument.Key("part", partKey), MessageArgument.Raw("type", type),
        MessageArgument.Raw("message", message));
}
