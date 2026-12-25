namespace Electronic.Host.Mods;

/// <summary>Which mods load and in which order, given the faults found so far.</summary>
internal sealed class LoadPlan
{
    private readonly Dictionary<string, ModCandidate> _installed;
    private readonly Dictionary<ModCandidate, ModFault> _own = [];
    private readonly HashSet<ModCandidate> _out = [];

    private LoadPlan(IReadOnlyList<ModCandidate> mods)
    {
        // A shipped mod comes first in the list: it is the one that bears its id.
        _installed = mods.GroupBy(mod => mod.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
    }

    public List<ModCandidate> Order { get; private set; } = [];

    public Dictionary<ModCandidate, ModFault> Refused { get; } = [];

    /// <param name="failed">The faults of earlier attempts to load.</param>
    public static LoadPlan Make(IReadOnlyList<ModCandidate> mods, IReadOnlyDictionary<ModCandidate, ModFault> failed)
    {
        var plan = new LoadPlan(mods);
        foreach (var mod in mods)
        {
            if ((mod.Fault ?? failed.GetValueOrDefault(mod)) is { } fault)
                plan._own[mod] = fault;
            if (plan._own.ContainsKey(mod) || mod.AssemblyFault is not null)
                plan._out.Add(mod);
        }

        // Other faults first, so that a mod refused for one does not make a circle.
        plan.Cascade(mods);
        plan.RefuseCircles();
        plan.Cascade(mods);
        while (true)
        {
            plan.Order = plan.Sort();
            if (!plan.RefuseTakenName())
                break;
            plan.Cascade(mods);
        }

        plan.Explain(mods);
        return plan;
    }

    private IEnumerable<ModCandidate> Remaining =>
        _installed.Values.Where(mod => !_out.Contains(mod)).OrderBy(mod => mod.Id, StringComparer.Ordinal);

    private bool Missing(string id) => !_installed.ContainsKey(id);

    private bool Refusing(string id) => _installed.TryGetValue(id, out var other) && _out.Contains(other);

    private bool Incompatible(string id, ModVersion asked) =>
        _installed.TryGetValue(id, out var other) && !_out.Contains(other) && !other.Manifest!.AskedOn.Accepts(asked);

    private bool HasFaultyDependency(ModCandidate mod) =>
        mod.Manifest?.Dependencies.Any(d => Missing(d.Key) || Refusing(d.Key) || Incompatible(d.Key, d.Value)) == true;

    private void Cascade(IReadOnlyList<ModCandidate> mods)
    {
        while (mods.Where(mod => !_out.Contains(mod) && HasFaultyDependency(mod)).ToList() is { Count: > 0 } found)
            _out.UnionWith(found);
    }

    /// <summary>The ids a mod loads after: its dependencies, and those of loadAfter that are there.</summary>
    private IEnumerable<string> After(ModCandidate mod) =>
        mod.Manifest!.Dependencies.Keys.Concat(mod.Manifest.LoadAfter)
            .Where(id => _installed.TryGetValue(id, out var other) && !_out.Contains(other));

    private void RefuseCircles()
    {
        var reached = Remaining.ToDictionary(mod => mod.Id, Reached, StringComparer.Ordinal);
        var circles = Remaining.Where(mod => reached[mod.Id].Contains(mod.Id)).ToList();
        foreach (var mod in circles)
        {
            var members = circles.Select(other => other.Id)
                .Where(id => reached[mod.Id].Contains(id) && reached[id].Contains(mod.Id));
            _own[mod] = new(mod.Id, ModMessages.Circle(members), Path.Combine(mod.Folder, ModManifest.FileName));
        }

        _out.UnionWith(circles);
    }

    private HashSet<string> Reached(ModCandidate start)
    {
        var reached = new HashSet<string>(StringComparer.Ordinal);
        var next = new Stack<string>(After(start));
        while (next.TryPop(out var id))
        {
            if (reached.Add(id))
            {
                foreach (var other in After(_installed[id]))
                    next.Push(other);
            }
        }

        return reached;
    }

    /// <summary>Each mod after those it names, the smallest id first among those ready.</summary>
    private List<ModCandidate> Sort()
    {
        var waiting = Remaining.ToList();
        var placed = new HashSet<string>(StringComparer.Ordinal);
        var order = new List<ModCandidate>(waiting.Count);
        while (waiting.Count > 0)
        {
            var next = waiting.First(mod => After(mod).All(placed.Contains));
            waiting.Remove(next);
            placed.Add(next.Id);
            order.Add(next);
        }

        return order;
    }

    /// <summary>Shipped mods have an assembly name before the player's, then the first loaded has it.</summary>
    private bool RefuseTakenName()
    {
        var owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var mod in Order.OrderByDescending(mod => mod.Shipped))
        {
            foreach (var assembly in new[] { mod.ContractAssembly, mod.PrivateAssembly }.OfType<AssemblyFile>())
            {
                if (!owners.TryAdd(assembly.Name, mod.Id) && owners[assembly.Name] != mod.Id)
                {
                    _own[mod] = new(mod.Id, ModMessages.NameTaken(assembly.Name, owners[assembly.Name]), assembly.Path);
                    _out.Add(mod);
                    return true;
                }
            }
        }

        return false;
    }

    private void Explain(IReadOnlyList<ModCandidate> mods)
    {
        foreach (var mod in mods.Where(mod => _out.Contains(mod) || _installed[mod.Id] != mod))
        {
            if (_own.TryGetValue(mod, out var fault))
                Refused[mod] = fault;
            else if (HasFaultyDependency(mod))
            {
                var asked = mod.Manifest!.Dependencies.OrderBy(d => d.Key, StringComparer.Ordinal).ToList();
                Refused[mod] = new(mod.Id, ModMessages.Dependencies(
                    asked.Select(d => d.Key).Where(Missing),
                    asked.Select(d => d.Key).Where(Refusing),
                    asked.Where(d => Incompatible(d.Key, d.Value)).Select(d => d.Key)),
                    Path.Combine(mod.Folder, ModManifest.FileName));
            }
            else
                Refused[mod] = mod.AssemblyFault!;
        }
    }
}
