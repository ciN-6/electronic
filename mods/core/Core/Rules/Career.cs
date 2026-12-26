using System.Text.Json;
using Core.Contract;
using Electronic.Contract;

namespace Core.Rules;

/// <summary>
/// The game mode of <c>core</c>: parts are bought with money from the Shop into the inventory, and only those are placed.
/// Techs pay the money and say what is sold. Its state is saved by <c>core</c>.
/// </summary>
/// <remarks>Brought over from Career.cs, Shop.cs and Inventory.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class Career : IGameMode, ISavedState
{
    private IPlaythroughContext _context = null!;
    private Dictionary<string, PartData> _parts = [];
    private List<TechData> _techs = [];
    private Wallet _wallet = new();

    public void Begin(IPlaythroughContext context)
    {
        _context = context;
        _parts = context.Items(HostPoints.Parts).ToDictionary(part => part.Id, part => part.Item, StringComparer.Ordinal);
        _techs = [.. context.Items(CorePoints.Techs).Select(tech => tech.Item).OrderBy(tech => tech.Id, StringComparer.Ordinal)];
        context.Handle<BuyPart>(Buy);
        UnlockReady();
        Publish();
    }

    public AvailableParts Available => AvailableParts.Counted(_wallet.Inventory);

    public Message? Exchange(CopyExchange exchange)
    {
        // Worked out on a copy, so that a refusal leaves nothing to undo.
        var inventory = new SortedDictionary<PartCopy, int>(_wallet.Inventory, _wallet.Inventory.Comparer);
        foreach (var returned in exchange.GivenBack)
        {
            // A damaged or burnt-out copy is lost.
            if (returned.Condition == CopyCondition.Intact)
                inventory[returned.Copy] = inventory.GetValueOrDefault(returned.Copy) + 1;
        }

        foreach (var copy in exchange.Taken)
        {
            var left = inventory.GetValueOrDefault(copy);
            if (left == 0)
                return new("career.none-left", MessageArgument.Key("part", NameKey(copy.PartId)));
            if (left == 1)
                inventory.Remove(copy);
            else
                inventory[copy] = left - 1;
        }

        _wallet.Inventory = inventory;
        Publish();
        return null;
    }

    public void BuildChanged()
    {
    }

    public void PowerChanged(bool on)
    {
    }

    public void Read(SavedData data)
    {
        _wallet = Wallet.Read(data.Json);
        // What the save had unlocked is not paid again; what became ready since is.
        UnlockReady();
        Publish();
    }

    public JsonElement Write() => _wallet.Write();

    private void UnlockReady()
    {
        // A tech waits for successes only, so one pass is enough: unlocking readies nothing more.
        foreach (var tech in _techs)
        {
            if (!tech.UnlockConditions.All(_wallet.Succeeded.Contains) || !_wallet.Unlocked.Add(tech.Id))
                continue;

            _wallet.Money += tech.Money;
            _context.AskToSave();
        }
    }

    private Message? Buy(BuyPart command)
    {
        if (!_parts.TryGetValue(command.PartId, out var part))
            return new("career.unknown-part", MessageArgument.Raw("part", command.PartId));

        var name = MessageArgument.Key("part", part.NameKey);
        if (part.FindGrade(command.Grade) is not { } grade)
            return new("career.unknown-grade", name, MessageArgument.Raw("grade", command.Grade));
        var copy = new PartCopy(command.PartId, command.Grade);
        if (Offers().FirstOrDefault(offer => offer.Copy == copy) is not { } offer)
            return new("career.not-on-sale", name);

        var equipment = offer.Kind == ShopOfferKind.EquipmentGrade;
        var max = equipment ? 1 : BuyPart.MaxQuantity;
        if (command.Quantity < 1 || command.Quantity > max)
            return new("career.quantity", MessageArgument.Number("max", max));
        if (equipment && _wallet.Money <= 0)
            return new("career.money-not-positive", name);

        _wallet.Money -= grade.Price * command.Quantity;
        _wallet.Inventory[copy] = _wallet.Inventory.GetValueOrDefault(copy) + command.Quantity;
        Publish();
        return null;
    }

    private void Publish() => _context.Publish(new CareerState(
        _wallet.Money,
        [.. _wallet.Unlocked.Where(Knows)],
        [.. _wallet.Succeeded.Where(Knows)],
        Offers(),
        [.. _wallet.Inventory.Where(stock => _parts.GetValueOrDefault(stock.Key.PartId)?.FindGrade(stock.Key.Grade) is not null)
            .Select(stock => new CopyStock(stock.Key, stock.Value))]));

    private bool Knows(string tech) => _techs.Exists(each => each.Id == tech);

    private string NameKey(string partId) => _parts.GetValueOrDefault(partId)?.NameKey ?? $"part.{partId}";

    /// <summary>
    /// What the unlocked techs sell at their unlock, and the completed ones at their completion: a tech is completed once
    /// a tech that follows it has unlocked.
    /// </summary>
    private List<ShopOffer> Offers()
    {
        var completed = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<TechData>(_techs.Where(tech => _wallet.Unlocked.Contains(tech.Id)));
        while (pending.TryPop(out var tech))
        {
            foreach (var before in tech.UnlockConditions)
            {
                if (completed.Add(before) && _techs.Find(each => each.Id == before) is { } found)
                    pending.Push(found);
            }
        }

        var onSale = new HashSet<PartCopy>();
        foreach (var tech in _techs)
        {
            foreach (var unlocked in tech.UnlockedParts)
            {
                IReadOnlySet<string> sold = unlocked.Sale == SaleMoment.Unlock ? _wallet.Unlocked : completed;
                if (sold.Contains(tech.Id))
                    onSale.Add(new(unlocked.PartId, unlocked.Grade ?? _parts[unlocked.PartId].Grades[0].Id));
            }
        }

        return
        [
            .. _parts.Keys.Order(StringComparer.Ordinal).SelectMany(id => _parts[id].Grades.Select((grade, rank) => new ShopOffer(
                    new(id, grade.Id), grade.Price,
                    _parts[id].IsEquipment && rank > 0 ? ShopOfferKind.EquipmentGrade : ShopOfferKind.Copies)))
                .Where(offer => onSale.Contains(offer.Copy)),
        ];
    }
}
