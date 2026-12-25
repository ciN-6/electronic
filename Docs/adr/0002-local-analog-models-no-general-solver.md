# Local analog models and compile-time parasitics, with no general circuit solver

Replaced by ADR-0028. It describes V1.

The simulation stays event-driven and logic-first; there is no general circuit solver.

**Analog nets.** A net becomes analog when it touches a part that only makes sense in volts: a capacitor, diode, LED, transistor, potentiometer, or a chip pin typed as analog. Each analog net is a single node. Its voltage relaxes exponentially, with no time step, and the model computes it in closed form, so it can schedule an event at the exact moment the voltage crosses a pin's threshold. Neighbouring analog nets see each other as sources held at their last value. This is exact for one-way chains, which covers every circuit in the scenarios, and approximate but stable for loops.

**Parasitics.** Wire and trace parasitics still matter for teaching: ringing on long wires, ground bounce, why decoupling capacitors sit close to the chip, why PCBs have ground planes. So each logic net also gets one lumped RLC. L comes from the path of its conductors, C from pin and conductor capacitance, R from the output resistance of whatever drives it. Because logic edges are always full-swing steps, each driver's edge shape is computed once, when the circuit is compiled. Only nets whose ringing or bounce actually crosses an input threshold produce extra events. Those glitches have a real logic effect, calibrated on physical values. A test replays the scenario layouts to prove that sensible wiring never fails, so this never becomes a forced failure.

## Considered options

- **A general solver (SPICE-like nodal analysis with a time step)**: accurate for any topology, but it would turn a 1 MHz event-driven simulation into a numerical integrator, cost real time at every step, and make determinism and modding harder.
- **A catalogue of recognised topologies** (divider, RC + diode, NPN inverter…): it says nothing useful when a player builds something the catalogue does not know.
- **A small linear solver per cluster of analog nets**: more accurate for loops, but it is a solver all the same, and no scenario needs it.
- **Parasitics shown on the oscilloscope only**: simpler, but then wire layout and decoupling would teach nothing.

## Consequences

