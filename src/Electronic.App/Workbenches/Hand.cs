using Electronic.Contract;
using Electronic.Host.Builds;

namespace Electronic.App.Workbenches;

/// <summary>A hole or a pin, and where it is.</summary>
internal readonly record struct LaidPlug(PlugPoint Point, PaintPoint At);

/// <summary>Placed parts pointed at, or one pin of each.</summary>
internal sealed record Pointing(IReadOnlyList<int> Parts, int? Pin = null);

/// <summary>What holds the part taken from the Parts list until it is placed or put back.</summary>
internal sealed class Hand
{
    public PartData? Part { get; private set; }

    public string Grade { get; private set; } = "";

    /// <summary>Where the first lead or end of the part is planted, once it is.</summary>
    public LaidPlug? FirstEnd { get; set; }

    /// <summary>Where the hand is over the workbench; none while the pointer is elsewhere.</summary>
    public PaintPoint? At { get; set; }

    public void Take(PartData part, string grade) => (Part, Grade, FirstEnd) = (part, grade, null);

    public void Empty() => (Part, Grade, FirstEnd) = (null, "", null);
}
