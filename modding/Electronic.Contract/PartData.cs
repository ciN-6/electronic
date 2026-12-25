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
    public PartData(
        string id,
        Package package,
        IReadOnlyList<string> pins,
        IReadOnlyList<GradeData> grades,
        IReadOnlyList<Hole>? holes = null,
        IPart? part = null)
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

        Id = id;
        Package = package;
        Pins = [.. pins.Select((name, i) => new PartPin(i + 1, name))];
        Grades = [.. grades];
        Holes = [.. holes];
        Part = part;
    }

    public string Id { get; }

    public Package Package { get; }

    /// <summary>Pin <c>n</c> at index <c>n − 1</c>.</summary>
    public IReadOnlyList<PartPin> Pins { get; }

    /// <summary>In the order of the data.</summary>
    public IReadOnlyList<GradeData> Grades { get; }

    public IReadOnlyList<Hole> Holes { get; }

    /// <summary>Null for a part whose package is all there is to draw.</summary>
    public IPart? Part { get; }

    public string NameKey => $"part.{Id}";

    public string GradeNameKey(string grade) => $"part.{Id}.grade.{grade}";

    public GradeData? FindGrade(string grade) => Grades.FirstOrDefault(g => g.Id == grade);

    public Hole? FindHole(string name) => _holes.GetValueOrDefault(name);
}

public sealed record PartPin(int Number, string Name);

public sealed record GradeData(string Id, decimal Price);

/// <summary>A hole of a board, in thousandths of an inch from its origin.</summary>
/// <param name="Group">The holes of a board with the same number are one piece of metal.</param>
public sealed record Hole(string Name, int X, int Y, int Group);