- Effects the model cannot express are left out on purpose, not forgotten:
  - capacitors in series between two non-rail nets (the discrete charge pump; the MAX232's pump is internal to the chip);
  - the dynamics of a real inductor (a coil acts as its DC resistance);
  - crosstalk between neighbouring wires;
  - transmission-line effects (stubs, reflections).
- The power rails are ideal in DC. The only departure is ground bounce, which is transient and local to one chip.
- The public modding contract gains:
  - analog elements: per terminal, a (conductance, equivalent voltage) pair that holds until the element's next regime change;
  - conductor kinds: a formula for L and C from geometry;
  - thermal parts: a heatsink mounted on a part, a fan with an area of effect;
  - two chip-context queries: the voltage on one of the chip's analog pins, and the passive parts wired directly between two of its pins.
- A wire in the build is a path of points placed by the player, because its length sets its inductance (its distance to the nearest ground does not on a breadboard: see the clock wire's amendment).

Decided in [Modèles analogiques locaux](https://github.com/ciN-6/6502-builder/issues/8).

## Amendment: resistive analog nets settle within one instant

The first analog slice (the LCD's contrast, the potentiometer and the LEDs) has no capacitor, so nothing relaxes over time. Held at their last value, neighbouring analog nets would give a wrong voltage as soon as two of them are joined by a resistor, such as a fixed resistor between a potentiometer's wiper and the LCD's V0. So the single-node computation is repeated over the linked analog nets, at the same simulated instant, until their voltages settle, with a fixed limit on the number of passes. It runs only when a source or a knob changes and allocates nothing. It is still one node at a time, not a matrix solver.

Chip outputs have an internal resistance, declared in the part's data, so that the current through an LED wired straight to one stays plausible. To digital chips a strong output is still a clean 0 or 1, loaded or not.

Decided in [Contraste et potentiomètre : première tranche analogique](https://github.com/ciN-6/6502-builder/issues/244).

## Amendment: excess current burns out one element, with no cooling yet

The first parts to burn out are an LED, a backlight and a resistor left with too much current. The thermal node per part planned for chips would need a heat capacity and a cooling rate for each, before any scenario uses them. So until M3 an element only declares a maximum current. Above it an overload builds up by (current ÷ limit − 1) per simulated second, and the element burns out at 1.

The overload never goes down while the power is on. Letting it recover is truer to physics, but an LED without its resistor could then survive while the program blinks it and burn out once the clock stops, which would look random to the player and teach that the resistor is optional. The cost is that brief pulses above the limit, which a real LED survives, wear it out here too; no scenario needs them. M3's heat model reviews this.

Only the element that passed its limit opens, not the whole part: an LCD whose backlight burnt still shows its text, as the real one does.

Decided in [Première Part qui grille : le rétroéclairage sans résistance](https://github.com/ciN-6/6502-builder/issues/253).

## Amendment: on a breadboard only the length of the clock wire counts, and an extra edge cuts a cycle short

The parasitics research (`Docs/research/parasites-1mhz.md`) showed three things: the output resistance of the driver decides where ringing starts and no manufacturer publishes it, the distance to ground moves that point from 15 to 52 cm for the same wire, and a chip that answers with no delay, as every chip of the game does, would take an extra clock edge as one more correct cycle. So:

- **The path counts, not the net.** What rings at a clock pin is set by the length of the conductors from the driver to that pin, bends included, not by everything joined to the net: a clock net already holds about 35 cm of wire in the build of *RAM for the stack*.
- **Only the length counts on a breadboard.** The distance to ground is fixed at 5 mm there, because a player could not see why the same wire works in one place and not in another. Other kinds of conductor may still have a ground of their own, such as a circuit board's ground plane.
- **The crystal oscillator rings from 25 cm** at the processor's PHI2: 3 ns edges behind 70 ohms, both chosen for the game. A straight wire is at most 16 cm on one breadboard and about 20 cm across two, so only a detour made on purpose gets there. The 65C22's threshold is wider and would need more than a metre.
- **The clock module never rings.** Its edges last 100 ns, as the NE555 datasheet gives, whatever the wire, so no build taught before it changes.
- **An extra edge gives the processor a cycle too short for memory to answer**: it reads the byte left on the data bus by the cycle before. The program derails at once, and the same way each time. Chips still have no delay anywhere else.

Decided in [Quel fil d'horloge fait dérailler le programme ?](https://github.com/ciN-6/6502-builder/issues/401).

## Amendment: ground bounce strikes when eight outputs rise together, and a capacitor within 5 cm stops it

The ground bounce of a real chip depends on edges, output resistances and package inductances that no manufacturer of these chips publishes, and a spike of a few nanoseconds would most likely be ignored by a real LCD. The game keeps the lesson and exaggerates the effect; the tech's explanation says that on many breadboards the jump is smaller and passes unnoticed. So:

- **When.** Eight outputs of one chip go up at the same instant, as when `$FF` is written to a 65C22 port that held `$00`: the chip's ground jumps by about 1.9 V (`Docs/research/parasites-1mhz.md`, 8 ns edges, no capacitor, estimated). Fewer than eight never strike.
- **What it does.** An output of that chip that should stay at 0 gives a short false pulse, and only a pin that acts on an edge takes it: the LCD's E and a chip's PHI2. The LCD then takes the byte on its data pins as an instruction. With `$FF`, a full block sent as the first character after an instruction, the cursor goes out of sight and the block is lost; the rest of the text still shows (simulated on the build of *RAM for the stack*). A program that polls the busy flag leaves RW high, so the false pulse only reads and does no harm.
- **What stops it.** A 0.1 µF capacitor between plus and minus, at most 5 cm (20 holes) from the chip. It protects every chip within that distance; farther away it does nothing, and nothing else replaces it, not even the power module. The spike left is about 0.4 to 1.1 V, too small to act and still visible on the oscilloscope.
- **Builds taught before it are safe without a capacitor.** `Hello, world!` raises at most six outputs of port B at once. A test replays every reference build to keep it so.

Decided in [Quand le ground bounce frappe-t-il, et que corrige le condensateur ?](https://github.com/ciN-6/6502-builder/issues/402).
