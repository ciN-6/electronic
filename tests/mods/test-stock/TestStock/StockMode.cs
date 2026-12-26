using Electronic.Contract;

namespace TestStock;

/// <summary>The class of the mod <c>test-stock</c>. Its game mode comes from its data.</summary>
public sealed class StockMod : IModClass
{
    public void Register(IModRegistry registry)
    {
    }
}

/// <summary>Forty copies of each part at each grade, such as a challenge would give: it sells nothing (ADR-0026).</summary>
public sealed class StockMode : IGameMode
{
    private const int Copies = 40;

    private readonly Dictionary<PartCopy, int> _left = [];

    public void Begin(IPlaythroughContext context)
    {
        foreach (var part in context.Items(HostPoints.Parts))
        {
            foreach (var grade in part.Item.Grades)
                _left[new(part.Id, grade.Id)] = Copies;
        }
    }

    public AvailableParts Available => AvailableParts.Counted(_left);

    public Message? Exchange(CopyExchange exchange)
    {
        var missing = exchange.Taken.GroupBy(copy => copy).FirstOrDefault(taken => _left[taken.Key] < taken.Count());
        if (missing is not null)
            return new("stock.none-left", MessageArgument.Raw("part", missing.Key.PartId));

        foreach (var copy in exchange.Taken)
            _left[copy]--;
        foreach (var returned in exchange.GivenBack.Where(each => each.Condition == CopyCondition.Intact))
            _left[returned.Copy]++;
        return null;
    }

    public void BuildChanged()
    {
    }

    public void PowerChanged(bool on)
    {
    }
}
