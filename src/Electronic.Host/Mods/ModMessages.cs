using Electronic.Contract;

namespace Electronic.Host.Mods;

/// <summary>Every message of the loader: its key and the names of its arguments, for the text files to say.</summary>
internal static class ModMessages
{
    // Discovery and manifest.
    public static Message NoManifest() => Refused("no-manifest");
    public static Message Unreadable(string problem) => Refused("unreadable", Raw("message", problem));
    public static Message InvalidJson(string problem) => Refused("invalid-json", Raw("message", problem));
    public static Message NotAnObject() => Refused("not-an-object");
    public static Message UnknownField(string field) => Refused("unknown-field", Raw("field", field));
    public static Message DuplicateField(string field) => Refused("duplicate-field", Raw("field", field));
    public static Message MissingField(string field) => Refused("missing-field", Raw("field", field));
    public static Message WrongType(string field) => Refused("wrong-type", Raw("field", field));
    public static Message InvalidField(string field) => Refused("invalid-field", Raw("field", field));
    public static Message ShippedId(string id) => Refused("shipped-id", Raw("other", id));

    // Versions, dependencies, load order.
    public static Message HostVersion(string asked, string installed) =>
        Refused("host-version", Raw("version", asked), Raw("installed", installed));

    public static Message PanelsVersion(string asked, string installed) =>
        Refused("panels-version", Raw("version", asked), Raw("installed", installed));

    public static Message NoPanels() => Refused("no-panels");

    public static Message Dependencies(
        IEnumerable<string> missing, IEnumerable<string> refused, IEnumerable<string> incompatible) =>
        Refused("dependencies", List("missing", missing), List("refused", refused), List("incompatible", incompatible));

    public static Message Circle(IEnumerable<string> mods) => Refused("circle", List("mods", mods));

    // Assemblies.
    public static Message MissingAssembly(string file) => Refused("missing-assembly", Raw("file", file));
    public static Message NotAnAssembly(string file) => Refused("not-an-assembly", Raw("file", file));
    public static Message DuplicateAssembly(string assembly) => Refused("duplicate-assembly", Raw("assembly", assembly));
    public static Message Copy(string assembly) => Refused("copy", Raw("assembly", assembly));

    public static Message NameTakenByProgram(string assembly) =>
        Refused("name-taken-by-program", Raw("assembly", assembly));

    public static Message NameTaken(string assembly, string other) =>
        Refused("name-taken", Raw("assembly", assembly), Raw("other", other));

    public static Message PrivateReference(string assembly, string other) =>
        Refused("private-reference", Raw("assembly", assembly), Raw("other", other));

    public static Message UndeclaredContract(string assembly, string other) =>
        Refused("undeclared-contract", Raw("assembly", assembly), Raw("other", other));

    public static Message ProgramReference(string assembly) => Refused("program-reference", Raw("assembly", assembly));
    public static Message PanelsUndeclared(string assembly) => Refused("panels-undeclared", Raw("assembly", assembly));
    public static Message UnknownReference(string assembly) => Refused("unknown-reference", Raw("assembly", assembly));

    // The mod's code.
    public static Message ClassAbsent(string name) => Refused("class-absent", Raw("class", name));
    public static Message NotModClass(string name) => Refused("not-mod-class", Raw("class", name));

    public static Message ClassNotMade(string name) => Refused("class-not-made", Raw("class", name));

    public static Message Exception(string type, string problem) =>
        Refused("exception", Raw("type", type), Raw("message", problem));

    // Registration.
    public static Message PointTaken(string point, string other) =>
        Refused("point-taken", Raw("point", point), Raw("other", other));

    public static Message FolderTaken(string point, string folder, string other) =>
        Refused("folder-taken", Raw("point", point), Raw("folder", folder), Raw("other", other));

    public static Message InvalidFolder(string point, string folder) =>
        Refused("invalid-folder", Raw("point", point), Raw("folder", folder));

    public static Message PointNotOpen(string point) => Refused("point-not-open", Raw("point", point));
    public static Message PointType(string point) => Refused("point-type", Raw("point", point));

