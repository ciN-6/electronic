using Electronic.Contract;
using Electronic.Host.Mods;

namespace Electronic.Host.Tests;

internal static class Assertions
{
    /// <summary>The argument of a message, written as a text: a list with commas, a nested message by its key.</summary>
    public static string Arg(this Message message, string name) => message.Arguments.Single(a => a.Name == name) switch
    {
        RawArgument raw => raw.Text,
        ListArgument list => string.Join(",", list.Texts),
        NumberArgument number => number.Value.ToString(),
        KeyArgument key => key.TranslatedKey,
        NestedArgument nested => nested.Message.Key,
        _ => throw new InvalidOperationException(),
    };

    public static string[] Ids(this LoadedMods loaded) => [.. loaded.Mods.Select(mod => mod.Manifest.Id)];

    public static string[] RefusedIds(this LoadedMods loaded) => [.. loaded.Refused.Select(mod => mod.Id)];

    /// <summary>The one refused mod, of the expected id and reason.</summary>
    public static RefusedMod Refusal(this LoadedMods loaded, string id, string why)
    {
        var refused = Assert.Single(loaded.Refused, mod => mod.Id == id);
        Assert.Equal("mods.refused." + why, refused.Reason.Key);
        return refused;
    }

    public static Message[] Logged(this LoadedMods loaded, string what) =>
        [.. loaded.Log.Where(message => message.Key == "mods.log." + what)];

    public static Thing Thing(this LoadedMods loaded, string id) =>
        Assert.Single(loaded.Items(HostMod.Things), item => item.Id == id).Item;

    public static string[] ThingIds(this LoadedMods loaded) => [.. loaded.Items(HostMod.Things).Select(item => item.Id)];
}
