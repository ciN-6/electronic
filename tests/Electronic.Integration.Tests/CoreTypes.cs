using System.Collections;
using System.Runtime.Loader;
using Electronic.Contract;
using Electronic.Host;
using Electronic.Host.Logic;
using Electronic.Host.Mods;

namespace Electronic.Integration.Tests;

/// <summary>
/// The types of <c>Core.Contract</c> as the loader loaded them: the tests hold no copy of their own, which would be other
/// types.
/// </summary>
internal static class CoreTypes
{
    /// <summary>A command <c>BuyPart</c> of the contract loaded with the Career of this playthrough.</summary>
    public static object BuyPart(Playthrough playthrough, string part, string grade, int quantity) =>
        Activator.CreateInstance(Of(playthrough.Mode.GetType(), "BuyPart"), part, grade, quantity)!;

    /// <summary>What the Career published, read by name.</summary>
    public static Career Career(Snapshot snapshot, Playthrough playthrough)
    {
        var state = typeof(IPlaythroughState).GetMethod(nameof(IPlaythroughState.Find))!
            .MakeGenericMethod(Of(playthrough.Mode.GetType(), "CareerState"))
            .Invoke(snapshot.ToState(), null)!;
        return new(
            (decimal)Get(state, "Money"),
            [.. (IEnumerable<string>)Get(state, "UnlockedTechs")],
            [.. ((IEnumerable)Get(state, "Offers")).Cast<object>().Select(offer =>
                ((PartCopy)Get(offer, "Copy"), (decimal)Get(offer, "Price")))],
            [.. ((IEnumerable)Get(state, "Inventory")).Cast<object>().Select(stock =>
                ((PartCopy)Get(stock, "Copy"), (int)Get(stock, "Count")))]);
    }

    private static Type Of(Type mode, string name) => AssemblyLoadContext.GetLoadContext(mode.Assembly)!
        .LoadFromAssemblyName(new("Core.Contract")).GetType("Core.Contract." + name, throwOnError: true)!;

    private static object Get(object of, string property) => of.GetType().GetProperty(property)!.GetValue(of)!;
}

internal sealed record Career(
    decimal Money, IReadOnlyList<string> UnlockedTechs, IReadOnlyList<(PartCopy Copy, decimal Price)> Offers,
    IReadOnlyList<(PartCopy Copy, int Count)> Inventory);
