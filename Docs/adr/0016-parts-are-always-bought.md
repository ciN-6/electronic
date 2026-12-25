# Parts are always bought; no tech hands any out

Every copy of a part in the inventory was bought in the Shop. A tech no longer adds a batch to the inventory: it pays its money when it unlocks, and the player buys with it what its explanation has them place. This supersedes the second paragraph of ADR-0013.

So that the player can buy what a tech needs before it completes, each entry of a tech's `unlockedParts` says when it goes on sale: as soon as the tech unlocks, or once it is completed. One list still holds everything a tech puts on sale, as ADR-0013 wanted for grades. The Instruction panel offers to buy in one go what the main build lacks of the tech's parts to place, so a career starts without copying a list into the Shop.

The first three techs of the core mod existed to hand out parts one at a time, each unlocked by placing a part from the previous batch. With no batch left, they merge with the bus monitor into a single first tech, `core.hard-wired-nop`, whose validation is the first thing in the game that can show whether the build works, and the `partPlaced` unlock condition leaves the contract: a tech unlocks only on another tech succeeded.

## Considered options

- **A free starter kit, then buying**: the first minutes need no Shop, but money means nothing until the kit runs out, and the player never chooses a grade for the parts they start with.
- **A part placed from the hand buys it**: no list to copy, but the spending is hidden and an undo would have to refund it.
- **A separate list of parts on sale at unlock**: the old batch without its counts; two lists that say the same thing with a different timing.

## Consequences

- Money has a meaning from the first minute: each tech's money is meant to cover what its explanation has the player place, a rule for writing techs that the game does not enforce, since money can go into debt.
- A validation that supplies inputs through a part, such as a chip or a drive, has the player buy that part and fills it; it hands nothing out.
- Before the first `v*` tag, careers saved with the old techs and batches are not migrated.
