using Electronic.Contract;
using Electronic.Host.Builds;
using Electronic.Host.Logic;

namespace Electronic.App.Workbenches;

/// <summary>
/// What the gestures share: the build as last seen, the hand, the selection, the camera, and the way to the logic. It holds
/// state; what the player does with it is each gesture's.
/// </summary>
internal sealed class WorkbenchState
{
    private readonly ILogicChannels _channels;
    private readonly Action<Message> _refuse;
    private long _number;
    private long _version = -1;
    private int _lastId;

    public WorkbenchState(ILogicChannels channels, IReadOnlyCollection<PartData> parts, Action<Message> refuse)
    {
        _channels = channels;
        _refuse = refuse;
        Parts = parts.ToDictionary(part => part.Id, StringComparer.Ordinal);
        Wire = parts.FirstOrDefault(part => part.Package is WirePackage);
    }

    public IReadOnlyDictionary<string, PartData> Parts { get; }

    /// <summary>What a drag from hole to hole lays: the first wire among the parts.</summary>
    public PartData? Wire { get; }

    public WorkbenchLayout Layout { get; private set; } = WorkbenchLayout.Empty;

    public Hand Hand { get; } = new();

    public Selection Selection { get; } = new();

    public Camera Camera { get; } = new();

    /// <summary>What a panel points at, until the player presses on the workbench.</summary>
    public Pointing? PointedAt { get; set; }

    /// <summary>What the link under the pointer names, which is shown instead while it is.</summary>
    public Pointing? Hovering { get; set; }

    /// <summary>The id the next part would likely take, which gives a wire in preview its colour.</summary>
    public int NextId => _lastId + 1;

    /// <returns>Whether the build changed.</returns>
    public bool Show(BuildState build)
    {
        if (build.Version == _version)
            return false;

        _version = build.Version;
        foreach (var part in build.Parts)
            _lastId = Math.Max(_lastId, part.Id);
        foreach (var wire in build.Wires)
            _lastId = Math.Max(_lastId, wire.Id);
        Layout = WorkbenchLayout.Of(build, Parts);
        if (Selection.Item is { } item && !Exists(item))
            Selection.Item = null;
        if (Hand.FirstEnd is { } first && Layout.PointOf(first.Point) is null)
            Hand.FirstEnd = null;
        return true;
    }

    public void Send(Func<long, Command> command) => _channels.Send(command(++_number));

    /// <summary>Says why the view itself does not do what was asked.</summary>
    public void Refuse(Message reason) => _refuse(reason);

    /// <summary>Removes a part or a wire of the build.</summary>
    public void Remove(WorkbenchItem item)
    {
        Send(number => new RemoveItem(number, item.Id));
        if (Selection.Item == item)
            Selection.Item = null;
    }

    private bool Exists(WorkbenchItem item) =>
        item.IsWire ? Layout.Wires.Any(wire => wire.Wire.Id == item.Id) : Layout.Part(item.Id) is not null;
}
