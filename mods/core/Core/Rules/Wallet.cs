using System.Text.Json;
using Electronic.Contract;

namespace Core.Rules;

/// <summary>
/// What the Career keeps and saves: money, inventory, techs, records and the tech shown. It holds the ids no mod knows today too, which are
/// hidden but never lost.
/// </summary>
internal sealed class Wallet
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    private static readonly Comparer<PartCopy> ByPartThenGrade = Comparer<PartCopy>.Create((first, second) =>
        string.CompareOrdinal(first.PartId, second.PartId) is var part and not 0
            ? part
            : string.CompareOrdinal(first.Grade, second.Grade));

    public decimal Money { get; set; }

    /// <summary>No copy is listed with 0.</summary>
    public SortedDictionary<PartCopy, int> Inventory { get; set; } = new(ByPartThenGrade);

    public SortedSet<string> Unlocked { get; } = new(StringComparer.Ordinal);

    public SortedSet<string> Succeeded { get; } = new(StringComparer.Ordinal);

    /// <summary>Unlocked while the player played, and not shown to them yet.</summary>
    public SortedSet<string> New { get; } = new(StringComparer.Ordinal);

    /// <summary>By tech id, then validation id, then metric id: written once, one entry for each condition met.</summary>
    public SortedDictionary<string, SortedDictionary<string, SortedDictionary<string, double>>> Records { get; } =
        new(StringComparer.Ordinal);

    /// <summary>Of the Instruction panel; null before there was a tech to show.</summary>
    public string? ShownTech { get; set; }

    public bool IsMet(string tech, string validation) =>
        Records.TryGetValue(tech, out var met) && met.ContainsKey(validation);

    /// <summary>Keeps the values of the trial that met a condition, unless it was already met.</summary>
    public bool Record(string tech, string validation, IEnumerable<KeyValuePair<string, double>> values)
    {
        if (IsMet(tech, validation))
            return false;

        if (!Records.TryGetValue(tech, out var met))
            Records.Add(tech, met = new(StringComparer.Ordinal));
        var kept = new SortedDictionary<string, double>(StringComparer.Ordinal);
        foreach (var (metric, value) in values)
            kept[metric] = value;
        met.Add(validation, kept);
        return true;
    }

    public static Wallet Read(JsonElement json)
    {
        var saved = json.Deserialize<Saved>(Options) ?? throw new JsonException("No state.");
        var wallet = new Wallet { Money = saved.Money };
        foreach (var (part, grade, count) in saved.Inventory)
        {
            if (count <= 0)
                throw new JsonException($"{count} copies of '{part}'.");
            wallet.Inventory.Add(new(part, grade), count);
        }

        wallet.Unlocked.UnionWith(saved.UnlockedTechs);
        wallet.Succeeded.UnionWith(saved.SucceededTechs);
        wallet.ShownTech = saved.ShownTech;
        wallet.New.UnionWith(saved.NewTechs ?? []);
        foreach (var (tech, met) in saved.Records ?? [])
        {
            foreach (var (validation, values) in met)
                wallet.Record(tech, validation, values);
        }

        return wallet;
    }

    public JsonElement Write() => JsonSerializer.SerializeToElement(
        new Saved(
            Money,
            [.. Inventory.Select(stock => new Stock(stock.Key.PartId, stock.Key.Grade, stock.Value))],
            [.. Unlocked],
            [.. Succeeded],
            Records.ToDictionary(
                tech => tech.Key,
                tech => tech.Value.ToDictionary(
                    validation => validation.Key, validation => new Dictionary<string, double>(validation.Value))),
            ShownTech,
            [.. New]),
        Options);

    private sealed record Saved(
        decimal Money, IReadOnlyList<Stock> Inventory, IReadOnlyList<string> UnlockedTechs,
        IReadOnlyList<string> SucceededTechs,
        Dictionary<string, Dictionary<string, Dictionary<string, double>>>? Records = null,
        string? ShownTech = null,
        IReadOnlyList<string>? NewTechs = null);

    private sealed record Stock(string Part, string Grade, int Count);
}
