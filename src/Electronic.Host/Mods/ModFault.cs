using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>A fault that refuses a mod; with no mod, one of the program itself, which the loader lets through.</summary>
internal sealed class ModFault(string? mod, Message reason, string? file = null)
    : Exception(mod is null ? $"The program is at fault: {reason.Key}." : $"The mod '{mod}' is refused: {reason.Key}.")
{
    public string? Mod { get; } = mod;

    /// <summary>Set once the loader has acted on it: a mod that kept it and throws it again is at fault itself.</summary>
    public bool Spent { get; set; }

    public Message Reason { get; } = reason;
    public string? File { get; } = file;
}
