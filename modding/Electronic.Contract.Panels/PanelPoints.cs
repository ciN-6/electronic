namespace Electronic.Contract.Panels;

/// <summary>The extension points of the panels contract. The program opens them.</summary>
public static class PanelPoints
{
    /// <summary>Code only. The id of an item is the id of the panel, which the save of its place keeps.</summary>
    public static readonly ExtensionPoint<IPanel> Panels = new("panels");
}
