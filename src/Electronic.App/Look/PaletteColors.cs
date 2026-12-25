using Avalonia.Media;

namespace Electronic.App.Look;

/// <summary>The colour of every role in the Atelier Palette.</summary>
/// <remarks>Brought over from PaletteColors.cs in V1 (6502-builder, c25b817).</remarks>
internal static class PaletteColors
{
    public static IReadOnlyDictionary<PaletteRole, Color> Atelier { get; } = new Dictionary<PaletteRole, Color>
    {
        [PaletteRole.PanelBackground] = Color.Parse("#212224"),
        [PaletteRole.SubtleBorder] = Color.Parse("#43454A"),
        [PaletteRole.FrameStroke] = Color.Parse("#84878E"),
        [PaletteRole.Accent] = Color.Parse("#E0C060"),
        [PaletteRole.Text] = Color.Parse("#E6E4DC"),
        [PaletteRole.TroubleBackground] = Color.Parse("#33191A"),
        [PaletteRole.TroubleFrame] = Color.Parse("#D9655B"),
        [PaletteRole.TroubleText] = Color.Parse("#F08070"),
    };
}
