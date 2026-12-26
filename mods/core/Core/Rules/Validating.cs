using Core.Contract;
using Electronic.Contract;

namespace Core.Rules;

/// <summary>
/// Runs on the powered main build the validations that unlocked techs still need. It names no validation and no part: each
/// validation says which part it reads.
/// </summary>
internal sealed class Validating(
    IPlaythroughContext context, IReadOnlyDictionary<string, PartData> parts,
    IReadOnlyDictionary<string, IValidation> validations, Action raised)
{
    // By validation id; each has one run, or one for each copy of its interface part.
    private readonly SortedDictionary<string, List<ValidationRun>> _runs = new(StringComparer.Ordinal);
    private PendingCondition[] _pending = [];

    /// <summary>Every condition still unmet, by tech then validation.</summary>
    public IReadOnlyList<PendingCondition> Pending => _pending;

    /// <summary>The host dropped every watch: the power went off, or the build changed.</summary>
    public void Forget() => _runs.Clear();

    /// <summary>
    /// Takes what is still needed: stops the validations no condition waits for and, the power on, starts those that are
    /// not running. The others keep their trial.
    /// </summary>
    public void Need(IEnumerable<(string Tech, SuccessCondition Condition)> unmet, bool powered)
    {
        _pending =
        [
            .. unmet.Where(each => validations.ContainsKey(each.Condition.ValidationId))
                .Select(each => new PendingCondition(each.Tech, each.Condition, validations[each.Condition.ValidationId])),
        ];
        var needed = _pending.GroupBy(pending => pending.Condition.ValidationId)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);

        foreach (var (id, runs) in _runs.ToArray())
        {
            if (needed.TryGetValue(id, out var conditions))
            {
                runs.ForEach(run => run.Conditions = conditions);
                continue;
            }

            runs.ForEach(run => run.Watch?.Drop());
            _runs.Remove(id);
        }

        if (!powered)
            return;

        foreach (var (id, conditions) in needed.OrderBy(each => each.Key, StringComparer.Ordinal))
        {
            if (!_runs.ContainsKey(id))
                Start(id, conditions);
        }
    }

    public TrialState State(PendingCondition pending)
    {
        var id = pending.Condition.ValidationId;
        var runs = _runs.GetValueOrDefault(id) ?? [];
        // With a judge for each copy, the trial furthest along.
        return new(
            pending.Tech, id, pending.Condition.Metric, pending.Condition.Threshold,
            runs.Count == 0 ? 0 : runs.Max(run => run.WorkUnits), validations[id].TrialLength,
            runs.Count > 0, runs.Exists(run => run.IsOpen));
    }

    private void Start(string id, PendingCondition[] conditions)
    {
        var validation = validations[id];
        int[] copies =
        [
            .. context.Build.Parts
                .Where(part => part.Copy.PartId == validation.InterfacePart && parts[part.Copy.PartId].Pins.Count > 0)
                .Select(part => part.Id),
        ];
        if (copies.Length == 0)
            return;

        var runs = new List<ValidationRun>();
        _runs.Add(id, runs);
        foreach (var watched in validation.WatchesEveryCopy ? [copies] : copies.Select(copy => new[] { copy }))
        {
            var run = new ValidationRun(validation, raised) { Conditions = conditions };
            runs.Add(run);
            run.Watch = context.Watch(run, watched);
        }
    }
}
