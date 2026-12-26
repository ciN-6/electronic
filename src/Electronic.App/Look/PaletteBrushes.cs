using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Electronic.App.Look;

/// <summary>One brush per role in the application's resources, under <c>&lt;Role&gt;Brush</c>.</summary>
/// <remarks>Brought over from PaletteBrushes.cs in V1 (6502-builder, c25b817).</remarks>
internal static class PaletteBrushes
{
    /// <summary>
    /// Puts Avalonia's usual controls in the roles of the Palette, for what mods draw with them: the brushes its theme
    /// looks up, given again where the panels are.
    /// </summary>
    public static void AddControls(IResourceDictionary resources)
    {
        foreach (var (role, keys) in new (PaletteRole, string[])[]
        {
            (PaletteRole.Text,
            [
                "ButtonForeground", "ButtonForegroundPointerOver", "ButtonForegroundPressed", "TextControlForeground",
                "TextControlForegroundPointerOver", "TextControlForegroundFocused", "CheckBoxForegroundUnchecked",
                "CheckBoxForegroundChecked", "ComboBoxForeground", "ToggleButtonForeground", "MenuFlyoutItemForeground",
            ]),
            (PaletteRole.FrameStroke,
            [
                "ButtonBorderBrush", "ButtonBorderBrushPointerOver", "ButtonBorderBrushPressed", "TextControlBorderBrush",
                "TextControlBorderBrushPointerOver", "TextControlPlaceholderForeground", "ComboBoxBorderBrush",
                "ToggleButtonBorderBrush", "CheckBoxCheckBackgroundStrokeUnchecked", "MenuFlyoutPresenterBorderBrush",
            ]),
            (PaletteRole.SubtleBorder,
            [
                "ButtonBackgroundPointerOver", "ToggleButtonBackgroundPointerOver", "ComboBoxBackgroundPointerOver",
                "ListBoxItemBackgroundPointerOver", "MenuFlyoutItemBackgroundPointerOver",
            ]),
            (PaletteRole.PanelBackground,
            [
                "ButtonBackground", "TextControlBackground", "TextControlBackgroundPointerOver",
                "TextControlBackgroundFocused", "ComboBoxBackground", "ComboBoxDropDownBackground", "ToggleButtonBackground",
                "ToggleButtonForegroundChecked", "TextControlSelectionHighlightColorForeground", "MenuFlyoutPresenterBackground",
            ]),
            (PaletteRole.Accent,
            [
                "TextControlBorderBrushFocused", "TextControlSelectionHighlightColor", "ToggleButtonBackgroundChecked",
                "CheckBoxCheckBackgroundFillChecked", "ButtonBackgroundPressed",
            ]),
        })
        {
            var brush = new ImmutableSolidColorBrush(PaletteColors.Atelier[role]);
            foreach (var key in keys)
                resources[key] = brush;
        }
    }

    public static void Add(IResourceDictionary resources)
    {
        foreach (var (role, colour) in PaletteColors.Atelier)
            resources[$"{role}Brush"] = new ImmutableSolidColorBrush(colour);

        // A scroll bar's thumb in the colour of the frames.
        foreach (var key in new[] { "ScrollBarThumbFill", "ScrollBarPanningThumbBackground" })
            resources[key] = resources[$"{PaletteRole.FrameStroke}Brush"];
    }
}
