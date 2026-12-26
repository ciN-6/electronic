using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Styling;
using Electronic.Contract.Panels;

namespace Core.Panels.Shared;

/// <summary>What the panels of <c>core</c> look like, in the roles of the Palette only (ADR-0027).</summary>
internal static class PanelLook
{
    /// <summary>A line of a list: framed while its part is in hand, lit under the pointer.</summary>
    public const string Row = "part-row";

    /// <summary>On a <see cref="Row"/> whose part is in the player's hand.</summary>
    public const string InHand = "in-hand";

    /// <summary>On a <see cref="Row"/> whose part a link of an explanation names.</summary>
    public const string Pointed = "pointed";

    public static Style[] RowStyles() =>
    [
        new(row => row.OfType<Border>().Class(Row))
        {
            Setters =
            {
                new Setter(Border.PaddingProperty, new Thickness(8, 6)),
                new Setter(Border.BorderThicknessProperty, new Thickness(2)),
                new Setter(Border.BorderBrushProperty, Brushes.Transparent),
                new Setter(Border.BackgroundProperty, Brushes.Transparent),
            },
        },
        new(row => row.OfType<Border>().Class(Row).Class(":pointerover"))
        {
            Setters = { new Setter(Border.BackgroundProperty, new DynamicResourceExtension(PaletteRoles.SubtleBorder)) },
        },
        new(row => row.OfType<Border>().Class(Row).Class(Pointed))
        {
            Setters = { new Setter(Border.BackgroundProperty, new DynamicResourceExtension(PaletteRoles.SubtleBorder)) },
        },
        new(row => row.OfType<Border>().Class(Row).Class(InHand))
        {
            Setters = { new Setter(Border.BorderBrushProperty, new DynamicResourceExtension(PaletteRoles.Accent)) },
        },
    ];

    /// <summary>A text in a role of the Palette.</summary>
    public static TextBlock Text(string role = PaletteRoles.Text)
    {
        var text = new TextBlock { TextWrapping = TextWrapping.Wrap };
        Paint(text, role);
        return text;
    }

    public static void Paint(TextBlock text, string role) =>
        text[!TextBlock.ForegroundProperty] = new DynamicResourceExtension(role);

    /// <summary>A text said beside the point, such as why a list is empty.</summary>
    public static TextBlock Aside()
    {
        var text = Text();
        text.Opacity = 0.7;
        text.FontSize = 13;
        return text;
    }
}
