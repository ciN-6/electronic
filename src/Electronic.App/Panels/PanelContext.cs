using Avalonia.Controls;
using Avalonia.Input;
using Electronic.Contract;
using Electronic.Contract.Panels;

namespace Electronic.App.Panels;

/// <summary>What one view of a panel is given. A panel made again gets a new one, and the old one says nothing more.</summary>
internal sealed class PanelContext(PanelDesk desk, PanelHost host) : IPanelContext
{
    private bool _stateDue;
    private bool _handDue;
    private bool _pointedDue;
    private bool _forgotten;

    public IPlaythroughState State => desk.State!;

    public event Action? StateChanged;

    public event Action? HandChanged;

    public Control Explanation(string document) => LayOut(document, null);

    public Control Explanation(string document, ExplanationSections sections)
    {
        ArgumentNullException.ThrowIfNull(sections);
        return LayOut(document, sections);
    }

    private Control LayOut(string document, ExplanationSections? sections)
    {
        ArgumentNullException.ThrowIfNull(document);
        return desk.Workbench.Explanation(document, desk.Document(document), sections);
    }

    public PartCopy? InHand => desk.Workbench.InHand;

    public string? PointedPart => desk.Workbench.PointedPart;

    public event Action? PointedPartChanged;

    public void Send(object command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (!_forgotten)
            desk.Workbench.Send(command);
    }

    public string Text(Message message) => desk.Text(message);

    public IReadOnlyList<ModItem<T>> Items<T>(ExtensionPoint<T> point) => desk.Items(point);

    public Control DrawPart(string partId) => desk.Workbench.DrawPart(partId);

    public void TakeInHand(PartCopy copy, PointerPressedEventArgs? pressed = null)
    {
        ArgumentNullException.ThrowIfNull(copy);
        if (!_forgotten)
            desk.Workbench.TakeInHand(copy, pressed);
    }

    public void ShowOnWorkbench(int partId)
    {
        if (!_forgotten)
            desk.Workbench.ShowOnWorkbench(partId);
    }

    public void StateMoved() => _stateDue = true;

    public void HandMoved() => _handDue = true;

    public void PointedMoved() => _pointedDue = true;

    /// <summary>Raises what is due, which only a panel on screen hears.</summary>
    public void Catch()
    {
        if (_stateDue)
        {
            _stateDue = false;
            Raise(StateChanged);
        }

        if (_handDue)
        {
            _handDue = false;
            Raise(HandChanged);
        }

        if (_pointedDue)
        {
            _pointedDue = false;
            Raise(PointedPartChanged);
        }
    }

    public void Forget()
    {
        _forgotten = true;
        StateChanged = null;
        HandChanged = null;
        PointedPartChanged = null;
    }

    private void Raise(Action? handlers)
    {
        if (handlers is null || _forgotten)
            return;

        try
        {
            handlers();
        }
        catch (Exception error)
        {
            desk.Fail(host, error);
        }
    }
}
