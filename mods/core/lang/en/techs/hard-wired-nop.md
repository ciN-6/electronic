# A hard-wired NOP

A computer starts with its processor. Yours is a [W65C02S](part:w65c02s), a modern member of the 6502 family, the processors of the Apple II and the Commodore 64. On its own it does nothing: it needs a place to sit, power, its inputs held at a known level, a clock, a reset and something to read.

Here you give it all of that, and it runs one instruction for ever: `NOP`, which does nothing for two clock cycles and moves on to the next address. Three LEDs on its address lines show it at work: they count in binary.

Point at a link in this text to see the part or the pin it names, once it is placed. Click it to bring it to the middle.

## Get the parts

Click **Buy what is missing**, in the Instruction panel: it buys all of these at once.

| How many | Of what |
|---|---|
| 1 | [W65C02S](part:w65c02s) processor |
| 1 | [breadboard](part:breadboard) |
| 1 | [5 V power module](part:power-module) |
| 1 | [clock module](part:clock-module) |
| 9 | [1 kΩ resistors](part:resistor-1k) |
| 3 | [220 Ω resistors](part:resistor-220) |
| 3 | [LEDs](part:led-red) |
| 1 | [push-button](part:push-button) |

Wires are not in that lot. In the Shop panel, buy 25 [jumper wires](part:wire): the build takes 19, and a few spares are welcome.

## Handle the parts

- **Take a part:** click it in the Inventory panel, then click where it goes. A preview shows which holes its pins will take. A right click or Escape puts it back. Hold Shift as you place it to keep another copy in hand.
- **A resistor or an LED** has two legs: press on the hole of the first, drag to the hole of the second and let go.
- **A wire:** nothing to take. Drag from a hole, or from a free pin of a module, to another.
- **Take something off:** click it, then press Delete. Drag a part by its body to move it.
- **Look closer:** the mouse wheel zooms. Drag with the middle button, or hold Space and drag, to move around.

## Find your way on the breadboard

The rows of holes are lettered `a` to `j`, with a groove between `e` and `f`. The columns are numbered from 1, on the left. So `g10` is row g, column 10.

In each column, the five holes `a` to `e` are joined by one strip of metal, and so are the five holes `f` to `j`. Whatever sits in one of them is connected to the others.

Along the top and the bottom run the **rails**, each joined from end to end: a **+** rail beside a red line, a **−** rail beside a blue one. Where this text says a rail, any free hole of it will do; take one near the other end of the wire.

## Seat the board and the processor

Place the [breadboard](part:breadboard) with room above it for the two modules.

Hold the processor over the board so that it straddles the groove, pin 1 at the bottom left, in column 10. Its 40 pins then fill columns 10 to 29 of rows `g` and `c`. Point at a leg to read its number and name.

| Part | Pin 1 |
|---|---|
| [W65C02S](part:w65c02s) | g10 |

## Give it power

Put the [5 V power module](part:power-module) on the table a little way above the board, with a gap of a few holes between its two pins and the board. If they snap into holes, drag it further up. When the power is on, it holds one pin at 5 V and the other at ground.

Feed the top rails from it, then join them to the bottom rails at the right end. Then power the processor: [VDD](pin:w65c02s/8) is pin 8, [VSS](pin:w65c02s/21) is pin 21.

| From | To |
|---|---|
| [+5V](pin:power-module/1) of the power module | top + rail, left end |
| [GND](pin:power-module/2) of the power module | top − rail, left end |
| top + rail, right end | bottom + rail, right end |
| top − rail, right end | bottom − rail, right end |
| [VDD](pin:w65c02s/8) i17 | bottom + rail |
| [VSS](pin:w65c02s/21) a29 | top − rail |

## Hold its inputs high

An input left unconnected floats: it reads 1 or 0 at random, and the processor misbehaves. These five must stay high for it to run.

| From | To |
|---|---|
| [RDY](pin:w65c02s/2) i11 | bottom + rail |
| [IRQB](pin:w65c02s/4) i13 | bottom + rail |
| [NMIB](pin:w65c02s/6) i15 | bottom + rail |
| [BE](pin:w65c02s/36) a14 | top + rail |
| [SOB](pin:w65c02s/38) a12 | top + rail |

For now, leave its outputs unconnected. It drives them itself, and one wired to a rail would fight that rail.

## Add the clock

The processor takes each step on a tick of its clock. Put the [clock module](part:clock-module) on the table above the board too, beside the power module, with the same gap under its three pins. Its [CLK](pin:clock-module/3) output goes to [PHI2](pin:w65c02s/37), pin 37 of the processor.

| From | To |
|---|---|
| [GND](pin:clock-module/1) of the clock module | top − rail |
| [+5V](pin:clock-module/2) of the clock module | top + rail |
| [CLK](pin:clock-module/3) of the clock module | [PHI2](pin:w65c02s/37) a13 |

The module has three controls, worked by clicking on them:

- the **knob** sets how fast the clock ticks: each click goes one step faster, and after the fastest comes the slowest again;
- the **RUN / STEP switch**: in RUN the clock ticks on its own, in STEP it waits for you;
- the **STEP button**: in STEP, each press gives one tick.

## Add a reset

