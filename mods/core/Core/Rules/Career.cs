using System.Text.Json;
using Core.Contract;
using Electronic.Contract;

namespace Core.Rules;

/// <summary>
/// The game mode of <c>core</c>: parts are bought with money from the Shop into the inventory, and only those are placed.
/// Techs pay the money, say what is sold and what their validations must see. Its state is saved by <c>core</c>.
/// </summary>
/// <remarks>Brought over from Career.cs, Shop.cs and Inventory.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class Career : IGameMode, ISavedState
{
    private IPlaythroughContext _context = null!;
    private Dictionary<string, PartData> _parts = [];
    private List<TechData> _techs = [];
    private Wallet _wallet = new();
    private Validating _validating = null!;
    private CareerState? _state;
    private bool _powered;

    public void Begin(IPlaythroughContext context)
    {
        _context = context;
        _parts = context.Items(HostPoints.Parts).ToDictionary(part => part.Id, part => part.Item, StringComparer.Ordinal);
        _techs = [.. context.Items(CorePoints.Techs).Select(tech => tech.Item).OrderBy(tech => tech.Id, StringComparer.Ordinal)];
        _validating = new(
            context, _parts,
            context.Items(CorePoints.Validations).ToDictionary(each => each.Id, each => each.Item, StringComparer.Ordinal),
            Heard);
        context.Handle<BuyPart>(Buy);
        context.Handle<BuyMissingParts>(BuyMissing);
        context.Handle<ShowTech>(Show);
        context.Handle<SetOpenSections>(Keep);
        context.Handle<SetPartsToPlaceOpen>(Keep);
        // What a new playthrough starts with is no news.
        Progress(announce: false);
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
        _validating.Forget();
        Judge();
        Publish();
    }

    public void PowerChanged(bool on)
    {
        _powered = on;
        _validating.Forget();
        Judge();
        Publish();
    }

    public void Read(SavedData data)
    {
        _wallet = Wallet.Read(data.Json);
        // What the save had unlocked is not paid again; what became ready since is.
        Progress(announce: true);
    }

    public JsonElement Write() => _wallet.Write();

    /// <summary>Takes what follows from what is kept, then publishes it.</summary>
    /// <param name="announce">Whether the player is told what succeeded and unlocked.</param>
    private void Progress(bool announce)
    {
        Succeed(announce);
        UnlockReady(announce);
        _wallet.ShownTech ??= _techs.Find(tech => _wallet.Unlocked.Contains(tech.Id))?.Id;
        Judge();
        Publish();
    }

    /// <summary>A tech succeeds once every one of its conditions is met, and stays so.</summary>
    private void Succeed(bool announce)
    {
        foreach (var tech in _techs)
        {
            if (tech.SuccessConditions.Count > 0 && _wallet.Unlocked.Contains(tech.Id)
                && tech.SuccessConditions.All(condition => _wallet.IsMet(tech.Id, condition.ValidationId))
                && _wallet.Succeeded.Add(tech.Id))
            {
                if (announce)
                    Announce("career.tech-succeeded", tech);
                _context.AskToSave();
            }
        }
    }

    private void Judge() => _validating.Need(
        _techs.Where(tech => _wallet.Unlocked.Contains(tech.Id) && !_wallet.Succeeded.Contains(tech.Id))
            .SelectMany(tech => tech.SuccessConditions
                .Where(condition => !_wallet.IsMet(tech.Id, condition.ValidationId))
                .Select(condition => (tech.Id, condition)))
            .OrderBy(each => each.Id, StringComparer.Ordinal)
            .ThenBy(each => each.condition.ValidationId, StringComparer.Ordinal),
        _powered);

    /// <summary>
    /// A judge had something to say, the slice over. The first heard does it all, so that the state is published once.
    /// </summary>
    private void Heard()
    {
        var met = false;
        foreach (var pending in _validating.Pending)
        {
            if (pending.IsMet && _wallet.Record(pending.Tech, pending.Condition.ValidationId, pending.Values))
            {
                _context.AskToSave();
                met = true;
            }
        }

        if (met)
        {
            Progress(announce: true);
            return;
        }

        TrialState[] trials = [.. _validating.Pending.Select(_validating.State)];
        if (trials.SequenceEqual(_state!.Trials))
            return;

        // Only the trials moved: the rest of what is published stands.
        _state = _state with { Trials = trials };
        _context.Publish(_state);
    }

    private void Announce(string key, TechData tech) =>
        _context.Announce(new(key, MessageArgument.Key("tech", tech.NameKey)));

    private void UnlockReady(bool announce)
    {
        // A tech waits for successes only, so one pass is enough: unlocking readies nothing more.
        foreach (var tech in _techs)
        {
            if (!tech.UnlockConditions.All(_wallet.Succeeded.Contains) || !_wallet.Unlocked.Add(tech.Id))
                continue;

            _wallet.Money += tech.Money;
            if (announce)
            {
                _wallet.New.Add(tech.Id);
                Announce("career.tech-unlocked", tech);
            }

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

    private Message? BuyMissing(BuyMissingParts command)
    {
        if (Unlocked(command.TechId) is not { } tech)
            return NoSuchTech(command.TechId);

        var (shopping, bought) = Shop(tech, Offers());
        if (shopping.Refusal is { } refusal)
            return refusal;

        _wallet.Money -= shopping.Total;
        foreach (var (copy, count) in bought)
            _wallet.Inventory[copy] = _wallet.Inventory.GetValueOrDefault(copy) + count;
        Publish();
        return null;
    }

    private Message? Show(ShowTech command)
    {
        if (Unlocked(command.TechId) is null)
            return NoSuchTech(command.TechId);

        _wallet.ShownTech = command.TechId;
        _wallet.New.Remove(command.TechId);
        Publish();
        return null;
    }

    private Message? Keep(SetOpenSections command)
    {
        if (Unlocked(command.TechId) is null)
            return NoSuchTech(command.TechId);

        _wallet.OpenSections[command.TechId] = [.. command.Open];
        Publish();
        return null;
    }

    private Message? Keep(SetPartsToPlaceOpen command)
    {
        if (Unlocked(command.TechId) is null)
            return NoSuchTech(command.TechId);

        if (command.IsOpen)
            _wallet.ClosedPartsToPlace.Remove(command.TechId);
        else
            _wallet.ClosedPartsToPlace.Add(command.TechId);
        Publish();
        return null;
    }

    private TechData? Unlocked(string id) => _wallet.Unlocked.Contains(id) ? _techs.Find(tech => tech.Id == id) : null;

    private static Message NoSuchTech(string id) => new("career.no-such-tech", MessageArgument.Raw("tech", id));

    /// <summary>What is missing of a tech's parts to place, what it costs, and the copies that buying it would add.</summary>
    private (TechParts Shopping, List<(PartCopy Copy, int Count)> Bought) Shop(TechData tech, List<ShopOffer> offers)
    {
        var progress = new List<PartProgress>();
        var bought = new List<(PartCopy, int)>();
        Message? refusal = null;
        decimal total = 0;
        foreach (var (partId, wanted) in tech.PartsToPlace)
        {
            var placed = _context.Build.Parts.Count(part => part.Copy.PartId == partId);
            var owned = _wallet.Inventory.Where(stock => stock.Key.PartId == partId).Sum(stock => stock.Value);
            var missing = Math.Max(0, wanted - placed - owned);
            // The offers of a part come in the order of its grades.
            var offer = offers.Find(each => each.Copy.PartId == partId);
            var price = (offer?.Price ?? 0) * missing;
            progress.Add(new(partId, wanted, placed, missing, price));
            if (missing == 0)
                continue;

            if (offer is null)
            {
                refusal ??= new("career.not-on-sale", MessageArgument.Key("part", NameKey(partId)));
                continue;
            }

            // Bought one at a time, each only out of a positive balance.
            if (offer.Kind == ShopOfferKind.EquipmentGrade && _wallet.Money - total - offer.Price * (missing - 1) <= 0)
                refusal ??= new("career.money-not-positive", MessageArgument.Key("part", NameKey(partId)));
            total += price;
            bought.Add((offer.Copy, missing));
        }

        return (new(tech.Id, progress, total, refusal), bought);
    }

    private void Publish()
    {
        var offers = Offers();
        _state = new(
            _wallet.Money,
            [.. _wallet.Unlocked.Where(Knows)],
            [.. _wallet.Succeeded.Where(Knows)],
            offers,
            [.. _wallet.Inventory.Where(stock => _parts.GetValueOrDefault(stock.Key.PartId)?.FindGrade(stock.Key.Grade) is not null)
                .Select(stock => new CopyStock(stock.Key, stock.Value))])
        {
            // A tech no mod knows today stays kept, and the first one is shown meanwhile.
            NewTechs = [.. _wallet.New.Where(Knows)],
            ShownTech = Unlocked(_wallet.ShownTech ?? "")?.Id ?? _techs.Find(tech => _wallet.Unlocked.Contains(tech.Id))?.Id,
            OpenSections =
            [
                .. _wallet.OpenSections.Where(tech => Knows(tech.Key))
                    .Select(tech => new TechSections(tech.Key, [.. tech.Value])),
            ],
            ClosedPartsToPlace = [.. _wallet.ClosedPartsToPlace.Where(Knows)],
            PartsToPlace =
            [
                .. _techs.Where(tech => tech.PartsToPlace.Count > 0 && _wallet.Unlocked.Contains(tech.Id))
                    .Select(tech => Shop(tech, offers).Shopping),
            ],
            Trials = [.. _validating.Pending.Select(_validating.State)],
            Records =
            [
                .. _wallet.Records.Where(tech => Knows(tech.Key)).SelectMany(tech => tech.Value.Select(met => new TechRecord(
                    tech.Key, met.Key, [.. met.Value.Select(value => new MetricValue(value.Key, value.Value))]))),
            ],
        };
        _context.Publish(_state);
    }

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
