using System.Globalization;
using Electronic.Contract.Electrical;

namespace Electronic.Contract;

/// <summary>
/// The data of a part. It is checked when it is built: an invalid part never exists. Its texts are keys made from its
/// ids, and pin names are never translated.
/// </summary>
/// <remarks>Brought over from PartData.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class PartData
{
    /// <summary>The id of the single grade of a part whose data declares none.</summary>
    public const string StandardGradeId = "standard";

    private readonly Dictionary<string, Hole> _holes = new(StringComparer.Ordinal);

    /// <param name="pins">The names of the pins, in the order of their numbers, as many as the package has.</param>
    /// <param name="grades">At least one, ids unique within the part.</param>
    /// <param name="holes">Only for a board; names unique within the part.</param>
    /// <param name="electrical">Its pins are those of the package, numbered from 1; when null, they are all passive and nothing joins them.</param>
    /// <param name="controls">Ids unique within the part, as many as <paramref name="electrical"/> has.</param>
    /// <param name="elementIds">Of the one-way elements of <paramref name="electrical"/>, in its order: a save names by them what burnt out. Their ranks when null.</param>
    /// <param name="supplyIds">The same for its supplies.</param>
    public PartData(
        string id,
        Package package,
        IReadOnlyList<string> pins,
        IReadOnlyList<GradeData> grades,
        IReadOnlyList<Hole>? holes = null,
        IPart? part = null,
        ElectricalData? electrical = null,
        IReadOnlyList<ControlData>? controls = null,
        IReadOnlyList<JoinedPins>? joined = null,
        IReadOnlyList<string>? elementIds = null,
        IReadOnlyList<string>? supplyIds = null)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(pins);
        ArgumentNullException.ThrowIfNull(grades);

        if (!Ids.IsValid(id))
            throw new ArgumentException($"'{id}' is not an id.", nameof(id));
        if (pins.Count != package.PinCount)
            throw new ArgumentException($"The package of '{id}' has {package.PinCount} pins, the part {pins.Count}.", nameof(pins));
        if (grades.Count == 0)
            throw new ArgumentException($"'{id}' has no grade.", nameof(grades));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var grade in grades)
        {
            if (!Ids.IsValid(grade.Id) || !seen.Add(grade.Id) || grade.Price < 0)
                throw new ArgumentException($"The grade '{grade.Id}' of '{id}' needs an id of its own and a price of 0 or more.", nameof(grades));
        }

        holes ??= [];
        if (holes.Count > 0 && package is not BoardPackage)
            throw new ArgumentException($"'{id}' is not a board: it has no holes.", nameof(holes));
        foreach (var hole in holes)
        {
            if (!_holes.TryAdd(hole.Name, hole))
                throw new ArgumentException($"'{id}' has two holes named '{hole.Name}'.", nameof(holes));
        }

        controls ??= [];
        electrical ??= new() { Pins = [.. Enumerable.Range(1, pins.Count).Select(n => new PinData(n, PinKind.Passive))] };
        if (!electrical.Pins.Select(pin => pin.Number).SequenceEqual(Enumerable.Range(1, pins.Count)))
            throw new ArgumentException($"The electrical pins of '{id}' are not its {pins.Count} pins, in order.", nameof(electrical));
        if (controls.Count != electrical.ControlCount || controls.DistinctBy(control => control.Id).Count() != controls.Count)
            throw new ArgumentException($"'{id}' has {electrical.ControlCount} controls, each with an id of its own.", nameof(controls));
        joined ??= [];
        if (joined.Any(pair => pair.First == pair.Second || !IsPin(pair.First) || !IsPin(pair.Second)))
            throw new ArgumentException($"'{id}' joins a pin it lacks, or one to itself.", nameof(joined));

        elementIds ??= Ranks(electrical.OneWayElements.Count);
        supplyIds ??= Ranks(electrical.Supplies.Count);
        if (elementIds.Distinct().Count() != electrical.OneWayElements.Count || elementIds.Count != electrical.OneWayElements.Count)
            throw new ArgumentException($"Each one-way element of '{id}' has an id of its own.", nameof(elementIds));
        if (supplyIds.Distinct().Count() != electrical.Supplies.Count || supplyIds.Count != electrical.Supplies.Count)
            throw new ArgumentException($"Each supply of '{id}' has an id of its own.", nameof(supplyIds));

        static string[] Ranks(int count) => [.. Enumerable.Range(0, count).Select(rank => rank.ToString(CultureInfo.InvariantCulture))];

        bool IsPin(int number) => number >= 1 && number <= pins.Count;

        Id = id;
        Package = package;
        Pins = [.. pins.Select((name, i) => new PartPin(i + 1, name))];
        Grades = [.. grades];
        Holes = [.. holes];
        Part = part;
        Electrical = electrical;
        Controls = [.. controls];
        Joined = [.. joined];
        ElementIds = [.. elementIds];
        SupplyIds = [.. supplyIds];
    }

    public string Id { get; }

    /// <summary>
    /// Whether it is equipment, which serves on the workbench and is never put into a product. The program only carries
    /// it, as it carries the price.
    /// </summary>
    public bool IsEquipment { get; init; }

    public Package Package { get; }

    /// <summary>Pin <c>n</c> at index <c>n − 1</c>.</summary>
    public IReadOnlyList<PartPin> Pins { get; }

    /// <summary>In the order of the data.</summary>
    public IReadOnlyList<GradeData> Grades { get; }

    public IReadOnlyList<Hole> Holes { get; }

    /// <summary>Null for a part whose package is all there is to draw.</summary>
    public IPart? Part { get; }

    /// <summary>What it is to the circuit. A control keeps its rank from <see cref="Controls"/>.</summary>
    public ElectricalData Electrical { get; }

    /// <summary>In the order of the data.</summary>
    public IReadOnlyList<ControlData> Controls { get; }

    /// <summary>The pins that are one piece of metal inside the part, whatever its controls.</summary>
    public IReadOnlyList<JoinedPins> Joined { get; }

    /// <summary>By the rank of the one-way element.</summary>
    public IReadOnlyList<string> ElementIds { get; }

    /// <summary>By the rank of the supply.</summary>
    public IReadOnlyList<string> SupplyIds { get; }

    public string NameKey => $"part.{Id}";

    public string GradeNameKey(string grade) => $"part.{Id}.grade.{grade}";

    public GradeData? FindGrade(string grade) => Grades.FirstOrDefault(g => g.Id == grade);

    /// <summary>How many values of a control a copy at this grade lets the player choose, from 0.</summary>
    public int OpenPositions(int control, string grade)
    {
        var data = Controls[control];
        return FindGrade(grade)?.OpenPositions.TryGetValue(data.Id, out var open) == true ? open : data.Positions;
    }

    public Hole? FindHole(string name) => _holes.GetValueOrDefault(name);
}

public sealed record PartPin(int Number, string Name);

public sealed record GradeData(string Id, decimal Price)
{
    private static readonly IReadOnlyDictionary<string, int> NoLimit = new Dictionary<string, int>();

    /// <summary>By the id of a selector, how many of its positions the grade opens, when it does not open them all.</summary>
    public IReadOnlyDictionary<string, int> OpenPositions { get; init; } = NoLimit;
}

/// <summary>Two pins that are always one piece of metal, such as the legs of a push button facing each other.</summary>
public readonly record struct JoinedPins(int First, int Second);

/// <summary>A hole of a board, in thousandths of an inch from its origin.</summary>
/// <param name="Group">The holes of a board with the same number are one piece of metal.</param>
public sealed record Hole(string Name, int X, int Y, int Group);