The processor starts wherever chance left it. [RESB](pin:w65c02s/40), pin 40, resets it: the *B* says it is **active low**, so the processor is held in reset while the pin is at 0 and runs while it is at 1.

A resistor to the **+** rail holds the pin at 1, weakly. A push-button to the **−** rail pulls it to 0 while you press it, and wins over the resistor.

The push-button straddles the groove with its pin 1 in `f3`. Its two legs on the left, in column 3, are joined inside it, and so are its two legs on the right, in column 4. Pressing it joins the two columns.

| Part | Pin 1 |
|---|---|
| [push-button](part:push-button) | f3 |

| Part | Leg 1 | Leg 2 |
|---|---|---|
| [1 kΩ](part:resistor-1k) | a10 | top + rail |

| From | To |
|---|---|
| [RESB](pin:w65c02s/40) b10 | b3 |
| b4 | top − rail |

## Give it something to read

There is no memory, so the processor reads whatever is on its eight data lines, D0 to D7. Set them to `$EA`, the code of `NOP` (the `$` marks a number written in hexadecimal): in binary `11101010`, from D7 down to D0. A 1 is a resistor to the **+** rail, a 0 a resistor to the **−** rail.

A resistor only lends its level: if the processor drives the line itself, it wins, and nothing is harmed.

| Part | Leg 1 | Leg 2 |
|---|---|---|
| [1 kΩ](part:resistor-1k) | [D7](pin:w65c02s/26) a24 | top + rail |
| [1 kΩ](part:resistor-1k) | [D6](pin:w65c02s/27) a23 | top + rail |
| [1 kΩ](part:resistor-1k) | [D5](pin:w65c02s/28) a22 | top + rail |
| [1 kΩ](part:resistor-1k) | [D4](pin:w65c02s/29) a21 | top − rail |
| [1 kΩ](part:resistor-1k) | [D3](pin:w65c02s/30) a20 | top + rail |
| [1 kΩ](part:resistor-1k) | [D2](pin:w65c02s/31) a19 | top − rail |
| [1 kΩ](part:resistor-1k) | [D1](pin:w65c02s/32) a18 | top + rail |
| [1 kΩ](part:resistor-1k) | [D0](pin:w65c02s/33) a17 | top − rail |

## Add three LEDs

The LEDs show the three lowest address lines, [A0](pin:w65c02s/9), [A1](pin:w65c02s/10) and [A2](pin:w65c02s/11).

An LED lets current through one way only. Its first leg is the **anode**, [A](pin:led-red/1), which goes toward the 5 V side. Its second is the **cathode**, [K](pin:led-red/2), on the flat side of the dome, which goes toward ground. So start each drag from the anode's hole.

Each LED needs its 220 Ω resistor. Without it, far more current flows than the LED can bear, and it burns out.

| Part | Leg 1 | Leg 2 |
|---|---|---|
| [LED](part:led-red) for A2 | h35 | h38 |
| [LED](part:led-red) for A1 | h42 | h45 |
| [LED](part:led-red) for A0 | h49 | h52 |
| [220 Ω](part:resistor-220) | j38 | bottom − rail |
| [220 Ω](part:resistor-220) | j45 | bottom − rail |
| [220 Ω](part:resistor-220) | j52 | bottom − rail |

| From | To |
|---|---|
| [A0](pin:w65c02s/9) i18 | i49 |
| [A1](pin:w65c02s/10) i19 | i42 |
| [A2](pin:w65c02s/11) i20 | i35 |

A0 is on the right, so the three read as a binary number.

## Check your wiring

Hold **Alt** and point at a wire, a hole or a pin: everything connected to it lights up, with the names of the pins on it. Point at [PHI2](pin:w65c02s/37): it should be joined to the clock's [CLK](pin:clock-module/3) and to nothing else.

## Run it

1. Switch on with **Power**, above the workbench, the clock in **RUN** and its knob as it is: one tick a second. The green light of the power module comes on.
2. Press and hold the push-button, on its round cap, for two or three seconds, then let go. This is the reset.
3. Watch the LEDs, A0 on the right. For its first seven ticks the processor gets ready. Toward the end it reads two bytes, at the addresses `$FFFC` and `$FFFD`, to learn where to start: the LEDs show 100, then 101. Both bytes read `$EA`, so it starts at `$EAEA`, and the LEDs show 010.
4. From there they count: 011, 100, and so on up to 111, then 000 again, for ever.
5. Click the clock's knob to make it count faster.

A0 changes once every **two** ticks of the clock, not every tick, because a `NOP` takes two cycles. A1 changes half as often as A0, and A2 half as often as A1.

To follow it tick by tick, set the switch to **STEP**. The count stands still, and moves up by one every two presses of the STEP button.

## If it does not count

- **No green light on the power module:** check its two wires to the rails.
- **An LED has a burn mark:** it is dead. Remove it, buy another in the Shop panel, and check its 220 Ω resistor before switching on again.
- **One LED never lights:** check that its flat side is on the right, away from the anode's hole, and follow its wires with Alt.
- **The LEDs stay as they are:** check that the clock is in RUN, that CLK reaches PHI2, that the five inputs and VDD are on a **+** rail, and that RESB is not held low: its resistor goes to a **+** rail, and the push-button sits with its pin 1 in `f3`.
- **They flicker or count oddly:** an input or a data line is left floating. Point at each with Alt held.
