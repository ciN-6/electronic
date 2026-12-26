using System.Text.Json;
using System.Text.Unicode;
using Electronic.Contract;
using Electronic.Host.Builds;

namespace Electronic.Host.Saves;

public enum SaveStatus
{
    Ready,

    /// <summary>Of a later <see cref="PlaythroughSave.Format"/>: it is left as it is.</summary>
    TooNew,

    Unreadable,
}

/// <summary>What the bytes of a file come to.</summary>
/// <param name="Save">Only when ready.</param>
/// <param name="Program">For a file too new, the version that wrote it, if it says.</param>
public sealed record SaveReading(SaveStatus Status, PlaythroughSave? Save = null, string? Program = null);

/// <summary>
/// The file of a playthrough as JSON. It is strict: what the host does not expect makes the file unreadable, never
/// ignored, save the data of the mods.
/// </summary>
public static class SaveCodec
{
    // A mod's data may nest as deep as System.Text.Json writes it by default, inside the host's own levels.
    private const int MaxDepth = 128;

    public static byte[] Write(PlaythroughSave save)
    {
        using var stream = new MemoryStream();
        using (var json = Writer(stream))
        {
            json.WriteStartObject();
            json.WriteNumber("format", PlaythroughSave.Format);
            json.WriteString("program", save.Program);
            json.WriteString("name", save.Name);
            json.WriteString("savedAt", save.SavedAt.UtcDateTime);
            if (save.Mode is { } mode)
            {
                json.WriteStartObject("mode");
                json.WriteString("id", mode.Id);
                json.WriteString("mod", mode.Mod);
                json.WriteEndObject();
            }
            else
            {
                json.WriteNull("mode");
            }

            if (save.Layout is { } layout)
                WriteLayout(json, layout);
            Array(json, "mods", save.Mods, WriteMod);
            Array(json, "models", save.Models, WriteModel);
            Array(json, "workbenches", save.Workbenches, WriteWorkbench);
            WriteStates(json, save.States);
            json.WriteEndObject();
        }

        return stream.ToArray();
    }

    /// <summary>
    /// Throws what writing this state into a file, or reading that file again, would: what the data of a mod may hold is
    /// more than a file may.
    /// </summary>
    internal static void Check(string mod, SavedState state)
    {
        using var stream = new MemoryStream();
        using (var json = Writer(stream))
        {
            // As deep as in the file of a playthrough.
            json.WriteStartObject();
            WriteStates(json, new Dictionary<string, SavedState> { [mod] = state });
            json.WriteEndObject();
        }

        using var read = Parse(stream.ToArray());
    }

    private static Utf8JsonWriter Writer(Stream stream) => new(stream, new() { Indented = true, NewLine = "\n" });

    private static JsonDocument Parse(ReadOnlyMemory<byte> bytes) => JsonDocument.Parse(bytes, new() { MaxDepth = MaxDepth });

    private static void WriteStates(Utf8JsonWriter json, IReadOnlyDictionary<string, SavedState> states)
    {
        json.WriteStartObject("state");
        foreach (var (mod, state) in states)
        {
            json.WriteStartObject(mod);
            json.WriteString("version", state.Version);
            json.WritePropertyName("data");
            json.WriteRawValue(state.Data.GetRawText());
            json.WriteEndObject();
        }

        json.WriteEndObject();
    }

    public static SaveReading Read(ReadOnlyMemory<byte> bytes)
    {
        try
        {
            if (!Utf8.IsValid(bytes.Span))
                return new(SaveStatus.Unreadable);

            using var document = Parse(bytes);
            var root = document.RootElement;

            // Before anything else: a later format may have changed all the rest.
            if (root.TryGetProperty("format", out var format)
                && format.ValueKind == JsonValueKind.Number && format.GetDouble() > PlaythroughSave.Format)
            {
                var program = root.TryGetProperty("program", out var by) && by.ValueKind == JsonValueKind.String
                    ? by.GetString()
                    : null;
                return new(SaveStatus.TooNew, Program: program);
            }

            return new(SaveStatus.Ready, ReadSave(root));
        }
        // What the readers of System.Text.Json, a missing or repeated field and the checks of the contract throw.
        catch (Exception error) when (error
            is JsonException or InvalidOperationException or FormatException or ArgumentException or KeyNotFoundException)
        {
            return new(SaveStatus.Unreadable);
        }
    }

