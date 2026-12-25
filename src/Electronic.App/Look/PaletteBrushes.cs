using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Electronic.App.Look;

/// <summary>One brush per role in the application's resources, under <c>&lt;Role&gt;Brush</c>.</summary>
/// <remarks>Brought over from PaletteBrushes.cs in V1 (6502-builder, c25b817).</remarks>
internal static class PaletteBrushes
{
    public static void Add(IResourceDictionary resources)
    {
        foreach (var (role, colour) in PaletteColors.Atelier)
            resources[$"{role}Brush"] = new ImmutableSolidColorBrush(colour);

        // A scroll bar's thumb in the colour of the frames.
        foreach (var key in new[] { "ScrollBarThumbFill", "ScrollBarPanningThumbBackground" })
            resources[key] = resources[$"{PaletteRole.FrameStroke}Brush"];
    }
}
