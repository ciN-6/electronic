using Electronic.Contract;

namespace Electronic.Host.Saves;

/// <summary>
/// What placing a part depends on: its package, its pins and its holes. Two equal shapes place the same way; a ghost part
/// is drawn from it alone.
/// </summary>
public sealed class Shape : IEquatable<Shape>
{
    public Shape(Package package, IReadOnlyList<string> pins, IReadOnlyList<Hole> holes)
    {
        Package = package;
        Pins = [.. pins];

        // The order of the data and the numbers of its groups place nothing: without them, equal shapes read the same.
        var groups = new Dictionary<int, int>();
        var named = new List<Hole>(holes.Count);
        foreach (var hole in holes.OrderBy(hole => hole.Name, StringComparer.Ordinal))
        {
            groups.TryAdd(hole.Group, groups.Count);
            named.Add(hole with { Group = groups[hole.Group] });
        }

        Holes = named;
    }

    public Package Package { get; }

    /// <summary>The names of the pins, in the order of their numbers.</summary>
    public IReadOnlyList<string> Pins { get; }

    /// <summary>By name.</summary>
    public IReadOnlyList<Hole> Holes { get; }

    public static Shape Of(PartData part) => new(part.Package, [.. part.Pins.Select(pin => pin.Name)], part.Holes);

    /// <summary>A part of this shape and nothing else: no class, nothing electrical.</summary>
    /// <exception cref="ArgumentException">This is the shape of no part.</exception>
    public PartData ToPartData(string part, string grade) => new(part, Package, Pins, [new(grade, 0)], Holes);

    public bool Equals(Shape? other) =>
        other is not null && Package.Equals(other.Package) && Pins.SequenceEqual(other.Pins) && Holes.SequenceEqual(other.Holes);

    public override bool Equals(object? obj) => Equals(obj as Shape);

    public override int GetHashCode() => HashCode.Combine(Package, Pins.Count, Holes.Count);
}
