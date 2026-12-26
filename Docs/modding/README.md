# Making a mod

This guide is for someone who makes a mod with the program alone, without its source repository. It starts with how to lay out the files of a mod; more will come.

A mod adds things to the workbench, such as parts, or changes those of another mod. The game itself is one, `core`. The example here, `better-leds`, adds a green LED.

## Two folders

- **The sources**: what you write. You choose how to arrange them; the convention below is the one `core` follows.
- **The installed mod**: what the program reads. Its layout is fixed.

A build turns the first into the second. A mod with no code needs no build: write it directly as an installed mod.

## The sources

```text
better-leds/
  mod.json                      the manifest
  lang/
    en.json                     the texts, by language
  BetterLeds/                   the code, one C# project
    BetterLeds.csproj
    BetterLedsMod.cs            the class of the mod
    Parts/
      LedGreen/                 one folder for each part
        LedGreen.cs             its class
        led-green.part.json     its data
```

**One folder for each part, with its classes and its data.** Everything that makes the part is then in one place.

- **Name the folder after the part**, or after what its parts have in common when it holds several, and let the namespace follow it: `BetterLeds.Parts.LedGreen`.
- **Name the data `<id>.part.json`.** The id is what comes before the first dot: lowercase letters, digits and hyphens.
- **Parts that differ only by a value or a colour share a folder.** Two resistors are one `Resistor/` folder, with one class file and a data file for each.
- **A part may have no class.** The program draws its package by itself; a class is for drawing over it, giving light or having a chip.
- **Texts stay in `lang/`**, for all parts together, so that a translator has one file to open.

### The manifest

`mod.json` says who the mod is. Its `id` is also the name of its installed folder.

```json
{
  "id": "better-leds",
  "name": "Better LEDs",
  "version": "1.0.0",
  "host": "0.3.0",
  "assembly": "BetterLeds.dll",
  "class": "BetterLeds.BetterLedsMod"
}
```

`host` is the version of the contract `Electronic.Contract` you build against. `assembly` and `class` go together, and a mod with no code has neither. An unknown field refuses the mod.

The class of the mod registers what the mod gives in code. Parts come from their data files, so here it has nothing to do:

```csharp
using Electronic.Contract;

namespace BetterLeds;

public sealed class BetterLedsMod : IModClass
{
    public void Register(IModRegistry registry)
    {
    }
}
```

### A part

The data, `Parts/LedGreen/led-green.part.json`, names the class with its namespace:

```json
{
  "package": { "kind": "two-lead", "maxSpan": 4 },
  "class": "BetterLeds.Parts.LedGreen.LedGreen",
  "pins": ["A", "K"],
  "price": 0.25,
  "oneWayElements": {
    "light": {
      "anode": 1, "cathode": 2, "thresholdVolts": 2.1, "ohms": 10, "maxAmperes": 0.030,
      "light": { "litAmperes": 0.001, "fullAmperes": 0.010 }
    }
  }
}
```

The class, `Parts/LedGreen/LedGreen.cs`, beside it:

```csharp
using Electronic.Contract;

namespace BetterLeds.Parts.LedGreen;

public sealed class LedGreen : IPart
{
    private static readonly PaintColor Dome = new(0x14, 0x6A, 0x2A);

    private static readonly PaintColor Glow = new(0x40, 0xF0, 0x60);

    public void Draw(IPainter painter) =>
        painter.Ellipse(Centre(painter), 100, 100, Dome);

    // Called while the power is on; the brightness comes from "light" in the data.
    public void DrawLight(IPainter painter)
    {
        var brightness = Math.Clamp(painter.Elements[0].Brightness, 0, 1);
        painter.Ellipse(Centre(painter), 180, 180, Glow.WithAlpha((byte)(0xC0 * brightness)));
    }

    private static PaintPoint Centre(IPainter painter)
    {
        var (anode, cathode) = (painter.Pins[0], painter.Pins[1]);
        return new((anode.X + cathode.X) / 2, (anode.Y + cathode.Y) / 2);
    }
}
```

Its name is found by its id, in `lang/en.json`:

```json
{
  "part.led-green": "LED, green"
}
```

## The installed mod

```text
better-leds/
  mod.json
  BetterLeds.dll
  parts/
    led-green.part.json
  lang/
    en.json
```

**Every data file of a part goes directly in `parts/`.** The program reads the files of that folder and does not look into folders below it: a part left in `parts/LedGreen/` is not loaded, and the log only says that `parts/LedGreen` was ignored. The folders of the sources are for you; the build flattens them.

- **What follows the first dot does not count**: `led-green.part.json` and `led-green.json` give the same id. Install the file under either name, but not both: two files with the same id refuse the mod.
- **A file with the id of a part of another mod changes that part** instead of adding one. For yours to win, load after that mod: `"loadAfter": ["core"]` in the manifest.

### Let the build do it

This `BetterLeds.csproj` compiles the mod, then lays it out in `installed/better-leds/`, beside `BetterLeds/`:

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <!-- The folder of the program, where Electronic.Contract.dll is. -->
    <Program>C:/Games/Electronic</Program>
    <Installed>$(MSBuildProjectDirectory)/../installed/better-leds</Installed>
  </PropertyGroup>

  <ItemGroup>
    <!-- Private="false": the program brings its contract, so the mod does not carry a copy. -->
    <Reference Include="Electronic.Contract" HintPath="$(Program)/Electronic.Contract.dll" Private="false" />
  </ItemGroup>

  <Target Name="InstallMod" AfterTargets="Build">
    <ItemGroup>
      <PartData Include="Parts/**/*.part.json" />
      <Text Include="../lang/**/*" />
    </ItemGroup>
    <RemoveDir Directories="$(Installed)" />
    <Copy SourceFiles="../mod.json;$(TargetPath)" DestinationFolder="$(Installed)" />
    <Copy SourceFiles="@(PartData)" DestinationFolder="$(Installed)/parts" />
    <Copy SourceFiles="@(Text)" DestinationFolder="$(Installed)/lang/%(RecursiveDir)" />
  </Target>

</Project>
```

`Copy` with one destination folder is what flattens the parts. Two parts with the same file name would overwrite each other there without a word, so give each its own id. `RemoveDir` empties `installed/better-leds/` first, so that a part you rename leaves nothing behind.

### Where it goes

Copy `installed/better-leds/` into the `mods/` folder of the player:

| System | Folder |
|---|---|
| Windows | `%APPDATA%\electronic\mods\` |
| Linux | `~/.config/electronic/mods/` |
| macOS | `~/Library/Application Support/electronic/mods/` |

Do not put it in the `mods/` folder beside the program: that one belongs to the mods shipped with it, and an update replaces it.

Then start a new game and tick the mod. In the Sandbox every part is there from the start; in the Career, a part is on sale only once a tech unlocks it. If it is refused, `log.txt`, beside the `mods/` folder of the player, names the file and the reason.
