using Avalonia.Controls;
using Avalonia.Input;

namespace Electronic.App;

/// <summary>A button of a message: what it says, and what choosing it does once the message is gone.</summary>
internal sealed record MessageChoice(string Label, Action? Chosen = null);

/// <summary>A message laid over a screen: its text and one or two buttons.</summary>
internal sealed partial class MessagePanel : UserControl
{
    private MessageChoice? _safe;
    private MessageChoice? _other;
    private bool _onOther;

    public MessagePanel()
    {
        InitializeComponent();
        SafeChoice.Click += (_, _) => Choose(_safe);
        OtherChoice.Click += (_, _) => Choose(_other);
    }

    public event Action? Closed;

    public void Show(string text, MessageChoice safe, MessageChoice? other)
    {
        (_safe, _other) = (safe, other);
        MessageText.Text = text;
        SafeChoice.Content = safe.Label;
        OtherChoice.Content = other?.Label;
        OtherChoice.IsVisible = other is not null;
        IsVisible = true;
        Select(other: false);
    }

    /// <summary>The arrows and Tab move between the buttons, Enter chooses one, Escape the safe one.</summary>
    public void Press(Key key)
    {
        switch (key)
        {
            case Key.Left or Key.Up:
                Select(other: false);
                break;
            case Key.Right or Key.Down:
                Select(_other is not null);
                break;
            case Key.Tab:
                Select(!_onOther && _other is not null);
                break;
            case Key.Enter or Key.Space:
                Choose(_onOther ? _other : _safe);
                break;
            case Key.Escape:
                Choose(_safe);
                break;
        }
    }

    // The focus too: a text box under the message must not be typed in.
    private void Select(bool other)
    {
        _onOther = other;
        SafeChoice.Classes.Set("selected", !other);
        OtherChoice.Classes.Set("selected", other);
        (other ? OtherChoice : SafeChoice).Focus();
    }

    private void Choose(MessageChoice? choice)
    {
        IsVisible = false;
        Closed?.Invoke();
        choice?.Chosen?.Invoke();
    }
}
