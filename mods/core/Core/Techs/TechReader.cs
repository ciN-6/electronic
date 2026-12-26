using Core.Contract;
using Electronic.Contract;

namespace Core.Techs;

/// <summary>
/// The data of a tech. Its parts, techs and validations are objects by id, so that a mod changes one alone; whether
/// they exist is checked once every mod has given its items.
/// </summary>
/// <remarks>Brought over from ModFiles.cs in V1 (6502-builder, c25b817).</remarks>
internal sealed class TechReader : IItemReader<TechData>
{
    public TechData Read(ItemFields item)
    {
        var money = item.OptionalDecimal("money") ?? 0;
        if (money < 0)
            throw item.Refuse("money", new("techs.negative-money"));

        List<UnlockedPart> unlocked = [.. (item.OptionalObjects("unlockedParts") ?? []).Select(entry =>
            new UnlockedPart(entry.Key, entry.Value.OptionalText("grade"), Sale(entry.Value)))];
        // An unlock condition says nothing more than which tech: its object is empty.
        List<string> conditions = [.. (item.OptionalObjects("unlockConditions") ?? []).Select(entry => entry.Key)];
        List<PartToPlace> toPlace = [];
        if (item.OptionalObject("partsToPlace") is { } counts)
        {
            foreach (var part in counts.Names)
            {
                var count = counts.Integer(part);
                toPlace.Add(count > 0 ? new(part, count) : throw counts.Refuse(part, new("techs.bad-count")));
            }
        }

        List<SuccessCondition> success = [.. (item.OptionalObjects("successConditions") ?? []).Select(entry =>
            new SuccessCondition(entry.Key, entry.Value.Text("metric"), entry.Value.Number("threshold")))];

        return new(item.Id, money, unlocked, conditions, toPlace, success);
    }

    private static SaleMoment Sale(ItemFields part) => part.OptionalText("sale") switch
    {
        null or "unlock" => SaleMoment.Unlock,
        "completion" => SaleMoment.Completion,
        _ => throw part.Refuse("sale", new("techs.bad-sale")),
    };
}
