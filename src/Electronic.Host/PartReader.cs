using Electronic.Contract;
using Electronic.Host.Mods;

namespace Electronic.Host;

/// <summary>
/// The data of a part. A field it cannot do without is asked for as required, so that a file that only changes a part
/// nobody gave is ignored; everything is checked before <see cref="PartData"/> is, since a fault of this reader is the
/// program's.
/// </summary>
internal sealed class PartReader : IItemReader<PartData>
{
    // Far beyond any board: they keep a slip of the data from filling the memory or overflowing.
    private const int MaxColumns = 1000;
    private const int MaxMils = 1_000_000;

    public PartData Read(ItemFields item)
    {
        var package = ReadPackage(item.Object("package"));
        var pins = ReadPins(item, package);
        var grades = ReadGrades(item);
        var holes = ReadHoles(item, package);
        var part = item.OptionalClass<IPart>("class")?.Create();
        return new(item.Id, package, pins, grades, holes, part);
    }

    private static Package ReadPackage(ItemFields package)
    {
        var kind = package.Text("kind");
        switch (kind)
        {
            case "board":
                return new BoardPackage();
            case "wire":
                return new WirePackage();
            case "two-lead":
                var span = package.OptionalInteger("maxSpan");
                return span is < 1
                    ? throw package.Refuse("maxSpan", PartMessages.BadSpan())
                    : new TwoLeadPackage(span);
            case "dip":
                var pins = package.Integer("pins");
                if (pins < 2 || pins % 2 != 0)
                    throw package.Refuse("pins", PartMessages.BadDipPins());

                var width = package.Text("width") switch
                {
                    "narrow" => DipWidth.Narrow,
                    "wide" => DipWidth.Wide,
                    _ => throw package.Refuse("width", PartMessages.BadWidth()),
                };
                return new DipPackage(pins, width);
            case "module":
                var count = package.Integer("pins");
                return count < 1
                    ? throw package.Refuse("pins", PartMessages.BadModulePins())
                    : new ModulePackage(count);
            default:
                throw package.Refuse("kind", PartMessages.UnknownPackage(kind));
        }
    }

    private static List<string> ReadPins(ItemFields item, Package package)
    {
        var values = package.PinCount > 0 ? item.List("pins") : item.OptionalList("pins") ?? [];
        var names = new List<string>(values.Count);
        foreach (var value in values)
        {
            var name = value.Text();
            names.Add(name.Length > 0 ? name : throw value.Refuse(PartMessages.EmptyName()));
        }

        return names.Count == package.PinCount
            ? names
            : throw item.Refuse("pins", PartMessages.PinCount($"{package.PinCount}", $"{names.Count}"));
    }

    private static List<GradeData> ReadGrades(ItemFields item)
    {
        var price = item.OptionalDecimal("price");
        if (price < 0)
            throw item.Refuse("price", PartMessages.NegativePrice());

        if (item.OptionalObjects("grades") is not { } named)
            return [new(PartData.StandardGradeId, price ?? item.Decimal("price"))];
        if (named.Count == 0)
            throw item.Refuse("grades", PartMessages.NoGrade());

        var grades = new List<GradeData>(named.Count);
        foreach (var (id, grade) in named)
        {
            if (!Ids.IsValid(id))
                throw item.Refuse($"grades.{id}", PartMessages.BadGradeId(id));

            var own = grade.OptionalDecimal("price");
            if (own < 0)
                throw grade.Refuse("price", PartMessages.NegativePrice());

            // A mod that took the price of the part out is the one to blame, not the one that gave the grade.
            var field = ((FieldsView)item).TookOut("price") ? "price" : $"grades.{id}.price";
            grades.Add(new(id, own ?? price ?? throw item.Refuse(field, PartMessages.NoPrice(id))));
        }

        return grades;
    }

    private static List<Hole> ReadHoles(ItemFields item, Package package)
    {
        var blocks = item.OptionalObjects("holes") ?? [];
        if (blocks.Count > 0 && package is not BoardPackage)
            throw item.Refuse("holes", PartMessages.HolesWithoutBoard());

        var holes = new List<Hole>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var groups = 0;
        foreach (var (_, block) in blocks)
        {
            var rows = ReadRows(block);
            var columns = block.Integer("columns");
            if (columns is < 1 or > MaxColumns)
                throw block.Refuse("columns", PartMessages.BadColumns($"{MaxColumns}"));

            var x = ReadMils(block, "x");
            var y = ReadMils(block, "y");
            var byRow = block.Text("joined") switch
            {
                "row" => true,
                "column" => false,
                _ => throw block.Refuse("joined", PartMessages.BadJoined()),
            };
            var gap = block.OptionalInteger("gapEvery");
            if (gap < 1)
                throw block.Refuse("gapEvery", PartMessages.BadGap());

            for (var row = 0; row < rows.Count; row++)
            {
                for (var column = 0; column < columns; column++)
                {
                    var name = $"{rows[row]}{column + 1}";
                    if (!names.Add(name))
                        throw block.Refuse("rows", PartMessages.DuplicateHole(name));

                    var pitches = column + (gap is { } every ? column / every : 0);
                    holes.Add(new(
                        name,
                        x + pitches * Package.PinPitchMils,
                        y + row * Package.PinPitchMils,
                        groups + (byRow ? row : column)));
                }
            }

            groups += byRow ? rows.Count : columns;
        }

        return holes;
    }

    private static List<string> ReadRows(ItemFields block)
    {
        var rows = new List<string>();
        foreach (var value in block.List("rows"))
        {
            var row = value.Text();
            rows.Add(row.Length > 0 ? row : throw value.Refuse(PartMessages.EmptyName()));
        }

        return rows.Count > 0 ? rows : throw block.Refuse("rows", PartMessages.NoRow());
    }

    private static int ReadMils(ItemFields block, string field)
    {
        var mils = block.Integer(field);
        return mils is >= -MaxMils and <= MaxMils
            ? mils
            : throw block.Refuse(field, PartMessages.BadPosition($"{MaxMils}"));
    }
}
