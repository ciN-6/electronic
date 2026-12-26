using Electronic.Contract;
using Electronic.Host.Builds;

namespace Electronic.Host.Saves;

/// <summary>The build of a save, as the parts the mods now give allow it: what they no longer know is a ghost.</summary>
internal static class RestoredBuild
{
    /// <param name="parts">By id.</param>
    /// <param name="loaded">The ids of the mods loaded.</param>
    public static BuildState Of(
        PlaythroughSave save, IReadOnlyDictionary<string, PartData> parts, IReadOnlySet<string> loaded)
    {
        var bench = save.Workbenches[0];
        return new(0, [.. bench.Parts.Select(Part)], [.. bench.Wires.Select(Wire)]);

        PlacedPart Part(SavedPart saved)
        {
            var model = save.Models[saved.Model];
            var placed = new PlacedPart(saved.Id, model.Part, model.Grade, saved.Position, saved.Pins);
            if (Live(model) is not { } data
                || !saved.Burnt.Elements.All(data.ElementIds.Contains) || !saved.Burnt.Supplies.All(data.SupplyIds.Contains))
                return placed with { Ghost = Ghost(model, saved.Controls, saved.Burnt) };

            return placed with
            {
                // A control the part no longer has is dropped; a grade may open fewer positions.
                Controls = [.. data.Controls.Select((control, i) =>
                    Math.Min(saved.Controls.GetValueOrDefault(control.Id), data.OpenPositions(i, model.Grade) - 1))],
                BurntElements = Ranks(data.ElementIds, saved.Burnt.Elements),
                BurntSupplies = Ranks(data.SupplyIds, saved.Burnt.Supplies),
                IsChipBurnt = saved.Burnt.Chip,
            };
        }

        PlacedWire Wire(SavedWire saved)
        {
            var model = save.Models[saved.Model];
            var wire = new PlacedWire(saved.Id, model.Part, model.Grade, saved.From, saved.To);
            return Live(model) is null
                ? wire with { Ghost = Ghost(model, new Dictionary<string, int>(), SavedBurnt.Nothing) }
                : wire;
        }

        // The part of a model, when it is still the one that was placed.
        PartData? Live(SavedModel model) =>
            model.Mods.All(loaded.Contains) && parts.TryGetValue(model.Part, out var data)
                && data.FindGrade(model.Grade) is not null && Shape.Of(data).Equals(model.Shape)
                ? data
                : null;

        static Ghost Ghost(SavedModel model, IReadOnlyDictionary<string, int> controls, SavedBurnt burnt) =>
            new(model.Shape.ToPartData(model.Part, model.Grade), model, controls, burnt);

        static int[] Ranks(IReadOnlyList<string> ids, IReadOnlyList<string> burnt) =>
            [.. Enumerable.Range(0, ids.Count).Where(rank => burnt.Contains(ids[rank]))];
    }
}
