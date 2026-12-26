using Avalonia;
using Avalonia.Headless.XUnit;
using Electronic.App.Look;
using Electronic.Contract.Panels;

namespace Electronic.App.Tests;

/// <summary>The roles the panels contract names are those of the program's palette.</summary>
public sealed class PaletteRolesTests
{
    [AvaloniaFact]
    public void Every_role_of_the_contract_is_a_brush_of_the_application_and_none_is_missing()
    {
        Assert.Equal(Enum.GetNames<PaletteRole>().Select(role => $"{role}Brush"), PaletteRoles.All);
        Assert.All(PaletteRoles.All, key => Assert.True(Application.Current!.TryGetResource(key, null, out _)));
    }
}
