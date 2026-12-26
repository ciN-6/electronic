using Electronic.Contract;
using Electronic.Contract.Panels;

namespace Core.Panels.Shared;

/// <summary>What a panel calls a copy, and where its grade stands among those of its part.</summary>
internal sealed class PartNames(IPanelContext context)
{
    private readonly Dictionary<string, PartData> _parts =
        context.Items(HostPoints.Parts).ToDictionary(part => part.Id, part => part.Item, StringComparer.Ordinal);

    /// <summary>The name of the part, with that of its grade when it has several.</summary>
    public string Of(PartCopy copy)
    {
        if (!_parts.TryGetValue(copy.PartId, out var part))
            return copy.PartId;

        return part.Grades.Count == 1
            ? context.Text(new(part.NameKey))
            : context.Text(new("core.part-at-grade",
                MessageArgument.Key("part", part.NameKey), MessageArgument.Key("grade", part.GradeNameKey(copy.Grade))));
    }

    /// <summary>The name of the part, whatever its grade.</summary>
    public string Of(string partId) =>
        _parts.TryGetValue(partId, out var part) ? context.Text(new(part.NameKey)) : partId;

    public int Rank(PartCopy copy)
    {
        var grades = _parts.GetValueOrDefault(copy.PartId)?.Grades ?? [];
        for (var rank = 0; rank < grades.Count; rank++)
        {
            if (grades[rank].Id == copy.Grade)
                return rank;
        }

        return grades.Count;
    }
}
