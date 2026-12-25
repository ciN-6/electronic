# Build scenarios

One scenario per stage, taken from the transcripts in `Docs/transcripts/`. Each step is one action, in one sentence.
There is no stage 6 transcript.

## Stage 1 — The bare processor

1. Seat the W65C02S across the breadboard's center gap.
2. Wire VDD (pin 8) to the +5 V rail and VSS (pin 21) to ground.
3. Tie the inputs RDY (pin 2), IRQB (pin 4), NMIB (pin 6), BE (pin 36) and SOB (pin 38) high, and leave the outputs unconnected.
4. Feed the clock module's output into PHI2 (pin 37).
5. Build a reset circuit on RESB (pin 40): a 1 kΩ pull-up to +5 V and a pushbutton to ground.
6. Put LEDs with 220 Ω resistors on address lines A0–A4 and watch them count as the clock runs.
7. Connect all 16 address lines, the clock and a common ground to an Arduino Mega so it can print the address on every clock pulse.
8. Connect the 8 data lines and R/W (pin 34) to the Arduino too, so each line shows address, data and read or write.
9. Hard-wire `$EA` onto the data bus by tying each data line high or low through a 1 kΩ resistor.
10. Hold reset, then single-step the 7-cycle reset sequence and watch the processor read its reset vector at `$FFFC`/`$FFFD`.
11. Step on and see it jump to `$EAEA` and fetch `$EA` (NOP, 2 cycles) at every other address forever.

## Stage 2 — A ROM full of instructions