    private static void Array<T>(Utf8JsonWriter json, string name, IEnumerable<T> items, Action<Utf8JsonWriter, T> write)
    {
        json.WriteStartArray(name);
        foreach (var item in items)
            write(json, item);
        json.WriteEndArray();
    }

    private static void WriteLayout(Utf8JsonWriter json, DesktopLayout layout)
    {
        json.WriteStartObject("layout");
        Array(json, "drawers", layout.Drawers, (writer, drawer) =>
        {
            writer.WriteStartObject();
            writer.WriteString("side", SideName(drawer.Side));
            writer.WriteBoolean("open", drawer.IsOpen);
            writer.WriteNumber("size", drawer.Size);
            Array(writer, "groups", drawer.Groups, (writer, group) =>
            {
                writer.WriteStartObject();
                Array(writer, "panels", group.Panels, (writer, panel) => writer.WriteStringValue(panel));
                if (group.ActivePanel is { } active)
                    writer.WriteString("active", active);
                writer.WriteNumber("share", group.Share);
                writer.WriteEndObject();
            });
            writer.WriteEndObject();
        });
        if (layout.ClosedPanels.Count > 0)
            Array(json, "closed", layout.ClosedPanels, (writer, panel) => writer.WriteStringValue(panel));
        json.WriteEndObject();
    }

    private static string SideName(DrawerSide side) => side switch
    {
        DrawerSide.Left => "left",
        DrawerSide.Right => "right",
        DrawerSide.Top => "top",
        DrawerSide.Bottom => "bottom",
        _ => throw new NotSupportedException($"No side {side}."),
    };

    private static DesktopLayout ReadLayout(JsonElement element)
    {
        var fields = Fields(element, "drawers", "closed");
        var layout = new DesktopLayout(List(fields["drawers"], ReadDrawer))
        {
            ClosedPanels = fields.TryGetValue("closed", out var closed) ? List(closed, Text) : [],
        };
        Require(layout.IsValid());
        return layout;
    }

    private static DrawerState ReadDrawer(JsonElement element)
    {
        var fields = Fields(element, "side", "open", "size", "groups");
        var side = Text(fields["side"]) switch
        {
            "left" => DrawerSide.Left,
            "right" => DrawerSide.Right,
            "top" => DrawerSide.Top,
            "bottom" => DrawerSide.Bottom,
            _ => throw new FormatException(),
        };
        var groups = List(fields["groups"], each =>
        {
            var group = Fields(each, "panels", "active", "share");
            return new TabGroupState(
                List(group["panels"], Text),
                group.TryGetValue("active", out var active) ? Text(active) : null,
                group["share"].GetDouble());
        });
        return new(side, groups, fields["open"].GetBoolean(), fields["size"].GetDouble());
    }

    private static void WriteMod(Utf8JsonWriter json, SavedMod mod)
    {
        json.WriteStartObject();
        json.WriteString("id", mod.Id);
        json.WriteString("name", mod.Name);
        json.WriteString("version", mod.Version);
        json.WriteString("use", mod.Use switch
        {
            ModUse.Loaded => "loaded",
            ModUse.Missing => "missing",
            ModUse.Removed => "removed",
            _ => throw new NotSupportedException($"No use {mod.Use}."),
        });
        json.WriteEndObject();
    }

    private static void WriteModel(Utf8JsonWriter json, SavedModel model)
    {
        json.WriteStartObject();
        json.WriteString("part", model.Part);
        json.WriteString("grade", model.Grade);
        Array(json, "mods", model.Mods, (writer, mod) => writer.WriteStringValue(mod));
        var shape = model.Shape;
        json.WriteStartObject("shape");
        WritePackage(json, shape.Package);
        if (shape.Pins.Count > 0)
            Array(json, "pins", shape.Pins, (writer, pin) => writer.WriteStringValue(pin));
        if (shape.Holes.Count > 0)
        {
            // On one line: a board has hundreds.
            json.WritePropertyName("holes");
            json.WriteRawValue(JsonSerializer.Serialize(
                shape.Holes.Select(hole => new object[] { hole.Name, hole.X, hole.Y, hole.Group })));
        }

        json.WriteEndObject();
        json.WriteEndObject();
    }

