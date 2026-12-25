using Electronic.Contract;

namespace Electronic.Host.Builds;

/// <summary>How a part is held by one that moves.</summary>
public enum Hold
{
    /// <summary>Planted in its holes alone: it moves with it.</summary>
    Whole,

    /// <summary>A part with two leads, held by it and by another one: its leads stretch.</summary>
    Stretched,

    /// <summary>Any other part held by it and by another one: it cannot follow.</summary>
    Straddling,
}

/// <summary>
/// The rules of a move, for the workbench that applies it and for the view that previews it. Wires keep their plugs, so
/// they follow whatever they are plugged in.
/// </summary>
public static class Moves
{
    /// <summary>The parts with pins in the holes of <paramref name="carrierId"/>, and how each is held.</summary>
    public static IEnumerable<(T Part, Hold Hold)> Carried<T>(
        IEnumerable<T> parts, int carrierId, Func<T, PlacedPart> placed, Func<T, Package> package)
    {
        foreach (var part in parts)
        {
            var (id, pins) = (placed(part).Id, placed(part).Pins);
            var held = pins.Count(pin => pin.HolderId == carrierId);
            if (id == carrierId || held == 0)
                continue;

            yield return (part, held == pins.Count ? Hold.Whole
                : package(part) is TwoLeadPackage ? Hold.Stretched
                : Hold.Straddling);
        }
    }

    /// <summary>Whether the leads reach two holes this far apart, in thousandths of an inch.</summary>
    public static bool LeadsReach(TwoLeadPackage leads, double dx, double dy)
    {
        ArgumentNullException.ThrowIfNull(leads);
        if (leads.MaxSpan is not { } span)
            return true;

        var reach = (double)span * Package.PinPitchMils;
        return dx * dx + dy * dy <= reach * reach;
    }
}
