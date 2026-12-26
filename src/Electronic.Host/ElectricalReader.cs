using Electronic.Contract;
using Electronic.Contract.Electrical;

namespace Electronic.Host;

/// <summary>
/// The electrical fields and the controls of a part. Whatever a mod may want to change alone is an object with a name, as the
/// grades are; the name serves only to merge the files.
/// </summary>
/// <remarks>Everything is checked before the records of the contract are made, since a fault of this reader is the program's.</remarks>
internal sealed class ElectricalReader(ItemFields item, int pinCount)
{
    // Far beyond any part: they keep a slip of the data from filling the memory or overflowing.
    private const int MaxPositions = 1000;
    private const int MaxMils = 1_000_000;

    public IReadOnlyList<string> PinNames { get; private set; } = [];

    public IReadOnlyList<ControlData> Controls { get; private set; } = [];

    public IReadOnlyList<JoinedPins> Joined { get; private set; } = [];

    public IReadOnlyList<string> ElementIds { get; private set; } = [];

    public IReadOnlyList<string> SupplyIds { get; private set; } = [];

    public ElectricalData Read()
    {
        var pins = ReadPins();
        Controls = ReadControls();
        var power = item.OptionalObject("power") is { } range ? ReadPower(range, pins) : null;
        var (contacts, joined) = ReadContacts();
        Joined = joined;
        ElementIds = Names("oneWayElements");
        SupplyIds = Names("supplies");
        return new()
        {
            Pins = pins,
            Power = power,
            Thresholds = item.OptionalObject("thresholds") is { } thresholds ? ReadThresholds(thresholds) : Thresholds.Cmos,
            Resistors = Named("resistors", resistor =>
            {
                var (first, second) = TwoPins(resistor);
                return new ResistorData(first, second, Positive(resistor, "ohms"));
            }),
            OneWayElements = Named("oneWayElements", ReadOneWay),
            ControlCount = Controls.Count,
            Contacts = contacts,
            Supplies = Named("supplies", supply =>
            {
                var (plus, minus) = TwoEnds(supply, "plus", "minus");
                return new SupplyData(plus, minus, Positive(supply, "volts"));
            }),
        };
    }

    /// <summary>A pin is its name, or an object when it is more than the end of something.</summary>
    private List<PinData> ReadPins()
    {
        var values = pinCount > 0 ? item.List("pins") : item.OptionalList("pins") ?? [];
        var names = new List<string>(values.Count);
        var pins = new List<PinData>(values.Count);
        foreach (var value in values)
        {
            if (value.Kind != ItemValueKind.Object)
            {
                var name = value.Text();
                names.Add(name.Length > 0 ? name : throw value.Refuse(PartMessages.EmptyName()));
                pins.Add(new(pins.Count + 1, PinKind.Passive));
                continue;
            }

            var pin = value.Object();
            var named = pin.Text("name");
            names.Add(named.Length > 0 ? named : throw pin.Refuse("name", PartMessages.EmptyName()));
            var kind = pin.Text("kind") switch
            {
                "passive" => PinKind.Passive,
                "input" => PinKind.Input,
                "output" => PinKind.Output,
                "power" => PinKind.Power,
                "ground" => PinKind.Ground,
                _ => throw pin.Refuse("kind", PartMessages.BadPinKind()),
            };
            var data = new PinData(pins.Count + 1, kind);
            pins.Add(kind == PinKind.Output && pin.OptionalNumber("ohms") is not null
                ? new(data.Number, kind) { OutputOhms = Positive(pin, "ohms") }
                : data);
        }

        PinNames = names;
        return pins.Count == pinCount
            ? pins
            : throw item.Refuse("pins", PartMessages.PinCount(pinCount, pins.Count));
    }

    private ChipPowerData ReadPower(ItemFields power, List<PinData> pins)
    {
        var (min, max) = (Positive(power, "min"), Positive(power, "max"));
        if (max < min)
            throw power.Refuse("max", PartMessages.BadRange());
        return pins.Any(pin => pin.Kind == PinKind.Power) && pins.Any(pin => pin.Kind == PinKind.Ground)
            ? new(min, max)
            : throw item.Refuse("power", PartMessages.NoPowerPins());
    }

    private static Thresholds ReadThresholds(ItemFields thresholds)
    {
        var (low, high) = (Positive(thresholds, "low"), Positive(thresholds, "high"));
        return high > low ? new(low, high) : throw thresholds.Refuse("high", PartMessages.BadRange());
    }

    private OneWayElementData ReadOneWay(ItemFields element)
    {
        var (anode, cathode) = TwoEnds(element, "anode", "cathode");
        LightData? light = null;
        if (element.OptionalObject("light") is { } lit)
        {
            var (from, full) = (Positive(lit, "litAmperes"), Positive(lit, "fullAmperes"));
            light = full >= from ? new(from, full) : throw lit.Refuse("fullAmperes", PartMessages.BadRange());
        }

        return new(anode, cathode, Positive(element, "thresholdVolts"), Positive(element, "ohms"))
        {
            MaxAmperes = element.OptionalNumber("maxAmperes") is null ? null : Positive(element, "maxAmperes"),
            Light = light,
        };
    }