    private static void WritePackage(Utf8JsonWriter json, Package package)
    {
        json.WriteStartObject("package");
        switch (package)
        {
            case BoardPackage:
                json.WriteString("kind", "board");
                break;
            case WirePackage:
                json.WriteString("kind", "wire");
                break;
            case TwoLeadPackage leads:
                json.WriteString("kind", "two-lead");
                if (leads.MaxSpan is { } span)
                    json.WriteNumber("maxSpan", span);
                break;
            case DipPackage dip:
                json.WriteString("kind", "dip");
                json.WriteNumber("pins", dip.PinCount);
                json.WriteString("width", dip.Width == DipWidth.Narrow ? "narrow" : "wide");
                break;
            case ModulePackage module:
                json.WriteString("kind", "module");
                json.WriteNumber("pins", module.PinCount);
                break;
            default:
                throw new NotSupportedException($"No package {package}.");
        }

        json.WriteEndObject();
    }

    private static void WriteWorkbench(Utf8JsonWriter json, SavedWorkbench bench)
    {
        json.WriteStartObject();
        json.WriteString("id", bench.Id);
        if (bench.Seed is { } seed)
            json.WriteNumber("seed", seed);
        json.WriteNumber("nextId", bench.NextId);
        Array(json, "parts", bench.Parts, WritePart);
        Array(json, "wires", bench.Wires, (writer, wire) =>
        {
            writer.WriteStartObject();
            writer.WriteNumber("id", wire.Id);
            writer.WriteNumber("model", wire.Model);
            WriteEnd(writer, "from", wire.From);
            WriteEnd(writer, "to", wire.To);
            writer.WriteEndObject();
        });
        json.WriteEndObject();
    }

    private static void WritePart(Utf8JsonWriter json, SavedPart part)
    {
        json.WriteStartObject();
        json.WriteNumber("id", part.Id);
        json.WriteNumber("model", part.Model);
        json.WriteNumber("x", part.Position.X);
        json.WriteNumber("y", part.Position.Y);
        if (part.Pins.Count > 0)
        {
            Array(json, "pins", part.Pins, (writer, pin) =>
            {
                writer.WriteStartObject();
                writer.WriteNumber("pin", pin.Pin);
                writer.WriteNumber("holder", pin.HolderId);
                writer.WriteString("hole", pin.Hole);
                writer.WriteEndObject();
            });
        }

        if (part.Controls.Count > 0)
        {
            json.WriteStartObject("controls");
            foreach (var (control, value) in part.Controls)
                json.WriteNumber(control, value);
            json.WriteEndObject();
        }

        var burnt = part.Burnt;
        if (burnt.Any)
        {
            json.WriteStartObject("burnt");
            if (burnt.Elements.Count > 0)
                Array(json, "elements", burnt.Elements, (writer, id) => writer.WriteStringValue(id));
            if (burnt.Supplies.Count > 0)
                Array(json, "supplies", burnt.Supplies, (writer, id) => writer.WriteStringValue(id));
            if (burnt.Chip)
                json.WriteBoolean("chip", true);
            json.WriteEndObject();
        }

        json.WriteEndObject();
    }

    private static void WriteEnd(Utf8JsonWriter json, string name, PlugPoint end)
    {
        json.WriteStartObject(name);
        json.WriteNumber("part", end.PartId);
        if (end.Hole is { } hole)
            json.WriteString("hole", hole);
        else
            json.WriteNumber("pin", end.Pin);
        json.WriteEndObject();
    }

