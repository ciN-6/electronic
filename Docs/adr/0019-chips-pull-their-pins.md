# A chip declares its pin groups, is woken, and pulls what it needs

A chip has one entry point in the simulation loop. It declares once which pin groups it has and what wakes it; the engine keeps the levels, the delays and the edges.

```csharp
public void Declare(IPinDeclarations pins)
{
    _inputs = pins.Group([1, 2], WakeOn.Change, delay: 18);
    _y = pins.Group([4]);
}
public void Wake(in Pins pins) => pins.Write(_y, pins.Read(_inputs) == 0b11 ? 0 : 1);
```

- **A pin group is read and written as one number**, however the player wired its pins. `Pins` is a `ref struct`, valid for one call: a chip cannot keep it, and nothing is allocated.
- **The chip says what wakes it, group by group**: any change, a rising or a falling edge, or nothing. The W65C02S is woken by the edges of PHI2 and by BE, never by its data bus. A chip may also ask to be woken after a time.
- **Delays are those of the datasheet**: the guaranteed maximum near 5 V, or the closest the datasheet gives. A chip is woken once its inputs have held still for their delay, or drives a group after one. A gate takes 18 ns, the EEPROM 150 ns, the RAM 55 ns.
- **A write lands at least 1 ns later.** At each instant the engine applies every change, then wakes the chips: all see the same state, in whatever order they are called.
- **The engine tells of an edge.** A chip asks whether a pin rose or fell at this instant. It could not work it out itself, since a read never says that a level is undefined (ADR-0018).
- **A chip never learns that a level is undefined.** It reads a 0 or a 1, noise at worst.
- **The chip goes to sleep itself**, and names the groups that wake it from sleep. The engine refuses if it still drives a pin. It still notes when the other groups last changed, so that a chip woken from sleep answers at the same instant as one that never slept.
- **A chip has one request to be woken after a time**: a new one takes the place of the last, so nothing piles up. A chip with two timers asks for the nearer. A control that moves wakes it too.
- **Each chip has its own random sequence**, from the seed and the part's id. A draw by one chip changes nothing for another.
- **A part that is only an analog element has no chip.** An LED is data: its threshold, its ohms, its maximum current, and a brightness taken from that current. Nothing runs for it in the loop.

## What was tried

A throwaway prototype ran a gate, both memories, V1's whole W65C02S with only its pin layer rewritten, and declared an LED as data ([branch `prototype/8-chip-contract`](https://github.com/ciN-6/electronic/tree/prototype/8-chip-contract/prototypes/chip-contract)). Nothing was allocated in the loop. Over 20 000 cycles and five wirings, three of them faulty or incomplete, the bus cycles were the same with and without grouping and sleep. It ran at about 1 MHz with the EEPROM and the RAM, on a shared machine and an engine that was not tuned: an order of magnitude, not a promise.

Not tried: a pin read in volts, the LED's current from the solver, and a port with a direction register.

## Considered options

- **V1's chip**: read and driven pin by pin, called at every change, with separate entry points for inputs, events and pulses. The W65C02S would be called for each change of its data bus.
- **No delay**, as in V1: simpler, but a memory too slow for its clock, or an address that comes after the write signal, could never fail.
- **The typical delay**: the datasheets of the memories do not give one, and a build is designed on the maximum.
- **An undefined level the chip can see**, as in V1: every chip would have to plan for it, and a RAM with a floating CE would do nothing where a real one may write anywhere.
- **Sleep decided by the engine**: it cannot know that a 65C22 that is not selected still counts.
- **One random sequence for all chips**, as in V1: letting a chip sleep would change what the others draw.

## Consequences

- Any change of a timing in a part's data may change a run.
- The time a chip takes is exact for the figure given, not for a real copy, which varies with its load and temperature.
- The texts of V1 that say a delay is not simulated are reviewed when their part or tech moves.
- A pin read in volts is declared apart. How large a change of voltage wakes its chip is settled with the first part that has one.

Decided in [Le contrat d'une Part : comment une puce lit, pilote et dort ?](https://github.com/ciN-6/electronic/issues/8).

## Amendment: a chip writes a Reading and reads kept data

Beside its pins, a chip has two kinds of named values, and the engine and the host know what neither means.

- **Its Reading**: it declares the names, with a type and a fixed size for each, and writes them in the loop. The place is set aside before the simulation starts, and a name is looked up once, at the declaration. Drawings, panels and run observers read it by name.
- **Its kept data**, saved with the build: it only reads them. The host writes them, on a command.

Considered:

- **A list of numbers, as in V1**: any mod can read it, but every reader has to know the position of each number.
- **A C# structure for each Reading**: checked by the compiler, but a mod would need the contract of the other to read it.
- **Two fixed fields, bytes and source, as in V1**: the host would know what a source is.
- **A chip that changes its kept data as it runs**: the change would have to come back to the build and be settled with undo, and none of V1's 11 techs needs it. It can be added without breaking anyone.

Amended in [Ce qu'une pièce garde et ce qu'elle montre](https://github.com/ciN-6/electronic/issues/90).

## Amendment: a chip may watch how a voltage changes

A level says what a pin ends at. An oscilloscope needs the way there: a clean rise, or one that passes 6 V, falls back to 4.5 V and settles.

- **A chip declares the pin as a signal**, apart from its groups. The pin is never driven, weighs nothing on its net and has no thresholds.
- **It is woken at each change, and gets a few numbers**: the instant, the voltage before, the voltage after, and the shape of the edge, which gives the voltage at any time since the start. The chip works out points only when it needs them, and adds two edges that overlap. Nothing is allocated.
- **The shape is the one at the place it touches** (ADR-0032), worked out when the circuit is compiled.
- **A run is the same with and without it.** Today the noise of a floating net depends on its rank, which a part added to the build may shift: that has to change first, with a test that runs a build with and without a watched pin.
- **When no part watches a signal, nothing is prepared**, and the loop makes one test at most.

Considered:

- **Points already worked out**: hundreds of calculations at each edge, two million times per simulated second on a clock at 1 MHz.
- **"What was the voltage at this instant?"**: simple for the chip, but the engine would keep a history and choose how long.
- **A list of changes read later**: fewer calls, but a full list loses edges and a trigger comes late. To look at again if waking the chip costs too much: 5 to 20 % is a guess for a clock at 1 MHz, not a measure.
- **The worst shape of the wire, everywhere on it**: the fault would always show, but where the player measures would teach nothing.

What an instrument does to the signal, such as its bandwidth, is in its own code.

Amended in [Forme du signal donnée à une puce](https://github.com/ciN-6/electronic/issues/97).
