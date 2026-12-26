using System.Text.Json;
using Electronic.Contract;

namespace Core.Rules;

/// <summary>
/// What the Career keeps and saves: money, inventory and techs. It holds the ids no mod knows today too, which are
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
        return wallet;
    }

    public JsonElement Write() => JsonSerializer.SerializeToElement(
        new Saved(
            Money,
            [.. Inventory.Select(stock => new Stock(stock.Key.PartId, stock.Key.Grade, stock.Value))],
            [.. Unlocked],
            [.. Succeeded]),
        Options);

    private sealed record Saved(
        decimal Money, IReadOnlyList<Stock> Inventory, IReadOnlyList<string> UnlockedTechs,
        IReadOnlyList<string> SucceededTechs);

    private sealed record Stock(string Part, string Grade, int Count);
}