    private static PlaythroughSave ReadSave(JsonElement root)
    {
        var fields = Fields(root, "format", "program", "name", "savedAt", "mode", "layout", "mods", "models", "workbenches", "state");
        Require(fields["format"].GetInt32() == PlaythroughSave.Format);

        SavedMode? mode = null;
        if (fields["mode"].ValueKind != JsonValueKind.Null)
        {
            var named = Fields(fields["mode"], "id", "mod");
            mode = new(Text(named["id"]), Text(named["mod"]));
        }

        var mods = List(fields["mods"], ReadMod);
        Require(mods.DistinctBy(mod => mod.Id).Count() == mods.Count);

        // Each model with the part its shape makes, which the builds are checked against.
        var models = List(fields["models"], ReadModel);
        var benches = List(fields["workbenches"], bench => ReadWorkbench(bench, models));
        Require(benches is [{ Id: SavedWorkbench.MainId }]);

        var states = Members(fields["state"]).ToDictionary(
            member => member.Key,
            member =>
            {
                var state = Fields(member.Value, "version", "data");
                return new SavedState(Text(state["version"]), state["data"].Clone());
            },
            StringComparer.Ordinal);

        return new(
            Text(fields["program"]), Text(fields["name"]), fields["savedAt"].GetDateTimeOffset(), mode, mods,
            [.. models.Select(model => model.Saved)], benches, states)
        {
            Layout = fields.TryGetValue("layout", out var layout) ? ReadLayout(layout) : null,
        };
    }

    private static SavedMod ReadMod(JsonElement element)
    {
        var fields = Fields(element, "id", "name", "version", "use");
        var use = Text(fields["use"]) switch
        {
            "loaded" => ModUse.Loaded,
            "missing" => ModUse.Missing,
            "removed" => ModUse.Removed,
            _ => throw new FormatException(),
        };
        return new(Text(fields["id"]), Text(fields["name"]), Text(fields["version"]), use);
    }

    private static (SavedModel Saved, PartData Data) ReadModel(JsonElement element)
    {
        var fields = Fields(element, "part", "grade", "mods", "shape");
        var shape = Fields(fields["shape"], "package", "pins", "holes");
        var saved = new SavedModel(
            Text(fields["part"]),
            Text(fields["grade"]),
            List(fields["mods"], Text),
            new(
                ReadPackage(shape["package"]),
                shape.TryGetValue("pins", out var pins) ? List(pins, Text) : [],
                shape.TryGetValue("holes", out var holes) ? List(holes, ReadHole) : []));
        return (saved, saved.Shape.ToPartData(saved.Part, saved.Grade));
    }

    private static Package ReadPackage(JsonElement element)
    {
        var kind = Text(element.GetProperty("kind"));
        var fields = Fields(element, kind switch
        {
            "board" or "wire" => ["kind"],
            "two-lead" => ["kind", "maxSpan"],
            "dip" => ["kind", "pins", "width"],
            "module" => ["kind", "pins"],
            _ => throw new FormatException(),
        });
        return kind switch
        {
            "board" => new BoardPackage(),
            "wire" => new WirePackage(),
            "two-lead" => new TwoLeadPackage(fields.TryGetValue("maxSpan", out var span) ? span.GetInt32() : null),
            "dip" => new DipPackage(
                fields["pins"].GetInt32(),
                Text(fields["width"]) switch
                {
                    "narrow" => DipWidth.Narrow,
                    "wide" => DipWidth.Wide,
                    _ => throw new FormatException(),
                }),
            _ => new ModulePackage(fields["pins"].GetInt32()),
        };
    }

    private static Hole ReadHole(JsonElement element)
    {
        Require(element.GetArrayLength() == 4);
        return new(Text(element[0]), element[1].GetInt32(), element[2].GetInt32(), element[3].GetInt32());
    }

