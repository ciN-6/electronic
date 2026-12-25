# Unlocked parts go on sale when a tech completes

A tech lists the parts it unlocks, each at a grade: `"unlockedParts": [ { "part": "core.cable-8" }, { "part": "core.clock-module", "grade": "fast" } ]`, where leaving the grade out means the part's lowest. They go on sale in the Shop once the tech is **completed**, that is once a tech that follows it in the tech tree has unlocked. Every part has at least one grade, a part that declares none getting a single `standard` grade at its price, so what is unlocked and sold is always a part at a grade, and a better grade is unlocked like any part. Outside the Shop a part at any grade is still that part: parts to place count every grade, and a grade a mod drops does not turn copies into ghost parts.

A part a tech hands out in its batch still goes on sale, at its lowest grade, as soon as the tech unlocks: whatever the player can place they can buy again. Otherwise a part that burns out before its tech completes, such as the Arduino during the bus monitor, could not be replaced, and the tech it is needed to complete would never complete. So a tech hands out what its explanation has the player place, and puts in `unlockedParts` what the player may buy once they have moved on, such as cables.

## Considered options

- **Sales open when the tech unlocks**, for every part, as the game did: a better grade went on sale when its tech unlocked, and a tech could not put a part on sale without handing out copies of it.
- **Only unlocked parts go on sale, the batch none**: a part burnt out before its tech completes could not be replaced, and the career would be stuck.
- **Sales open when the tech succeeds**: a tech without a validation, such as the first ones of the core mod, never succeeds, so its parts would never go on sale.
- **Two lists, parts and better grades**: two ways to say the same thing, once every part has a grade.

## Consequences

- The last tech of a tree never completes, so what it unlocks only goes on sale once a mod adds a tech after it. In the core mod this takes the clock module's fast grade, which `core.assembly` unlocks, off sale until a tech follows it.
- A grade a tech unlocks for a part with no such grade is refused when the mod loads.
