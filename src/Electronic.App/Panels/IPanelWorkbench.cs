using Avalonia.Controls;
using Avalonia.Input;
using Electronic.Contract;

namespace Electronic.App.Panels;

/// <summary>What the panels ask of the screen around them.</summary>
internal interface IPanelWorkbench
{
    PartCopy? InHand { get; }

    /// <summary>The part a link of an explanation under the pointer names.</summary>
    string? PointedPart { get; }

    void Send(object command);

    Control DrawPart(string partId);

    /// <summary>An explanation laid out, whose links point at the workbench.</summary>
    /// <param name="markdown">Its text; null when no mod brings it.</param>
    Control Explanation(string document, string? markdown);

    void TakeInHand(PartCopy copy, PointerPressedEventArgs? pressed);

    void ShowOnWorkbench(int partId);
}
