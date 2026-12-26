# A hard-wired NOP

A computer starts with its processor. Yours is a [W65C02S](part:w65c02s), a modern member of the 6502 family, the processors of the Apple II and the Commodore 64. On its own it does nothing: it needs a place to sit, power, its inputs held at a known level, a clock, a reset and something to read.

Here you give it all of that, and it runs one instruction for ever: `NOP`, which does nothing for two clock cycles and moves on to the next address. Three LEDs on its address lines show it at work: they count in binary.

This text says what to connect, and why. Where each part goes is up to you.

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

Wires are not in that lot. In the Shop panel, buy 30 [jumper wires](part:wire): the build takes about 20, depending on where you put the parts.

## Handle the parts

- **Take a part:** click it in the Inventory panel, then click where it goes. A preview shows which holes its pins will take. A right click or Escape puts it back. Hold Shift as you place it to keep another copy in hand.
- **A resistor or an LED** has two legs: press on the hole of the first, drag to the hole of the second and let go.
- **A wire:** nothing to take. Drag from a hole, or from a free pin of a module, to another.
- **Take something off:** click it, then press Delete. Drag a part by its body to move it.
- **Look closer:** the mouse wheel zooms. Drag with the middle button, or hold Space and drag, to move around.

## Find your way on the breadboard

A groove runs along the middle of the board. On each side of it, the holes stand in columns of five, and one strip of metal joins the five holes of a column. Whatever sits in one of them is connected to the others. Nothing crosses the groove, and two columns side by side are not connected.

Along the top and the bottom run the **rails**, each joined from end to end: a **+** rail beside a red line, a **−** rail beside a blue one. The top rails and the bottom rails are not connected to each other.

So to connect two things, put them in the same column, or run a wire from the column of one to the column of the other. A hole takes one leg or one wire: when a column is full, carry on from another one joined to it by a wire.

## Seat the board and the processor

Place the [breadboard](part:breadboard) with room above it for the two modules.

Hold the [processor](part:w65c02s) over the board so that it straddles the groove. Anywhere else, the strips would join its pins to each other. Leave free columns beside it for the push-button and the LEDs. Point at a leg to read its number and name.

## Give it power

Put the [5 V power module](part:power-module) on the table a little way above the board, with a gap of a few holes between its two pins and the board. If they snap into holes, drag it further up. When the power is on, it holds its [+5V](pin:power-module/1) pin at 5 V and its [GND](pin:power-module/2) pin at ground.

Feed a **+** rail from the first and a **−** rail from the second. If you use the rails on both sides of the board, join the two **+** rails together, and the two **−** rails together.

Then power the processor: [VDD](pin:w65c02s/8) goes to **+**, [VSS](pin:w65c02s/21) to **−**.

## Hold its inputs high

An input left unconnected floats: it reads 1 or 0 at random, and the processor misbehaves. These five must stay high for it to run, so each goes to a **+** rail: [RDY](pin:w65c02s/2), [IRQB](pin:w65c02s/4), [NMIB](pin:w65c02s/6), [BE](pin:w65c02s/36) and [SOB](pin:w65c02s/38).

For now, leave its outputs unconnected. It drives them itself, and one wired to a rail would fight that rail.

## Add the clock

The processor takes each step on a tick of its clock. Put the [clock module](part:clock-module) on the table above the board too, beside the power module, with the same gap under its three pins.

It needs power like the rest: [+5V](pin:clock-module/2) to a **+** rail, [GND](pin:clock-module/1) to a **−** rail. Its output, [CLK](pin:clock-module/3), goes to the clock input of the processor, [PHI2](pin:w65c02s/37).

The module has three controls, worked by clicking on them:

- the **knob** sets how fast the clock ticks: each click goes one step faster, and after the fastest comes the slowest again;
- the **RUN / STEP switch**: in RUN the clock ticks on its own, in STEP it waits for you;
- the **STEP button**: in STEP, each press gives one tick.

## Add a reset

The processor starts wherever chance left it. [RESB](pin:w65c02s/40) resets it: the *B* says it is **active low**, so the processor is held in reset while the pin is at 0 and runs while it is at 1.

A [1 kΩ resistor](part:resistor-1k) from RESB to a **+** rail holds the pin at 1, weakly. A [push-button](part:push-button) between RESB and a **−** rail pulls it to 0 while you press it, and wins over the resistor.

The push-button straddles the groove too. Its two legs on the left are joined inside it, and so are its two legs on the right. Pressing it joins the left to the right, so RESB goes to one side and the **−** rail to the other. As its legs cross the groove, each of its two columns is connected from one side of the groove to the other: put nothing else there.

