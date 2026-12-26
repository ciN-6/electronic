using Avalonia.Controls;
using Avalonia.Input;
using Electronic.Contract;
using Electronic.Contract.Panels;

namespace Core.Panels.Shared;

/// <summary>
/// The search field above a panel's list, with a cross that clears it, as Escape does. It never takes the focus by
/// itself, and keeps its text as long as the panel's view: until the playthrough closes.
/// </summary>
/// <remarks>Brought over from SearchBox.axaml in V1 (6502-builder, c25b817).</remarks>
internal sealed class SearchBox : TextBox
{
    public SearchBox(IPanelContext context)
    {
        Name = "search";
        PlaceholderText = context.Text(new("core.search"));
        var clear = new Button
        {
            Name = "search-clear",
            Content = "×",
            Padding = new(6, 0),
            BorderThickness = default,
            Focusable = false,
            IsVisible = false,
        };
        ToolTip.SetTip(clear, context.Text(new("core.search.clear")));
        clear.Click += (_, _) => Text = "";
        InnerRightContent = clear;
        PropertyChanged += (_, e) =>
        {
            if (e.Property != TextProperty)
                return;

            clear.IsVisible = !string.IsNullOrEmpty(Text);
            Typed?.Invoke();
        };
    }

    /// <summary>The text changed.</summary>
    public event Action? Typed;

    // Styled as the field it is.
    protected override Type StyleKeyOverride => typeof(TextBox);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !string.IsNullOrEmpty(Text))
        {
            Text = "";
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }
}
