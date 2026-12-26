using System.Text.Json;
using Electronic.Contract;

namespace TestPanels;

public sealed record AddTally(int Count);

public sealed record FitGauge(bool Fitted);

public sealed record TallyState(int Count, bool IsGaugeFitted);

/// <summary>What the mod counts: it takes the commands, publishes the count and saves it.</summary>
public sealed class Tally : ISavedState
{
    private const int Full = 5;

    private readonly IPlaythroughContext _context;
    private int _count;
    private bool _fitted;

    public Tally(IPlaythroughContext context)
    {
        _context = context;
        context.Handle<AddTally>(Add);
        context.Handle<FitGauge>(Fit);
        Publish();
    }

    public void Read(SavedData data)
    {
        _count = data.Json.GetProperty("count").GetInt32();
        _fitted = data.Json.GetProperty("gauge").GetBoolean();
        Publish();
    }

    public JsonElement Write() => JsonSerializer.SerializeToElement(new { count = _count, gauge = _fitted });

    private Message? Add(AddTally command)
    {
        if (_count + command.Count > Full)
            return new("test-panels.full", MessageArgument.Number("count", Full));

        _count += command.Count;
        Publish();
        return null;
    }

    private Message? Fit(FitGauge command)
    {
        _fitted = command.Fitted;
        Publish();
        return null;
    }

    private void Publish() => _context.Publish(new TallyState(_count, _fitted));
}
