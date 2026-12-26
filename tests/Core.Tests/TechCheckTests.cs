using Core.Contract;
using Core.Techs;
using Core.Validations;
using Electronic.Contract;

namespace Core.Tests;

/// <summary>What the techs name is there, asked of the items as the second pass of the loader sees them.</summary>
public sealed class TechCheckTests
{
    [Fact]
    public void A_validation_whose_interface_part_is_not_there_is_missing_it()
    {
        var items = new Items();
        var tech = new TechData("start", successConditions: [new("nop", "work-units-per-second", 1)]);
        items.Add(CorePoints.Techs, "start", tech);
        items.Add<IValidation>(CorePoints.Validations, NopValidation.Id, new NopValidation());

        var missing = Assert.Throws<Missed>(() => TechCheck.Run(items));

        Assert.Equal(("start", "successConditions.nop", HostPoints.Parts.Id, "led-red"), (missing.Id, missing.Field, missing.Point, missing.Needed));
        Assert.Equal("techs.unknown-interface-part", missing.Reason.Key);
    }

    private sealed class Missed(string id, string path, string point, string needed, Message reason) : Exception
    {
        public string Id => id;

        public string Field => path;

        public string Point => point;

        public string Needed => needed;

        public Message Reason => reason;
    }

    private sealed class Items : IModItems
    {
        private readonly Dictionary<string, object> _points = [];

        public void Add<T>(ExtensionPoint<T> point, string id, T item) =>
            _points[point.Id] = new List<ModItem<T>>(Of(point)) { new(id, item) };

        IReadOnlyList<ModItem<T>> IModItems.Items<T>(ExtensionPoint<T> point) => Of(point);

        [System.Diagnostics.CodeAnalysis.DoesNotReturn]
        public void Refuse<T>(ExtensionPoint<T> point, string id, string? field, Message reason) =>
            throw new InvalidOperationException(reason.Key);

        [System.Diagnostics.CodeAnalysis.DoesNotReturn]
        public void Missing<TNeeding, TNeeded>(
            ExtensionPoint<TNeeding> needingPoint, string id, string field,
            ExtensionPoint<TNeeded> neededPoint, string neededId, Message reason) =>
            throw new Missed(id, field, neededPoint.Id, neededId, reason);

        private List<ModItem<T>> Of<T>(ExtensionPoint<T> point) =>
            _points.TryGetValue(point.Id, out var items) ? (List<ModItem<T>>)items : [];
    }
}