    private static SavedWorkbench ReadWorkbench(JsonElement element, List<(SavedModel Saved, PartData Data)> models)
    {
        var fields = Fields(element, "id", "seed", "nextId", "parts", "wires");
        var parts = List(fields["parts"], ReadPart);
        var wires = List(fields["wires"], ReadWire);
        var nextId = fields["nextId"].GetInt32();

        // Parts and wires share the numbers.
        int[] ids = [.. parts.Select(part => part.Id), .. wires.Select(wire => wire.Id)];
        Require(ids.Distinct().Count() == ids.Length && ids.All(id => id > 0 && id < nextId));

        var placed = parts.ToDictionary(part => part.Id);
        foreach (var part in parts)
        {
            var data = Model(part.Model);
            Require(data.Package is not WirePackage);
            Require(part.Pins.DistinctBy(pin => pin.Pin).Count() == part.Pins.Count);
            foreach (var pin in part.Pins)
                Require(IsPin(data, pin.Pin) && HasHole(pin.HolderId, pin.Hole));
        }

        foreach (var wire in wires)
        {
            Require(Model(wire.Model).Package is WirePackage);
            foreach (var end in (PlugPoint[])[wire.From, wire.To])
                Require(end.Hole is { } hole ? HasHole(end.PartId, hole) : IsPin(Model(placed[end.PartId].Model), end.Pin));
        }

        return new(
            Text(fields["id"]),
            fields.TryGetValue("seed", out var seed) ? seed.GetUInt64() : null,
            nextId, parts, wires);

        // A rank or an id that nothing has throws, and the file is unreadable.
        PartData Model(int rank) => models[rank].Data;
        bool HasHole(int part, string hole) => Model(placed[part].Model).FindHole(hole) is not null;
        static bool IsPin(PartData data, int pin) => pin >= 1 && pin <= data.Pins.Count;
    }

    private static SavedPart ReadPart(JsonElement element)
    {
        var fields = Fields(element, "id", "model", "x", "y", "pins", "controls", "burnt");
        var pins = fields.TryGetValue("pins", out var planted)
            ? List(planted, each =>
            {
                var pin = Fields(each, "pin", "holder", "hole");
                return new PlantedPin(pin["pin"].GetInt32(), pin["holder"].GetInt32(), Text(pin["hole"]));
            })
            : [];
        var controls = fields.TryGetValue("controls", out var set)
            ? Members(set).ToDictionary(control => control.Key, control => control.Value.GetInt32(), StringComparer.Ordinal)
            : [];
        Require(controls.Values.All(value => value >= 0));

        var burnt = SavedBurnt.Nothing;
        if (fields.TryGetValue("burnt", out var burntOut))
        {
            var what = Fields(burntOut, "elements", "supplies", "chip");
            burnt = new(
                what.TryGetValue("elements", out var elements) ? List(elements, Text) : [],
                what.TryGetValue("supplies", out var supplies) ? List(supplies, Text) : [],
                what.TryGetValue("chip", out var chip) && chip.GetBoolean());
        }

        return new(
            fields["id"].GetInt32(), fields["model"].GetInt32(),
            new(fields["x"].GetInt32(), fields["y"].GetInt32()), pins)
        {
            Controls = controls,
            Burnt = burnt,
        };
    }

    private static SavedWire ReadWire(JsonElement element)
    {
        var fields = Fields(element, "id", "model", "from", "to");
        return new(fields["id"].GetInt32(), fields["model"].GetInt32(), ReadEnd(fields["from"]), ReadEnd(fields["to"]));
    }

    private static PlugPoint ReadEnd(JsonElement element)
    {
        var fields = Fields(element, "part", "hole", "pin");
        Require(fields.ContainsKey("hole") != fields.ContainsKey("pin"));
        var part = fields["part"].GetInt32();
        return fields.TryGetValue("hole", out var hole)
            ? PlugPoint.AtHole(part, Text(hole))
            : PlugPoint.AtPin(part, fields["pin"].GetInt32());
    }

    /// <summary>The members of an object, in their order; a repeated one throws.</summary>
    private static Dictionary<string, JsonElement> Members(JsonElement element)
    {
        var members = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var member in element.EnumerateObject())
            members.Add(member.Name, member.Value);
        return members;
    }

    private static Dictionary<string, JsonElement> Fields(JsonElement element, params string[] known)
    {
        var members = Members(element);
        Require(members.Keys.All(known.Contains));
        return members;
    }

    private static List<T> List<T>(JsonElement element, Func<JsonElement, T> read) => [.. element.EnumerateArray().Select(read)];

    private static string Text(JsonElement element) => element.GetString() ?? throw new FormatException();

    private static void Require(bool expected)
    {
        if (!expected)
            throw new FormatException();
    }
}
