namespace Electronic.Contract.Panels;

/// <summary>
/// The colours a panel paints with, by the key of their brush among the resources of the application, to be bound as a
/// dynamic resource. A mod adds no role (ADR-0027).
/// </summary>
public static class PaletteRoles
{
    public const string PanelBackground = "PanelBackgroundBrush";
    public const string SubtleBorder = "SubtleBorderBrush";
    public const string FrameStroke = "FrameStrokeBrush";
    public const string Accent = "AccentBrush";
    public const string Text = "TextBrush";
    public const string TroubleBackground = "TroubleBackgroundBrush";
    public const string TroubleFrame = "TroubleFrameBrush";
    public const string TroubleText = "TroubleTextBrush";

    public static IReadOnlyList<string> All { get; } =
        [PanelBackground, SubtleBorder, FrameStroke, Accent, Text, TroubleBackground, TroubleFrame, TroubleText];
}
