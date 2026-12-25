using Electronic.Contract;
using TestSigns.Contract;

namespace TestSigns;

internal sealed class SignReader : IItemReader<Sign>
{
    public Sign Read(ItemFields item) => new(
        item.Text("text"),
        item.Integer("size"),
        item.OptionalText("colour"),
        [.. (item.OptionalObjects("marks") ?? []).Select(mark => new SignMark(mark.Key, mark.Value.Integer("width")))]);
}
