using Core.Contract;
using Electronic.Contract;

namespace Core.Techs;

/// <summary>What the techs name is there, and no tech waits for itself through others.</summary>
/// <remarks>Brought over from TechTree.cs in V1 (6502-builder, c25b817).</remarks>
internal static class TechCheck
{
    public static void Run(IModItems items)
    {
        var parts = items.Items(HostPoints.Parts).ToDictionary(part => part.Id, part => part.Item, StringComparer.Ordinal);
        var validations = items.Items(CorePoints.Validations)
            .ToDictionary(validation => validation.Id, validation => validation.Item, StringComparer.Ordinal);
        var techs = items.Items(CorePoints.Techs);
        var byId = techs.ToDictionary(tech => tech.Id, tech => tech.Item, StringComparer.Ordinal);
        foreach (var (id, tech) in techs)
        {
            foreach (var unlocked in tech.UnlockedParts)
            {
                var part = Part(id, $"unlockedParts.{unlocked.PartId}", unlocked.PartId);
                if (unlocked.Grade is { } grade && part.FindGrade(grade) is null)
                {
                    items.Refuse(CorePoints.Techs, id, $"unlockedParts.{unlocked.PartId}.grade", new(
                        "techs.unknown-grade", MessageArgument.Key("part", part.NameKey), MessageArgument.Raw("grade", grade)));
                }
            }

            foreach (var toPlace in tech.PartsToPlace)
            {
                var part = Part(id, $"partsToPlace.{toPlace.PartId}", toPlace.PartId);
                if (part.Package is WirePackage)
                {
                    items.Refuse(CorePoints.Techs, id, $"partsToPlace.{toPlace.PartId}",
                        new("techs.wire-to-place", MessageArgument.Key("part", part.NameKey)));
                }
            }

            foreach (var (validation, metric, _) in tech.SuccessConditions)
            {
                var field = $"successConditions.{validation}";
                if (!validations.TryGetValue(validation, out var known))
                {
                    items.Missing(CorePoints.Techs, id, field, CorePoints.Validations, validation,
                        new("techs.unknown-validation", MessageArgument.Raw("validation", validation)));
                }
                else if (!parts.ContainsKey(known.InterfacePart))
                {
                    items.Missing(CorePoints.Techs, id, field, HostPoints.Parts, known.InterfacePart, new(
                        "techs.unknown-interface-part", MessageArgument.Raw("validation", validation),
                        MessageArgument.Raw("part", known.InterfacePart)));
                }
                else if (known.Metrics.All(each => each.Id != metric))
                {
                    items.Refuse(CorePoints.Techs, id, $"{field}.metric", new(
                        "techs.unknown-metric", MessageArgument.Raw("validation", validation), MessageArgument.Raw("metric", metric)));
                }
            }

            foreach (var awaited in tech.UnlockConditions)
            {
                if (!byId.ContainsKey(awaited))
                {
                    items.Missing(CorePoints.Techs, id, $"unlockConditions.{awaited}", CorePoints.Techs, awaited,
                        new("techs.unknown-tech", MessageArgument.Raw("tech", awaited)));
                }
            }
        }

        var done = new HashSet<string>(StringComparer.Ordinal);
        List<string> path = [];
        foreach (var (id, _) in techs)
            Visit(id);

        PartData Part(string tech, string field, string id)
        {
            if (parts.TryGetValue(id, out var part))
                return part;

            items.Missing(CorePoints.Techs, tech, field, HostPoints.Parts, id,
                new("techs.unknown-part", MessageArgument.Raw("part", id)));
            return null!;
        }

        void Visit(string id)
        {
            if (done.Contains(id))
                return;

            var start = path.IndexOf(id);
            if (start >= 0)
            {
                // The one that closes the circle is the one that waits for this tech.
                items.Refuse(CorePoints.Techs, path[^1], $"unlockConditions.{id}",
                    new("techs.circle", MessageArgument.List("techs", path.Skip(start))));
            }

            path.Add(id);
            foreach (var awaited in byId[id].UnlockConditions)
                Visit(awaited);
            path.RemoveAt(path.Count - 1);
            done.Add(id);
        }
    }
}
