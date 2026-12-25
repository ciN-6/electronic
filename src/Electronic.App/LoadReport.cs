using Electronic.Contract;
using Electronic.Host.Mods;

namespace Electronic.App;

/// <summary>The lines that tell a player or a modder which mods loaded, and why the others did not.</summary>
internal static class LoadReport
{
    public static IReadOnlyList<string> Lines(
        AppFolders folders, LoadedMods mods, IReadOnlyList<Message> problems, MessageFormatter formatter)
    {
        List<string> lines = [];
        Say("report.shipped-folder", Raw("folder", folders.ShippedMods));
        Say("report.player-folder", Raw("folder", folders.PlayerMods));
        foreach (var problem in problems)
            Add(formatter.Format(problem));

        lines.Add("");
        Say(mods.Mods.Count == 0 ? "report.none-loaded" : "report.loaded");
        foreach (var mod in mods.Mods)
        {
            Say(
                "report.loaded-mod", Raw("id", mod.Manifest.Id), Raw("version", mod.Manifest.Version.Text),
                Raw("name", mod.Manifest.Name),
                MessageArgument.Key("origin", mod.Shipped ? "report.shipped" : "report.yours"));
        }

        lines.Add("");
        Say(mods.Refused.Count == 0 ? "report.none-refused" : "report.refused");
        foreach (var mod in mods.Refused)
        {
            Say(
                "report.refused-mod", Raw("folder", Path.GetFileName(mod.Folder)), Raw("version", mod.Version ?? ""),
                MessageArgument.Nested("reason", mod.Reason), Raw("file", mod.File ?? ""));
        }

        if (mods.Log.Count > 0)
        {
            lines.Add("");
            Say("report.log");
            foreach (var entry in mods.Log)
                Add("  " + formatter.Format(entry));
        }

        return lines;

        void Say(string key, params MessageArgument[] arguments) => Add(formatter.Format(new(key, arguments)));

        // One entry, one line: the message of an exception may hold several.
        void Add(string line) => lines.Add(line.ReplaceLineEndings(" "));
    }

    private static MessageArgument Raw(string name, string text) => MessageArgument.Raw(name, text);
}
