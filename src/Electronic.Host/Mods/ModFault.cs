using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>A fault that refuses a mod.</summary>
internal sealed class ModFault(string mod, Message reason, string? file = null)
    : Exception($"The mod '{mod}' is refused: {reason.Key}.")
{
    public string Mod { get; } = mod;
    public Message Reason { get; } = reason;
    public string? File { get; } = file;
}