## Give it something to read

There is no memory, so the processor reads whatever is on its eight data lines, [D7](pin:w65c02s/26), [D6](pin:w65c02s/27), [D5](pin:w65c02s/28), [D4](pin:w65c02s/29), [D3](pin:w65c02s/30), [D2](pin:w65c02s/31), [D1](pin:w65c02s/32) and [D0](pin:w65c02s/33). Set them to `$EA`, the code of `NOP` (the `$` marks a number written in hexadecimal).

In binary, `$EA` is `11101010`, one digit for each line: the first is for D7, the last for D0. Mind the order: along the processor the legs run the other way, D0 on the left and D7 on the right, so go by their names. For a 1, put a [1 kΩ resistor](part:resistor-1k) from the line to a **+** rail; for a 0, from the line to a **−** rail.

A resistor only lends its level: if the processor drives the line itself, it wins, and nothing is harmed.

## Add three LEDs

The LEDs show the three lowest address lines, [A0](pin:w65c02s/9), [A1](pin:w65c02s/10) and [A2](pin:w65c02s/11). Each line goes through an [LED](part:led-red), then a [220 Ω resistor](part:resistor-220), to a **−** rail.

An LED lets current through one way only. Its first leg is the **anode**, [A](pin:led-red/1), which goes toward the address line. Its second is the **cathode**, [K](pin:led-red/2), on the flat side of the dome, which goes toward ground. So start each drag from the anode's hole, and give each leg a free column: the anode's takes only the wire from the address line, the cathode's only the resistor.

Without its resistor, far more current flows than the LED can bear, and it burns out.

Put the LED of A0 on the right, A1 in the middle and A2 on the left: the three then read as a binary number.

## Check your wiring

Hold **Alt** and point at a wire, a hole or a pin: everything connected to it lights up, with the names of the pins on it. Point at [PHI2](pin:w65c02s/37): it should be joined to the clock's [CLK](pin:clock-module/3) and to nothing else.

## Run it

1. Switch on with **Power**, above the workbench, the clock in **RUN** and its knob as it is: one tick a second. The green light of the power module comes on.
2. Press and hold the push-button, on its round cap, for two or three seconds, then let go. This is the reset.
3. Watch the LEDs, A0 on the right. For its first seven ticks the processor gets ready. Toward the end it reads two bytes, at the addresses `$FFFC` and `$FFFD`, to learn where to start: the LEDs show 100, then 101. Both bytes read `$EA`, so it starts at `$EAEA`, and the LEDs show 010.
4. From there they count: 011, 100, and so on up to 111, then 000 again, for ever.
5. Click the clock's knob to make it count faster.

To follow it tick by tick, set the switch to **STEP**. The count stands still, and moves up by one every two presses of the STEP button.

## Why they count from 0 to 7

Nothing in this build was told to count, and the LEDs only show what reaches them. The count comes from the processor.

Inside it, the **program counter** holds the address of the next byte to read. The processor puts that address on its address lines and reads the byte it finds there: here, always `$EA`. A `NOP` asks for nothing, so all that is left is to move the program counter on by one, and read again. The address goes up by one with each `NOP`.

A `NOP` takes two ticks of the clock, so the address moves once every **two** ticks. A0, its lowest bit, changes each time. A1 changes half as often as A0, and A2 half as often as A1: that is counting in binary.

Three bits can show eight values, from 000 to 111: 0 to 7. The address has sixteen, A0 to A15, and does not stop at 7. After 111, the three lowest bits go back to 000 and one is carried to A3, which has no LED. An LED there would change once every eight addresses.

A real program moves forward in the same way. With a memory on the data lines, each address holds a byte of its own, and the program counter walks through them one instruction after another, until an instruction sends it elsewhere.

## If it does not count

- **No green light on the power module:** check its two wires to the rails.
- **An LED has a burn mark:** it is dead. Remove it, buy another in the Shop panel, and check its 220 Ω resistor before switching on again.
- **One LED never lights:** check that its flat side is toward ground, and follow its wires with Alt.
- **The LEDs stay as they are:** check that the clock is in RUN, that CLK reaches PHI2, that the five inputs and VDD are on a **+** rail, and that this rail is fed. Check too that RESB is not held low: its resistor goes to a **+** rail, and the push-button straddles the groove, with RESB on one side and the **−** rail on the other.
- **They flicker or count oddly:** check the resistor of each data line against `11101010`, D7 first. If they are right, an input or a data line is left floating: point at each with Alt held.