    /// <summary>Those a control closes, and those always closed, which are bare metal.</summary>
    private (IReadOnlyList<ContactData> Moved, IReadOnlyList<JoinedPins> Fixed) ReadContacts()
    {
        var moved = new List<ContactData>();
        var joined = new List<JoinedPins>();
        foreach (var (_, contact) in item.OptionalObjects("contacts") ?? [])
        {
            var (first, second) = TwoPins(contact);
            if (contact.OptionalText("control") is not { } id)
            {
                joined.Add(new(first, second));
                continue;
            }

            var rank = Controls.ToList().FindIndex(control => control.Id == id);
            if (rank < 0)
                throw contact.Refuse("control", PartMessages.UnknownControl(id));
            var at = contact.OptionalInteger("closedAt") ?? 1;
            if (at < 0 || at >= Controls[rank].Positions)
                throw contact.Refuse("closedAt", PartMessages.BadControlPosition(id, Controls[rank].Positions));
            moved.Add(new(first, second, rank, at));
        }

        return (moved, joined);
    }

    private List<ControlData> ReadControls()
    {
        var controls = new List<ControlData>();
        foreach (var (id, control) in item.OptionalObjects("controls") ?? [])
        {
            if (!Ids.IsValid(id))
                throw item.Refuse($"controls.{id}", PartMessages.BadControlId(id));
            var kind = control.Text("kind") switch
            {
                "selector" => ControlKind.Selector,
                "switch" => ControlKind.Switch,
                "push-button" => ControlKind.PushButton,
                _ => throw control.Refuse("kind", PartMessages.BadControlKind()),
            };
            var positions = kind == ControlKind.Selector ? control.Integer("positions") : 2;
            if (positions is < 2 or > MaxPositions)
                throw control.Refuse("positions", PartMessages.BadPositions(MaxPositions));

            var bounds = control.Object("bounds");
            var (width, height) = (Mils(bounds, "width"), Mils(bounds, "height"));
            if (width <= 0)
                throw bounds.Refuse("width", PartMessages.NotPositive());
            if (height <= 0)
                throw bounds.Refuse("height", PartMessages.NotPositive());
            controls.Add(new(id, kind, new(Mils(bounds, "x"), Mils(bounds, "y"), width, height), positions));
        }

        return controls;
    }

    /// <summary>How many positions of its selectors a grade opens.</summary>
    public IReadOnlyDictionary<string, int> ReadOpenPositions(ItemFields positions)
    {
        var open = new Dictionary<string, int>();
        foreach (var control in Controls.Where(control => control.Kind == ControlKind.Selector))
        {
            if (positions.OptionalInteger(control.Id) is not { } count)
                continue;
            open.Add(control.Id, count >= 1 && count <= control.Positions
                ? count
                : throw positions.Refuse(control.Id, PartMessages.BadOpenPositions(control.Id, control.Positions)));
        }

        return open;
    }

    private List<string> Names(string field) => [.. (item.OptionalObjects(field) ?? []).Select(each => each.Key)];

    private List<T> Named<T>(string field, Func<ItemFields, T> read) =>
        [.. (item.OptionalObjects(field) ?? []).Select(each => read(each.Value))];

    /// <summary>The field <c>pins</c>, two of them.</summary>
    private (int First, int Second) TwoPins(ItemFields fields)
    {
        var pins = fields.List("pins");
        if (pins.Count != 2)
            throw fields.Refuse("pins", PartMessages.NotTwoPins());
        var (first, second) = (pins[0].Integer(), pins[1].Integer());
        if (!IsPin(first))
            throw pins[0].Refuse(PartMessages.UnknownPin(first));
        if (!IsPin(second))
            throw pins[1].Refuse(PartMessages.UnknownPin(second));
        return first != second ? (first, second) : throw fields.Refuse("pins", PartMessages.NotTwoPins());
    }

    private (int First, int Second) TwoEnds(ItemFields fields, string firstField, string secondField)
    {
        var (first, second) = (fields.Integer(firstField), fields.Integer(secondField));
        if (!IsPin(first))
            throw fields.Refuse(firstField, PartMessages.UnknownPin(first));
        if (!IsPin(second))
            throw fields.Refuse(secondField, PartMessages.UnknownPin(second));
        return first != second ? (first, second) : throw fields.Refuse(secondField, PartMessages.NotTwoPins());
    }

    private bool IsPin(int number) => number >= 1 && number <= pinCount;

    private static double Positive(ItemFields fields, string field)
    {
        var value = fields.Number(field);
        return value > 0 && double.IsFinite(value) ? value : throw fields.Refuse(field, PartMessages.NotPositive());
    }

    private static int Mils(ItemFields fields, string field)
    {
        var mils = fields.Integer(field);
        return mils is >= -MaxMils and <= MaxMils ? mils : throw fields.Refuse(field, PartMessages.BadPosition(MaxMils));
    }
}
