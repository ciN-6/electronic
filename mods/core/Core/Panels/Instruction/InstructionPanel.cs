using Core.Contract;
using Electronic.Contract;
using Electronic.Contract.Panels;
using Avalonia.Controls;

namespace Core.Panels.Instruction;

/// <summary>
/// The Instruction panel: the explanation of the tech the player chose among those unlocked, and above it, always in
/// sight, how far they are with it.
/// </summary>
/// <remarks>Brought over from InstructionPanelView.axaml and InstructionPanelViewModel.cs in V1 (6502-builder, c25b817).</remarks>
public sealed class InstructionPanel : IPanel
{
    public string TitleKey => "core.panel.instruction";

    public DrawerSide DefaultDrawer => DrawerSide.Right;

    public bool ScrollsItself => true;

    public bool IsAvailable(IPlaythroughState state) => state.Find<CareerState>() is not null;

    public Control CreateView(IPanelContext context) => new InstructionView(context);
}
