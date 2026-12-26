using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Electronic.Contract;
using Electronic.Contract.Panels;

namespace Electronic.App.Panels;

/// <summary>
/// The place of one panel, which moves with its tab: its view, made when first shown and kept, or what it threw and a
/// button that makes it again.
/// </summary>
internal sealed class PanelHost : Decorator
{
    private readonly PanelDesk _desk;
    private PanelContext? _context;

    public PanelHost(PanelDesk desk, string id, IPanel panel)
    {
        _desk = desk;
        Id = id;
        Panel = panel;
        Name = $"panel-{id}";
    }

    public string Id { get; }

    public IPanel Panel { get; }

    /// <summary>The control the panel made; null before, or since it failed.</summary>
    public Control? View { get; private set; }

    public bool HasFailed { get; private set; }

    public PanelContext? Context => _context;

    /// <summary>Makes the view if there is none, then tells it what changed while it was not shown.</summary>
    public void Show()
    {
        if (HasFailed)
            return;

        if (View is null)
        {
            var context = _context = _desk.NewContext(this);
            try
            {
                var view = Panel.CreateView(context);
                var scrolls = Panel.ScrollsItself;
                // It may have failed while it was made.
                if (HasFailed)
                    return;

                View = view;
                Child = scrolls ? view : new ScrollViewer
                {
                    HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
                    Content = view,
                };
            }
            catch (Exception error)
            {
                _desk.Fail(this, error);
                return;
            }
        }

        _context!.Catch();
    }

    public void Fail(Exception error)
    {
        HasFailed = true;
        View = null;
        _context?.Forget();
        _context = null;

        var again = new Button { Name = $"again-{Id}", Classes = { "bar" }, Content = _desk.Text(new("app.panel-again")), Focusable = false };
        again.Click += (_, _) => Remake();
        var words = new TextBlock
        {
            Name = $"error-{Id}",
            Text = _desk.Text(new(
                "app.panel-failed", MessageArgument.Raw("mod", _desk.ModName(Panel)),
                MessageArgument.Raw("type", error.GetType().Name), MessageArgument.Raw("message", error.Message))),
        };
        Child = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Left,
            Children = { new Border { Classes = { "notice" }, Child = words }, again },
            Margin = new(8),
        };
        again.HorizontalAlignment = HorizontalAlignment.Left;
        again.Margin = new(16, 0);
    }

    private void Remake()
    {
        HasFailed = false;
        Child = null;
        _desk.Remade(this);
    }

    // A panel that throws while it is laid out: the layout pass goes on, and the view is swapped after it.
    protected override Size MeasureOverride(Size availableSize)
    {
        try
        {
            return base.MeasureOverride(availableSize);
        }
        catch (Exception error) when (!HasFailed)
        {
            Dispatcher.UIThread.Post(() => _desk.Fail(this, error));
            return default;
        }
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        try
        {
            return base.ArrangeOverride(finalSize);
        }
        catch (Exception error) when (!HasFailed)
        {
            Dispatcher.UIThread.Post(() => _desk.Fail(this, error));
            return finalSize;
        }
    }
}
