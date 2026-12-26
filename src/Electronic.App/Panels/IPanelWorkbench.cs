using Avalonia.Controls;
using Avalonia.Input;
using Electronic.Contract;

namespace Electronic.App.Panels;

/// <summary>What the panels ask of the screen around them.</summary>
internal interface IPanelWorkbench
{
    PartCopy? InHand { get; }

    void Send(object command);

    Control DrawPart(string partId);

    void TakeInHand(PartCopy copy, PointerPressedEventArgs? pressed);

    void ShowOnWorkbench(int partId);
}