1. Pull out the `$EA` resistors and add a 28C256 EEPROM, with power, ground, WE (pin 27) tied high and OE (pin 22) tied low.
2. Add a 74HC1G00 single NAND gate and use it as an inverter, A15 into both inputs (A, pin 2, and B, pin 1), so that its output Y (pin 4) drives the EEPROM's CE (pin 20) and maps the ROM to `$8000`–`$FFFF`.
3. Wire A0–A14 and D0–D7 from the processor to the matching EEPROM pins.
4. Write a Python script that fills a 32,768-byte `rom.bin` with `$EA` and burn it with a TL866II Plus programmer (`minipro`).
5. Single-step with the Arduino and see the processor read `$EA $EA` as its reset vector and run NOPs from `$EAEA`.
6. Set ROM bytes `$7FFC`/`$7FFD` to `$00 $80` so that, read little-endian, the reset vector points to `$8000`.
7. Put a first program at the start of the ROM: `A9 42` (LDA #$42) then `8D 00 60` (STA $6000), and watch R/W go low as a byte is written to `$6000`. With CE still tied low the EEPROM drives the data bus against the processor, a short circuit, and the Arduino reads a wrong byte; once CE is decoded it reads a clean `$42`.
8. Add a 65C22 VIA with power on pin 20 and ground on pin 1.
9. Work out the VIA's decoding from the address table, with the inverted A15 and a second 74HC1G00 (only the Hints give the exact wiring), so the VIA answers at `$6000`–`$7FFF`: a NAND of inverted A15 and A14 into CS2B (pin 23), and A13 straight into CS1 (pin 24). Optionally replace the two single gates with one 74HC00, tying the inputs of its unused gates high.
10. Connect the VIA's R/W (pin 22) to the processor's R/W, PHI2 (pin 25) to the clock, RESB (pin 34) to the reset button, and D0–D7 to the data bus.
11. Wire A0–A3 to the register selects RS0–RS3 so that `$6000` is port B, `$6001` port A, `$6002` DDRB and `$6003` DDRA.
12. Put 8 LEDs with 220 Ω resistors on port B (pins 10–17).
13. Write a program that stores `$FF` to `$6002` to make port B an output, then writes `$55` and `$AA` to `$6000` in a loop closed by `4C 05 80` (JMP $8005).
14. Run it and see the LEDs alternate, then single-step it on the Arduino to see each write to `$6002` and `$6000`.

## Stage 3 — Assembly language

1. Read the EEPROM back in the programmer and decode the blink program from its raw hex bytes.
2. Build the vasm assembler with `CPU=6502` and `SYNTAX=oldstyle`, or download a prebuilt binary.
3. Write `lda #$ff` / `sta $6002` and assemble it with `-Fbin` to get a raw binary instead of the default text listing.
4. Remove the `#` to see `A9` (immediate) turn into `A5` (zero page), and the `$` to see a hex address become a decimal one.
5. Rewrite the blink loop with mnemonics, indenting every instruction so the assembler does not read it as a label.
6. Add `.org $8000` at the top, then `.org $fffc` with `.word $8000` for the reset vector, assembling with `-dotdir`.
7. Pad the image with one more `.word` so it is exactly 32,768 bytes long.
8. Replace the hard-coded `jmp $8005` with a `loop` label, and point the reset vector at a `reset` label.
9. Change the program to output `$50` and then `ror` and store it to `$6000` in a loop.
10. Burn the new image and watch two lit LEDs rotate, passing through the carry bit as a hidden ninth position.

## Stage 4 — Hello, world on an LCD

1. Remove the LEDs and seat a 16×2 character LCD module.
2. Wire VSS to ground and VDD to +5 V, and set the contrast with a 10 kΩ potentiometer from ground into V0.
3. Wire the backlight anode A to +5 V and cathode K to ground directly, since the module already has a current-limiting resistor.
4. Power up and turn the potentiometer until the contrast sits midway between blank and dark blocks.
5. Connect the LCD's D0–D7 to the VIA's port B, using the 8-bit interface.
6. Connect the LCD's E, RW and RS control lines to the top three pins of port A (PA7, PA6, PA5).
7. Define symbols `PORTB = $6000`, `PORTA = $6001`, `DDRB = $6002`, `DDRA = $6003` and `E`/`RW`/`RS` bit masks.
8. Set DDRB to `%11111111` and DDRA to `%11100000` so all of port B and the top three bits of port A are outputs.
9. Send the function-set instruction `%00111000` (8-bit, 2 lines, 5×8 font) by putting it on port B with RS and RW low, then pulsing E high and low.
10. Send display on/off control `%00001110` (display on, cursor on, blink off) the same way.
11. Send entry mode set `%00000110` so the address counter increments and the display does not shift.
12. Write the character `"H"` with RS high, keeping RS set while E is pulsed, then park the program in an infinite `jmp loop`.
13. Assemble, burn and reset to see a cursor and an H on the display.
14. Copy the character block once per letter to print "Hello, world!", which works but takes 177 lines and 333 bytes.

The game departs from the video on purpose here, in the techs *Hello, world! on one line* and *Hello, world! on two lines*:

- **Two LCDs of 8 columns instead of one 16×2.** An 8×1 first, where the message is cut and has to scroll, then an 8×2, where it fits on two rows. So function set starts at one line (`%00110000`) and goes to two (`%00111000`) with the 8×2, and `%11000000` moves to the second line.
- **The LEDs stay on port B** (step 1). They show in binary each byte sent; the player may remove them.
- **The backlight's resistor is a part of its own** (step 3). The 8×2 has none on its board: 15 Ω in series, or the backlight burns out. The 8×1 has no backlight.
- **The contrast is set before any program**, by the dark rectangles (step 4), and the clear instruction (`%00000001`) comes in this stage instead of stage 7 (its step 11), as a reset does not erase the LCD.

## Stage 5 — Subroutines and the stack

1. Move the code that sends an instruction to the LCD into an `lcd_instruction` subroutine that ends with `rts`.
2. Replace each copy of that code in the init sequence with `jsr lcd_instruction`.
3. Do the same for characters with a `print_char` subroutine that keeps RS set, and call it once per letter.
4. Assemble and compare: the machine code is far shorter, at the cost of a few extra cycles per call.
5. Burn the EEPROM, reset, and find that nothing prints.
6. Hook the Arduino Mega back up to the 16 address lines, 8 data lines, R/W and the clock, with a common ground.
7. Put a 0.1 µF capacitor across the single-step button to stop it bouncing.
8. Single-step from reset through `LDA #$FF`, `STA $6002`, `LDA #$E0`, `STA $6003` and `LDA #$38` to the `JSR` (`$20`) at `$800C`.
9. Watch the `JSR` write the return address `$800E` to `$0124` and `$0123`, which is the stack at `$0100`–`$01FF`.
10. Step into the subroutine and see it send the instruction to `$6000` and pulse the enable bit on `$6001` correctly.
11. Step through `RTS` (`$60`) and see it read `$8D8D` back from `$0123`/`$0124`, because no RAM answers there, and jump into nowhere.
12. Add `ldx #$ff` and `txs` at the start of the program so the stack pointer begins at `$01FF` instead of a random value.
13. Conclude that subroutines need RAM mapped at `$0100`–`$01FF` before `RTS` can find its way back.

The game departs from the video on purpose in the tech *Subroutines and the stack*:

- **The program is rewritten in one go** (steps 1 to 4): `lcd_instruction` and `print_char` are written together, `print_char` right after `lcd_instruction`, and the whole program is given to copy, without `ldx #$ff` and `txs`.
- **The Arduino Mega is already wired** (step 6): it has stayed on the build since *A hard-wired NOP*, so there is nothing to hook up again.
- **No capacitor on the single-step button** (step 7): the clock module's button gives one clean pulse.
- **The tech succeeds without RAM** (steps 12 and 13): once `ldx #$ff` and `txs` are there, a `jsr` writes at `$01FF` and `$01FE` and an `rts` reads them back, `$8D8D` and all; the screen stays blank, and the text says so. The program is then at `$800C` (`$800F` with `ldx` and `txs`), not the video's addresses.

## Stage 7 — RAM for the stack

1. Seat a RAM chip and wire its 15 address lines to the address bus and its 8 data lines to the data bus.
2. Connect the RAM's WE to the processor's R/W (pin 34).
3. Wire A14 to the RAM's OE so it only outputs when A14 is low, in the `$0000`–`$3FFF` range.
4. Feed the inverted A15 from the first NAND gate and the clock into a third NAND gate whose output drives the RAM's CS, so CS only goes low while the address is stable.
5. Split the long clock wire into two short ones so the clock reaches both that NAND input and the VIA's PHI2.
6. Tie the inputs of the unused fourth NAND gate high so they don't float.
7. Power up and reset: the unchanged subroutine program now prints "Hello, world!".
8. Reconnect the Arduino monitor and single-step past `ldx #$ff` (`A2 FF`) and `txs` (`9A`), which takes two cycles.
9. Watch `JSR $8060` push the return address `$8011` to `$01FF` and `$01FE`, ignoring the dummy reads in between.
10. Watch `RTS` read `$8011` back from the stack and resume at the next `lda` at `$8012`.
11. Add a clear-display instruction (`%00000001`) to the LCD init so a reset clears the screen before printing.
12. Reassemble, burn, reseat the clock wire that fell out, and see each reset clear and reprint the message.

The game departs from the video on purpose in the tech *RAM for the stack*:

- **A gate of its own for CE** (step 4): a third 74HC1G00, or a free gate of the 74HC00 whose inputs the player frees first, in place of the video's third gate of the 74HC00. The reference build uses the single gate on a third breadboard, the most expensive case; the 74HC00 variant is tested too.
- **The clock wire is not split** (step 5) and **no unused gate to tie high** (step 6): the clock reaches the gate and the VIA through two wires from the processor's PHI2, and the chip the player picks decides what is left over.
- **The timing is explained, not simulated** (step 4): the text says why the clock goes into CE (the address must stay still during a write) and that the game does not simulate that delay, so CE on A15 alone works too and the tech can succeed that way. The video's "CS" is the sheet's CE; the text says so.
- **No clear instruction and no clock wire to reseat** (steps 11 and 12): the clear-display instruction is already taught in *Hello, world! on one line*, and the tech succeeds on the subroutines seen on the bus and the whole message, about 67 seconds after the reset at 10 Hz.
- **The return address is read at `$01FE` and `$01FF`** (steps 9 and 10), as in the video, but the addresses of the program are those of the game's listing (`$800F` for the first `jsr`, back at `$8012`), not the video's.

## Stage 8 — A real 1 MHz clock

1. Use good breadboards, because cheap ones have weak contact springs that bend and stop gripping the wires.
2. Put 0.1 µF decoupling capacitors across the power rails, ideally one per chip as close to its power pins as possible.
3. Feed a sine wave through a test breadboard and sweep it from 100 Hz to 20 MHz to see phase shift appear near 1 MHz and attenuation past 5 MHz.
4. Build a square wave from odd harmonics (1, 3, 5, 7 MHz at 1, 1/3, 1/5, 1/7 amplitude) to see that sharp edges need components above 100 MHz.
5. Check the datasheet's 5 ns maximum rise and fall time for the clock, measured between about 1.5 V and 3.5 V.
6. Measure the 555 clock module and find edges slightly slower than 5 ns, out of spec but working.
7. Add a second breadboard, bridge its power rails, and seat a 1 MHz crystal oscillator with power on the top-left pin and ground on the bottom-right.
8. Probe the oscillator output with the probe's ground ring instead of the long ground lead, and see a rise time of about 3 ns with slight ringing.
9. Connect the oscillator output to the clock line that feeds both the CPU and the VIA, using short and direct wires.
10. Probe the clock at the CPU and confirm the edges are still nearly as sharp.
11. Reset at 1 MHz and see the LCD take only its first function-set instruction and ignore everything after it.
12. Trace the failure to the LCD's busy flag: instructions arrive before the previous one finishes, so the fix is to poll the busy flag in software.

## Stage 9 — Waiting on the LCD

1. Count the cycles of the send routine, about 35 at 1 MHz, which is too close to the LCD's 37 µs instruction time.
2. Pad the routine with 10, then 20 `nop`s (2 cycles each) and find it still fails.
3. Keep adding `nop`s until 750 of them (a 1.5 ms delay) finally make it print, pointing at the slow clear-display instruction.
4. Delete the `nop`s and write an `lcd_wait` subroutine that sets DDRB to `$00` so port B becomes an input.
5. In `lcd_wait`, put RW on port A and then RW|E to issue a read of the busy flag and address counter.
6. Read port B into A and `and #%10000000` to keep only the busy flag.
7. Loop with `bne lcdbusy` while the flag is set, since AND clears the zero flag when the bit is 1.
8. Clear E, set DDRB back to `$FF`, and wrap the routine in `pha`/`pla` so the caller's A register survives.
9. Call `jsr lcd_wait` at the start of both `lcd_instruction` and `print_char`.
10. Burn and reset to see "Hello, world!" print at 1 MHz.
11. Trigger the oscilloscope on the LCD's E pin to compare both versions, and see the busy-flag version finish much sooner, with the long wait after clear display.
12. Store the text as `message: .asciiz "Hello, world!"` and print it in a loop with `ldx #0`, `lda message,x`, `jsr print_char`, `inx`.
13. End the loop with `beq` on the null terminator, since `lda` sets the zero flag when it loads `$00`.
14. Pad the string so character 41 lands on the LCD's second line, since each line holds 40 characters internally.

## Stage 10 — Binary to decimal

1. Store the number to convert in ROM as `number: .word 1729`.
2. Reserve RAM variables: `value` at `$0200` (2 bytes), `mod10` at `$0202` (2 bytes) and `message` at `$0204` (6 bytes).
3. Copy the number into `value`, zero both bytes of `mod10`, and clear the carry.
4. Load X with 16 and, in `divloop`, rotate the 32-bit `value`+`mod10` left through the carry with four `rol`s.
5. Set the carry and subtract 10 from `mod10` with `sbc #10` on the low byte (kept in Y via `tay`) and `sbc #0` on the high byte.
6. Branch with `bcc ignore_result` when the subtraction borrowed, otherwise store Y and A back into `mod10`.
7. `dex` and `bne divloop` so the shift-and-subtract runs 16 times.
8. Rotate the last quotient bit into `value`, then read `mod10`, `clc`, and `adc #"0"` to turn the remainder into an ASCII digit.
9. OR the two bytes of `value` and `bne divide` to repeat the division until the quotient is zero.
10. Run it and see "9271", the digits in reverse order.
11. Write a `push_char` subroutine that shifts the null-terminated `message` in RAM right by one, swapping characters through the stack, and puts the new digit first.
12. Initialize `message` to an empty string by storing `0` in its first byte, and call `push_char` instead of `print_char` for each digit.
13. Print `message` with the loop from the hello world program and see "1729", in 164 lines of assembly.

## Stage 11 — Hardware interrupts

1. Fill the vector table at the end of the ROM: `.org $fffa` then `.word nmi`, `.word reset`, `.word irq`.
2. Add `nmi` and `irq` handlers that end with `rti`.
3. Untie IRQB (pin 4) from +5 V and wire it to a 1 kΩ pull-up and a pushbutton to ground.
4. Make the IRQ handler increment a 16-bit `counter` at `$020A`–`$020B`, carrying into the high byte when the low byte rolls over.
5. Zero the counter at startup, then loop forever converting `counter` to decimal and printing it.
6. Send the LCD's return-home instruction at the top of each loop instead of clear display, so the number is overwritten without flicker.
7. Press the button and see nothing happen, because the interrupt-disable flag is set.
8. Add `cli` after the stack initialization to enable interrupts.
9. Press again and see the count jump by thousands, because IRQ is level-triggered and keeps firing while the button is held.
10. Tie IRQB high again and move the button circuit to NMIB (pin 6).
11. Point the `nmi` vector at the same counting code.
12. Press the button and see one count per press, because NMI is edge-triggered, with occasional doubles from contact bounce.
13. Wrap the two-byte copy of `counter` in `sei`/`cli` so an interrupt cannot change it between reading the low byte and the high byte.

## Stage 12 — Interrupts through the VIA

1. Connect the VIA's IRQB output (pin 21) to the processor's IRQB (pin 4).
2. Move the button, with its pull-up, to the VIA's CA1 input (pin 40).
3. Define `PCR = $600C`, `IFR = $600D` and `IER = $600E`.
4. Write `$82` to IER to set the enable bit for the CA1 interrupt.
5. Write `$00` to PCR so CA1 fires on the falling edge, when the button is pressed rather than released.
6. Clear the interrupt at the end of the IRQ handler by reading port A with `bit PORTA`, which leaves A untouched.
7. Burn and test: each press now counts about once, with a few extra counts from contact bounce.
8. Add a software debounce before clearing the interrupt: two nested countdown loops on X and Y starting at `$FF`.
9. Save A, X and Y on the stack at the start of the handler (`pha`, `txa`/`pha`, `tya`/`pha`) and restore them in reverse order before `rti`.
10. Test again: one count per press, but with a noticeable lag while the handler sits in the delay.
11. Skip reading IFR, since CA1 is the only enabled source, and read it only once several sources or several VIAs share the IRQ line.

## Stage 13 — Reading a PS/2 keyboard

1. Cut a PS/2 extension cable and strip its four wires and shield.
2. Identify the pins with a multimeter: pin 3 ground, pin 4 +5 V, pin 1 data and pin 5 clock, and twist the shield onto ground.
3. Power the keyboard from a 5 V adapter and see its lights flash.
4. Probe clock and data on an oscilloscope and see 11 clock pulses per key, with data valid on each falling edge.
5. Seat a 74HC595 shift register with power, OE (pin 13) tied low and the reset input SRCLR (pin 10) tied high.
6. Feed the keyboard data into the serial input SER (pin 14).
7. Invert the keyboard clock with a 74HC04 so each falling edge becomes a rising edge on the shift clock SRCLK (pin 11).
8. Pass the inverted clock through two more inverters and use that slightly delayed copy as the latch clock RCLK (pin 12).
9. Cascade a second 74HC595 by wiring QH' (pin 9) of the first into SER (pin 14) of the second, sharing both clocks.
10. Put 11 LEDs with 220 Ω resistors on QA (pin 15), QB–QH (pins 1–7) and the second chip's first three outputs.
11. Power the circuit from the keyboard's supply and read scan codes on the LEDs, such as `$2E` for 5 and `$16` for 1.
12. Check each 11-bit frame: a start bit of 0, 8 data bits LSB first, an odd parity bit, and a stop bit of 1.
13. Chain more pairs of shift registers off the 11th bit to keep a history of frames.
14. Watch the history to see that a key repeats while held, a release sends `F0` and the code, and extended keys like Home add an `E0` prefix (`E0 6C`, then `E0 F0 6C`).

## Stage 14 — Keyboard on the interrupt line

1. Power the keyboard from the computer's rails, with black on +5 V and orange on ground.
2. Replace the CA1 button with the keyboard clock and see the counter jump by 11 per press and 33 per press-and-release, one interrupt per clock pulse.
3. Measure the 85 µs clock period, only 85 CPU cycles per bit, which is too little to read bit by bit in interrupts.
4. Invert the keyboard clock with a 74HC04 and feed the output into a resistor and a 0.01 µF capacitor to ground.
5. Try resistor values from 2 kΩ to 30 kΩ to see how the RC voltage rises and falls with each clock pulse.
6. Put a 1N914 diode across the resistor, oriented so the capacitor charges instantly and discharges slowly.
7. Settle on 33 kΩ so the RC voltage stays high for a whole 11-bit frame and falls once it ends.
8. Square that slope up with a second inverter and wire its output to CA1 as the end-of-frame signal.
9. See 9 counts instead of 3 per keystroke, caused by noise on the edge while the slope passes between the 74HC04's 1.35 V and 3.15 V thresholds.
10. Swap in a 74HC14 Schmitt-trigger inverter, with thresholds around 2.7 V rising and 1.8 V falling, to get one clean edge per scan code.
11. Tie the unused gate inputs, then clock two cascaded 74HC595s from a third inverter on the keyboard clock, with keyboard data into SER (pin 14).
12. Use the end-of-frame signal as the 595s' latch clock as well, so the outputs only update once a whole frame has arrived.
13. Wire the 8 data-bit outputs of the shift registers to port A, leaving out the start, parity and stop bits.
14. Set PCR so CA1 triggers on the rising edge, and in the IRQ handler `lda PORTA` into the counter instead of incrementing it.
15. Press keys and read their scan codes in decimal, such as 41 (`$29`) for space and 28 (`$1C`) for A.

## Stage 15 — Typing on the screen

1. Replace the counter with a 256-byte keyboard buffer at `$0200`–`$02FF`, plus an 8-bit write pointer and read pointer that wrap around.
2. Initialize both pointers to zero at startup.
3. Write a main loop that compares the read and write pointers between `sei` and `cli`, and loops while they are equal.
4. When they differ, load the key at `buffer,x` with X set to the read pointer, `jsr print_char`, and increment the read pointer.
5. In the IRQ handler, store the byte read from port A at `buffer,x` with X set to the write pointer, increment it, and save X on the stack around the handler.
6. Put a 256-byte `keymap` in ROM at `$FD00` that maps each scan code to its ASCII character, or `?` for the rest.
7. Translate each scan code in the handler with `tax` then `lda keymap,x` before buffering it.
8. Type and see each key followed by `?` and the key again, from the `F0` release code.
9. Add a `kb_flags` byte with a RELEASE bit: on `F0`, set the flag and skip buffering.
10. When RELEASE is set, clear it, read and ignore the next scan code, which still clears the interrupt.
11. Fix the typo `$0F` to `$F0` and see only key presses printed.
12. Add a SHIFT bit, set when left shift (`$12`) or right shift (`$59`) is pressed and cleared when either is released.
13. Add a second table `keymap_shifted` holding capitals and symbols, and use it with `lda keymap_shifted,x` whenever SHIFT is set.
14. Hold shift and type to see capital letters.

## Stage 16 — SPI and a temperature sensor

1. Pick a BME280 temperature, humidity and pressure sensor on a breakout board that level-shifts its 3.3 V signals to 5 V.
2. Power the breakout from +5 V and ground.
3. Wire its CS, SCK, MOSI and MISO pins to four port A pins on the VIA.
4. Define a bit mask per signal, start with CS high, and set DDRA so CS, SCK and MOSI are outputs and MISO is an input.
5. Bit-bang a read of the chip-ID register: pull CS low, put each bit of `$D0` on MOSI, and raise SCK to send it (SPI mode 0, sampled on the rising edge).
6. Send 8 more clock pulses to clock the answer back on MISO, then raise CS.
7. Decode the bus with the oscilloscope's SPI mode and see `$D0` go out on MOSI while `$FF` comes back, then `$60`, the chip ID, on MISO.
8. Write a `spi_transceive` subroutine that shifts A out on MOSI through the carry while shifting MISO into a receive byte, 8 times.
9. Configure the sensor by writing the config register (`$75`) and the measurement-control register (`$74`) in one CS-low transaction.
10. In a timed loop, pull CS low, send `$FA`, then read two bytes (temperature MSB at `$FA`, then LSB, thanks to auto-increment) into `value`.
11. Raise CS, clear the LCD and display the raw 16-bit reading with `print_num`.
12. Warm the sensor by hand and cool it with ice to see the raw number rise and fall.
13. Read the six temperature calibration registers and port the datasheet's compensation function to assembly to display °C.
14. Read the third byte for the full 20-bit temperature, and compare with a thermocouple: about 25.4 °C on both.

## Stage 17 — Timers and ticks

1. Wire an LED to PA0 and blink it by writing 0 to port A, then alternating `inc PORTA` and `dec PORTA`.
2. Add a `delay` subroutine with an X countdown loop of 255 `nop`s, and measure a 276 Hz blink on the scope, too fast to see.
3. Wrap it in an outer Y loop of 255 so the blink becomes visible, at the cost of a busy CPU and a hard-to-predict period.
4. Define `T1CL = $6004`, `T1CH = $6005`, `ACR = $600B`, `IFR = $600D` and `IER = $600E`.
5. Write `$00` to ACR to put timer 1 in one-shot mode.
6. Rewrite `delay` to load `$50` into T1CL and then `$C3` into T1CH, which starts a 50,000-cycle (50 ms) countdown.
7. Wait with `bit IFR` / `bvc`, since timer 1's flag is bit 6, then read T1CL to clear the flag, and see the LED blink about 10 times per second.
8. Switch to free-run mode by setting ACR to `%01000000`, so the timer reloads itself from its latches.
9. Load `$270E` (9,998, since the period is N+2 cycles) for an interrupt exactly every 10 ms.
10. Enable the timer 1 interrupt with `$C0` in IER, point the IRQ vector at a handler, and add `cli`.
11. In the handler, clear the flag with `bit T1CL` and increment a 32-bit `ticks` counter in zero page at `$00`–`$03`.
12. In the main loop, `sec`, `lda ticks`, `sbc toggle_time`, `cmp #25` to see whether 250 ms have passed.
13. When they have, flip the LED with `eor #1` on port A and save the low byte of `ticks` as the new `toggle_time`.
14. Check on the scope that the LED toggles every 250 ms (2 Hz).
15. Split the work into `update_led` and an `update_lcd` that prints `ticks` every 100 ticks (1 s), both called from a main loop.

## Stage 18 — Receiving RS-232 serial

1. Connect a USB-to-serial adapter as the DTE, and probe its DB-9 transmit-data pin 3 against signal ground on pin 5.
2. See the idle line sit at about −6 V (mark, binary 1) and swing above +3 V (space, binary 0) when a key is typed.
3. Set the terminal to 9600 baud, 8 data bits, no parity and 1 stop bit, so one bit lasts about 104 µs.
4. Decode one frame on the scope, a start bit then 8 data bits LSB first then a stop bit, to read `$42`, a capital B.
5. Build a level shifter with an NPN transistor: emitter to ground, the RS-232 line into the base through 10 kΩ, and the collector pulled up to +5 V through 10 kΩ.
6. Check on the scope that the output swings between 0 V and 5 V, and wire it to PA6 so `bit PORTA` copies it into the overflow flag.
7. Set PA6 as an input and wait for a start bit with `bit PORTA` / `bvs` while the line is idle high.
8. Print an X per start bit to prove reception, after fixing the loop from `bvc` to `bvs`.
9. Read 8 bits in an X-counted loop, turning the overflow flag into the carry with `sec` or `clc`, then `ror` it into A, since the LSB arrives first.
10. Add two `nop`s on the "1" path so both branches take the same number of cycles, about 39 or 40 per bit.
11. Write a `bit_delay` subroutine that loops 13 times at 5 cycles each, so each bit takes about 104 cycles at 1 MHz.
12. Add a `half_bit_delay` right after the start bit so every bit is sampled in its middle.
13. Print each received byte with `print_char`, and assemble with `-c02` for the `phx`/`plx` instructions.
14. Type in the terminal and see the characters appear on the LCD.

## Stage 19 — A charge pump for higher voltages

1. Charge a 1 µF capacitor from a 9 V battery and put it in series with the battery to read nearly 18 V.
2. Add a second capacitor across the output so the voltage holds while the first capacitor is swapped out to recharge.
3. Wire a double-throw switch that alternately puts the capacitor across the battery and in series with the output, and flip it fast to hold about 18 V.
4. Replace the switch with an astable 555 timer whose output swings between 0 V and 9 V.
5. Feed the 555 output into a capacitor whose other side goes to +9 V through a diode, so that node swings between about 9 V and 18 V.
6. Add a second diode into a capacitor to ground so the output holds a steady, roughly doubled voltage (about 15 V measured), with a ripple of about 0.25 V.
7. Build an inverted clock with a MOSFET: 555 output to the gate, source to ground, and drain pulled up through 1 kΩ.
8. Drive the second capacitor with the inverted clock and add a third diode and capacitor to triple the voltage, measuring a little over 20 V.
9. Chain many stages on a larger breadboard, alternating the two clocks, and measure 110 V from one 9 V battery.
10. Touch the output to show the voltage collapses, because so little energy is stored.
11. Note the use case: making the ±10–15 V levels of RS-232 from a 5 V supply.

## Stage 20 — Transmitting with a MAX232

1. Seat a MAX232 with +5 V on pin 16 and ground on pin 15.
2. Add its four 1 µF charge-pump capacitors: C1 between pins 1 and 3, C2 between pins 4 and 5, V+ storage from pin 2 to ground, and V− storage from pin 6 to ground.
3. Move the received-data line from the transistor to R1IN (pin 13), and wire R1OUT (pin 12) to the VIA input.
4. Remove the old transistor level shifter and check that typing in the terminal still reaches the computer.
5. Wire T1OUT (pin 14) to the DB-9 pin 2, which carries data from the DCE to the terminal, and T1IN (pin 11) to PA0.
6. Set PA0 high at startup so the line idles at the RS-232 mark level, about −7 V.
7. Put the character to send, `"*"`, in RAM at `$0200`, then load A with `1` as the PA0 bit mask.
8. Send the start bit with `trb PORTA`, which clears only PA0 and leaves the other port A bits alone.
9. Loop 8 times: `bit_delay`, `ror $0200` to move the next bit into the carry, then `tsb PORTA` for a 1 or `trb PORTA` for a 0.
10. Wait one more bit time, raise PA0 with `tsb` for the stop bit, and wait again.
11. Reset and see an asterisk in the terminal, while the scope shows the MAX232 output swinging about ±7 V.
12. Note the limits of software serial: delay-loop timing that is hard to change, and a CPU that cannot do anything else or receive while sending, which calls for a UART.

## Stage 21 — Wiring a 6551 UART

1. Seat a 65C51 ACIA (UART) with power on pin 15 and ground on pin 1, with the computer powered off.
2. Connect the MAX232's R1OUT to the UART's RxD and the UART's TxD to the MAX232's T1IN, leaving the handshake pins unused.
3. Add the baud-rate crystal: a 1.8432 MHz crystal and a 1 MΩ resistor across pins 6 and 7, and a 30 pF capacitor from pin 6 to ground.
4. Wire the UART's D0–D7 (pins 18–25) to the data bus.
5. Map the UART at `$5000`: CS1B (pin 3) to the NAND output that goes low when A15 is 0 and A14 is 1, and CS0 (pin 2) to A12 (CPU pin 22).
6. Keep clear of `$7000`–`$7FFF`, where A13 and A12 are both high and would select the VIA and the UART at once.
7. Wire RS0 (pin 13) to A0 and RS1 (pin 14) to A1 to reach its four registers.
8. Connect R/W (pin 28) to the CPU's R/W (pin 34), PHI2 (pin 27) to the 1 MHz clock, and RESB (pin 4) to the reset button.
9. Leave the UART's IRQB disconnected, since the VIA already uses the CPU's IRQ line.
10. Check the wiring and fix the data bus, which was connected in reverse (D0 to D7).
11. Define `ACIA_DATA = $5000`, `ACIA_STATUS = $5001`, `ACIA_CMD = $5002` and `ACIA_CTRL = $5003`, reached with plain loads and stores.

## Stage 22 — Talking through the UART

1. Delete the bit-banged serial code and keep only the LCD routines.
2. Reset the 6551 at startup by writing any value, such as `0`, to the status register at `$5001`.
3. Write `$1F` to the control register for 19,200 baud, 8 data bits, 1 stop bit, and the internal baud-rate clock for receiving.
4. Write `$0B` to the command register for no parity, no echo, both UART interrupts disabled, and DTR active.
5. Wait for input by reading the status register and looping on `and #$08` / `beq` until the receive-data-register-full bit is set.
6. Read the byte from the data register at `$5000` and `jsr print_char` to show it on the LCD.
7. Set the terminal to 19,200 8N1, type, and see the characters on the LCD.
8. Write a `send_char` subroutine that stores A to the data register and waits on `and #$10` for the transmit-register-empty bit, saving A on the stack.
9. Echo every received byte back with `send_char`, then send a null-terminated "Hello, world!" message at startup with an X-indexed loop.
10. See the echo work but the message never arrive, because the WDC 65C51's transmit-empty bit always reads 1.
11. Swap in an original 1981 AMI 6551, with its DCD pin grounded, to confirm the message prints and the code is correct.
12. Put the WDC chip back and replace the status check with a `tx_delay` loop of 100 iterations, about 520 cycles, the time for 10 bits at 19,200 baud.
13. Reset and see "Hello, world!" in the terminal and the echo working, with no bit-level timing left in the CPU.
