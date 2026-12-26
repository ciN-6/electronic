using Electronic.Contract;
using Electronic.Host.Logic;

namespace Electronic.App.Workbenches;

/// <summary>Draws the light of each part of a running build that has one-way elements.</summary>
internal sealed class LightPainter(DrawingFailed failed)
{
    private readonly HashSet<string> _failed = [];

    /// <returns>Whether a part's light threw this time: what it drew before is on the painter, so the caller draws again.</returns>
    public bool Draw(IPainter workbench, WorkbenchLayout layout, RunState run)
    {
        var threw = false;
        foreach (var part in layout.Parts)
        {
            if (part.Data.Part is not { } drawing || _failed.Contains(part.Data.Id)
                || !run.Elements.TryGetValue(part.Part.Id, out var elements))
                continue;

            try
            {
                drawing.DrawLight(new PartPainter(
                    workbench, part.Data, part.Origin, part.Pins, part.Part.Grade, part.Controls, elements));
            }
            catch (Exception error)
            {
                _failed.Add(part.Data.Id);
                failed(part.Data, error);
                threw = true;
            }
        }

        return threw;
    }
}