    public static Message InvalidItemId(string point, string item) =>
        Refused("invalid-item-id", Raw("point", point), Raw("item", item));

    public static Message DuplicateItem(string point, string item) =>
        Refused("duplicate-item", Raw("point", point), Raw("item", item));

    public static Message SavedStateId(string item) => Refused("saved-state-id", Raw("item", item));

    // Data.
    public static Message BadDataFile() => Refused("bad-data-file");
    public static Message BadTextFile() => Refused("bad-text-file");

    public static Message UnknownDataField(string point, string item, string field) =>
        DataFault("unknown-data-field", point, item, field);

    public static Message MissingFieldBroken(string point, string item, string field) =>
        DataFault("missing-field-broken", point, item, field);

    public static Message WrongValue(string point, string item, string field) =>
        DataFault("wrong-value", point, item, field);

    public static Message RefusedValue(string point, string item, string field, Message reason) =>
        DataFault("refused-value", point, item, field, MessageArgument.Nested("reason", reason));

    public static Message Item(string point, string item, string? field, Message reason) =>
        DataFault("item", point, item, field ?? "", MessageArgument.Nested("reason", reason));

    public static Message NeededItem(
        string point, string item, string field, string neededPoint, string needed, Message reason) =>
        DataFault(
            "needed-item", point, item, field,
            Raw("needed-point", neededPoint), Raw("needed", needed), MessageArgument.Nested("reason", reason));

    public static Message ItemClassAbsent(string point, string item, string field, string name) =>
        DataFault("item-class-absent", point, item, field, Raw("class", name));

    public static Message ItemClassUnfit(string point, string item, string field, string name, string type) =>
        DataFault("item-class-unfit", point, item, field, Raw("class", name), Raw("type", type));

    // Log.
    public static Message IgnoredFolder(string mod, string folder) =>
        Logged("ignored-folder", Raw("mod", mod), Raw("folder", folder));

    public static Message IgnoredFile(string mod, string file) =>
        Logged("ignored-file", Raw("mod", mod), Raw("file", file));

    public static Message IgnoredItem(string point, string item, IEnumerable<string> mods, string field) =>
        Logged("ignored-item", Raw("point", point), Raw("item", item), List("mods", mods), Raw("field", field));

    public static Message NothingToRemove(string point, string item, string mod) =>
        Logged("nothing-to-remove", Raw("point", point), Raw("item", item), Raw("mod", mod));

    public static Message NothingToRemoveField(string point, string item, string mod, string field) =>
        Logged("nothing-to-remove-field", Raw("point", point), Raw("item", item), Raw("mod", mod), Raw("field", field));

    public static Message NothingToRemoveText(string language, string key, string mod) =>
        Logged("nothing-to-remove-text", Raw("language", language), Raw("key", key), Raw("mod", mod));

    public static Message CodeItemKept(string point, string item, string mod) =>
        Logged("code-item-kept", Raw("point", point), Raw("item", item), Raw("mod", mod));

    public static Message Removed(string point, string item, string mod, IEnumerable<string> overridden) =>
        Logged("removed", Raw("point", point), Raw("item", item), Raw("mod", mod), List("overridden", overridden));

    public static Message Override(
        string point, string item, IEnumerable<string> fields, string mod, IEnumerable<string> overridden) =>
        Logged(
            "override", Raw("point", point), Raw("item", item), List("fields", fields),
            Raw("mod", mod), List("overridden", overridden));

    private static Message Refused(string why, params MessageArgument[] arguments) => new("mods.refused." + why, arguments);

    private static Message Logged(string what, params MessageArgument[] arguments) => new("mods.log." + what, arguments);

    private static Message DataFault(string why, string point, string item, string field, params MessageArgument[] more) =>
        Refused(why, [Raw("point", point), Raw("item", item), Raw("field", field), .. more]);

    private static MessageArgument Raw(string name, string text) => MessageArgument.Raw(name, text);

    private static MessageArgument List(string name, IEnumerable<string> texts) => MessageArgument.List(name, texts);
}
