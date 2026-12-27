# Electronic

An electronics workbench that accepts mods, and the game made of mods that runs on it: the player builds a 6502 computer on a breadboard and programs it, advancing through a tech tree. `Docs/Spec/scenarios.md` is the source material for what there is to learn and build.

## Language

**Build**:
What is placed on one workbench: parts, wires, where their controls are set, and the contents of programmable chips. It is what is saved, and what an **undo step** takes back, controls aside; whatever only exists while the power is on (levels, registers, memory) is not part of it. The **main build** is the player's computer, one continuous build that grows as the game advances; each product in progress has a build of its own.
_Avoid_: Circuit, project, save

**Undo step**:
One change the player made to the build, which an undo takes back and a redo makes again: a part placed, removed, moved or turned, a wire drawn, bent or removed, a chip moved to the programmer or written from the editor. What was refused or changed nothing is not one. Taking a step back restores only what that step changed: a part removed comes back as it was, at its grade, with its program and where its controls were set. An undo or a redo moves copies between the build and the inventory as the change it takes back did, and touches nothing else of the playthrough: money, unlocked techs and records stay as they are. When the copy it needs is no longer in the inventory, the player may buy one at the step's grade; otherwise nothing happens and the step stays. Like any change to the build, it breaks the trial. Operating a control is not an undo step, and an undo never sets one back on a part that stays in place. Burning out is not one either, and no undo repairs a part: it stays burnt wherever an undo moves it, and like any burnt-out part it is lost, not put back in the inventory, when an undo takes it off the build. Each workbench keeps its own steps to undo and to redo for the whole **session**, however many there are; switching the power on or off leaves them as they are, and an undo is allowed while the build runs.
_Avoid_: Action, history entry, edit

**Session**:
The time one playthrough stays open, from the moment the player opens it, new or saved, until they go back to the main menu or close the game. Undo steps live as long as the session; opening the playthrough again starts with none.
_Avoid_: Run, play session

**Validation**:
A continuous check the game runs on the build while it is running, such as a stream of small transactions to handle fast or a large volume of data to process. It supplies its inputs, if it has any, always through a part such as a chip, a drive or an Arduino, which the player buys like any other and the validation fills; some have none and only watch what the build does. It knows a correct answer when it sees one. On the main build it judges silently: a wrong answer simply does not count, nothing lists what went wrong, and the game only speaks up to announce that a tech has succeeded or is unlocked; short of that, the player sees no more than the current trial growing or starting over, in the Instruction panel. On the main build it is a tool the techs use to tell when they succeed: it runs only while an unlocked tech has a **success condition** on it still unmet, and stops for good once none has. An order runs it on its product at delivery.
_Avoid_: Workload, mission, objective, job, test

**Validation parameter**:
A value a success condition gives its validation, beside its name, such as the message a display should show: the validation takes from it its trial length and its judge, or refuses it. Two techs that give a validation the same values share its judge, its trial and its records; different values make each tech's own, as if they were two validations. An unknown, a missing or a refused parameter is a load error.
_Avoid_: Argument, option, setting

**Interface part**:
A part a validation watches the build through, and drives it through if it has inputs to send, such as the Arduino Mega for the NOP validation: the only thing its judge reads, never nets, wires or the inside of a chip, so it can tell a symptom but never a cause. A validation may read every copy of its interface part at once, in the order they lie along the workbench, as Blink and Rotation read the eight LEDs of port B. A validation a tech still needs runs as soon as its interface part is on the running main build, with nothing to start.
_Avoid_: Probe, sensor, port

**Judge**:
The half of a validation that reads its interface part as the build runs and says what it sees: a trial may start, a work unit, or a gap that breaks the trial, which it keeps as what it expected and what it received, for the hints. It is silent: what it says goes to the rules, never to the player.
_Avoid_: Checker, grader, oracle

**Run observer**:
What a mod gives the program to watch parts it names while the build runs: it reads what they show and changes nothing. A **judge** watches its interface part through one; the program itself knows no validation.
_Avoid_: Listener, watcher, probe, hook

**Work unit**:
One correct answer the build gives to a validation.
_Avoid_: Point, task

**Trial**:
A run of work units in a row, of a length the validation sets, over which its metrics are taken. A wrong answer, a missing answer or a change to the build breaks it and a new one starts; the simulation itself goes on untouched. Operating a control is not a change to the build and leaves it running. Nor does a part burning out break it by itself: the validation judges what the build does from then on. Only a complete trial can meet a success condition.
_Avoid_: Window, batch, packet, streak

**Metric**:
A measure of how efficiently a part of the build handles a validation, taken over simulated time: work units per second, latency of a transaction, cycles per work unit, energy lost per work unit. It measures the circuit and the program, not the computer the game runs on.
_Avoid_: Score, stat

**Success condition**:
What a tech asks of one of its validations to succeed: one of its metrics reaching a threshold over a complete trial. It is met once, for good, and the validation stops answering to that tech from then on.
_Avoid_: Goal, target, requirement

**Record**:
The value each metric of a validation took over the trial that met a tech's success condition, kept with that tech. It never changes afterwards; leaving the game running earns nothing.
_Avoid_: High score, high-water mark, research

**Tech**:
One node of the tech tree that the player unlocks once all of its unlock conditions are met, and that never locks again; it carries the explanation of what to build or program next, and the success conditions, on validations, that show whether it works. It may also open part of the desktop, such as the editor or its assembly. It unlocks parts, each at a grade, which go on sale in the Shop, each either as soon as it unlocks, as what its explanation has the player build or wire, or once it is completed, as better grades and parts for later. It hands out no parts; the money it pays buys them.
_Avoid_: Mission, objective, step, stage

**Succeeded tech**:
A tech whose success conditions are all met. It stays so whatever becomes of the build afterwards, and its validations no longer judge the build for it. The game announces it once, and marks the tech in the Instruction panel and the tech tree. A tech without a validation never succeeds, and nothing says that it has not: the game cannot tell, even when all its parts to place are there.
_Avoid_: Validated, checked, done

**Completed tech**:
A tech once a tech that follows it in the tech tree has unlocked. The parts it unlocks, each at its grade, then go on sale in the Shop. It is not a succeeded tech: a tech without a validation completes too, and the last tech of the tree never does.
_Avoid_: Done, finished, succeeded tech

**Unlock condition**:
What a tech waits for before it unlocks: another tech succeeded. A tech with no unlock condition is unlocked when the playthrough starts.
_Avoid_: Gesture, trigger, requirement, milestone

**Tech tree**:
The graph of techs and their prerequisites, which follow from their unlock conditions; it is the only way the game advances. Its panel lists every tech, unlocked or not, with its unlock conditions, its success conditions and, once met, their records; choosing an unlocked tech shows its explanation in the Instruction panel.
_Avoid_: Campaign, stages, levels

**Instruction panel**:
The panel of the desktop that shows the explanation of one tech, its hints, and how far the player is with it: the current trial of each of its success conditions still unmet, a mark and the record's value on each one met, and its parts to place. It never shows the trial of another tech's validation, nor says why a trial does not grow, which only a hint does. The player chooses which tech, among the techs unlocked, there or in the tech tree; a locked tech cannot be chosen. A new playthrough shows its first tech, and nothing but the player changes what is shown: an unlock is only announced, the announcement opens the new explanation when clicked, and the tech is marked as new, in the panel's list and in the tech tree, until the player opens it. A playthrough comes back showing the explanation the player left. Not to be confused with a processor's instruction, which the editor's assembly writes as a mnemonic.
_Avoid_: Tech panel, Tech tab, lesson

**Parts to place**:
The parts a tech says its explanation has the player place, each with how many the main build should hold in all, shown in the Instruction panel beside how many it holds now. It only counts: a part counts wherever it sits, wired right or not, burnt out or not, but not a ghost part or a pending part, and the count falls when one is removed. It is not a shopping list: the player buys what they choose, spares included, and it leaves wires out. A tech may have none. The player opens and closes the list, and with it the offer to buy what is missing; its title shows the total while it is closed, a part placed in excess left out of it; whether the list of each tech is closed is part of the playthrough.
_Avoid_: Checklist, steps, objectives, batch

**Hint**:
Advice the player asks for, free and only on request: first what the game saw (what was sent, what was expected, what came back), then written pointers for the tech, each more precise than the last. Each time the player asks, the game says again what its judge saw and shows the next pointer; pointers already shown stay with the tech. Only techs with a validation have hints. A succeeded tech keeps the pointers already shown, but no judge looks at its build any more, so the game no longer says what it saw.
_Avoid_: Tip, help, clue

**Explanation**:
What a tech says of what to build or program next, one text per language, written by the mod that brings the tech or by a mod that translates it: headings, paragraphs, lists, tables and code, references that point at a part or one of its pins on the workbench and in the inventory, **figures**, and **named values**. The game shows the English one when the player's language has none. A figure that highlights pins shows, in the Instruction panel only, how each stands against the tech's **expected connections**: yellow, green or red, live on the main build. It is the one place that says a leg is wrong, and it names no cause beyond "this leg".
_Avoid_: Description, lesson, help page

**Figure**:
A drawing that an explanation or a Datasheet shows among its text, such as the pinout of a part. The text names it and the mod it comes from, and that mod draws it.
_Avoid_: Image, picture, diagram

**Expected connection**:
What a tech declares, in its data and not in its explanation, that a pin of a part should be joined to: another pin, the plus or minus rail, or either through a resistor or a push-button, with several links required together and several targets accepted for one link (the EEPROM's CE is held low, then joined to a NAND gate's output). It only says which **Nets** the pin should share, never levels, a switch or a push-button counting as open whatever its position, and it is read from the main build's topology whenever that changes, power on or off, to colour the legs of the explanation's figures: green when every link is there and none is forbidden, red when a forbidden one is made or the pin is joined only to what is not expected, yellow otherwise (part not placed, nothing joined, a link started but incomplete, or nothing declared for the pin, as for a problem the explanation leaves to the player). A Validation never reads it, and nothing is ticked or counted from it.
_Avoid_: Wiring check, expected wiring, connection rule, solution

**Named value**:
A value of the game's data that an explanation or a hint quotes by name, such as a part's price or the money a tech pays, so the text never repeats a number that may change; the name starts with the mod that gives the value; it is shown in the player's language. It comes from data and settings only, never from what the build is doing.
_Avoid_: Variable, placeholder, constant

**Seed**:
The number the game draws a validation's inputs and the build's noise from; the same seed gives exactly the same run, so the player can replay one to find a bug. Each power-up takes a new one.
_Avoid_: Random seed, graine

**Part**:
Anything the player places in the build: a chip, a resistor, an LED, a button, a wire, a cable, an off-board module. A part can burn out when it is pushed past its limits: what burnt in it stops working until the part is replaced, and the rest of it goes on. An LED or a resistor is then dead; an LCD whose backlight burnt still shows its text, unlit. Either way the whole part counts as burnt out. The player sees it burn out: a cloud of smoke at that moment, then a discreet **burn mark** that stays on the part, wherever it goes and after the playthrough is opened again, and an announcement that names what burnt and why, never how to repair it: a part whose element has a name (the 8×2 LCD's backlight) announces that name alone. A part taken off the build is lost, not put back in the Inventory.
_Avoid_: Component, item, piece

**Package**:
How a part sits on the workbench: where its pins and holes are, and what it plugs into. A **free** package has its pins and holes where its mod puts them, as a breadboard or an oscilloscope does; a **wire** has two ends that plug into holes or onto pins, with one conductor or several (a **cable**); a part with **two leads** goes from one hole to another; a **DIP** straddles the groove of a breadboard; a **module** has its pins in one row. A part with a free package plugs into another only if its mod says so, and never when it has holes itself. The program knows a wire by its package, and what holds other parts by its holes.
_Avoid_: Footprint, case, shape

**Name**:
What the player calls a placed part, such as "Reset" for a push button: at most 24 characters, spaces trimmed at both ends, twins allowed, never translated. It is not the name of the part's model, which a mod gives and the game translates: the model's name stays on the **Datasheet**, in a part's tooltip and beside the Name in messages ("Reset (Push button)"). An empty Name is none, and the part shows its model's name again. Any part placed can have one, a mod's and a breadboard included, a **Ghost part** keeping the one it had; wires and cables cannot. It sits on the workbench in place of the name written on the part, or on a small label beside it when the part writes none, as legible as the names of its pins, and in the **Control panel** as its section's whole title. It follows the part wherever it goes, the **Programmer** included, and is lost when the part goes back to the **Inventory**, though an undo of that removal brings it back. Giving or changing one is not an **Undo step** and does not break the **Trial**, as operating a **Control** does not: it is allowed while the build runs and the circuit is not compiled again. Saved with the build.
_Avoid_: Label, title, nickname, tag, rename

**Ghost part**:
A part placed in a build that the game no longer knows as it was placed: a mod that brought it or changed it is missing from the playthrough, or a mod has changed its shape. It keeps its place and its wires, nothing is lost, but its workbench cannot be switched on until the player removes it or brings the mod back.
_Avoid_: Missing part, unknown part, placeholder

**Pending part**:
A part a blueprint placed before the playthrough unlocked the tech it comes from. It is drawn as an outline and takes no part in the simulation: its wires stay connected, its pins are left floating, and the workbench can still be switched on. It is installed by itself once its tech unlocks, taken from the inventory or bought, and can be removed for free until then.
_Avoid_: Ghost part, placeholder, locked part

**Hand**:
What holds the one part the player has taken from the inventory, or from the **Parts list**, to place on the workbench, until they place it or put it back. The copy in hand still counts in the inventory: only placing it takes it out.
_Avoid_: Cursor, clipboard, picked part, selection

**Parts list**:
What the player takes parts from when the **Game mode** sets no limit on them, as in the **Sandbox**, or when none of the playthrough's mods brings one: every part of the mods in use, with no count and no price. The program shows it itself. In a **Career** the **Inventory** takes its place.
_Avoid_: Inventory, palette, catalogue, toolbox

**Placement preview**:
The part in the player's hand, or a placed part they are dragging to move it, shown on the workbench where it would land if they let go now, and marked when it cannot go there. It is not part of the build, and is seen only while the pointer is over the workbench.
_Avoid_: Ghost part, ghost, pending part

**Orientation**:
Which way a part is turned on the workbench, in quarter turns. It is part of the build. A part with two leads has none of its own: the two holes its leads are in say which way it lies. Each end of a cable whose plugs are in a row has its own, which says where its plug 1 lies.
_Avoid_: Rotation, direction, angle

**Inventory**:
The copies of parts the player owns but has not placed, each at its grade. Every copy in it was bought in the Shop: no tech hands parts out. Placing a part takes one copy out, removing an intact part puts it back, and a burnt-out part or a **Damaged chip** is lost when it is removed.
_Avoid_: Stock

**Playthrough**:
One game the player has going, in one **game mode**, from its start onward: the name the player gives it, its main build, the mods it runs with, where the panels of its drawers sit and which panels the player closed, and what its game mode and its mods keep, such as, in the Career, the products in progress, the records and unlocked techs, the money, the inventory and orders, and the explanation the Instruction panel shows, and, for each tech, which Sections of its explanation are open and whether its parts to place are closed. The player can keep several side by side. Quitting cuts the power: a playthrough comes back with every workbench switched off, so what only lived while the build ran, such as the contents of memory and the current trial, is gone. In French, and in the French menu, it is a « partie »; the English menu says "New game" and "Saved games".
_Avoid_: Career, save, slot, profile, game

**Desktop**:
The player's computer, where they deal with everything that is not built: the editor and the consoles, buying parts and grades, customers and their orders, the tech tree with its records and hints. It is not a place apart from the workbench: each of these is a panel kept in a drawer around the workbench on screen.
_Avoid_: Workstation, desk, menu, PC

**Panel**:
What a tab of a **drawer** shows: one tool of the desktop, such as the Shop or the Editor, or the **face** of an instrument. A mod brings it and says when the playthrough has it, such as the Editor once a tech opens it; the program places it. A panel the playthrough no longer has, such as the face of an instrument taken off the build, loses its tab and finds its place again when it comes back. Most have one copy; a panel such as the Datasheet has one for each thing it shows, each with its own tab, so that several are read side by side.
_Avoid_: Window, pane, view, widget

**Drawer**:
One of the four edges of the screen around the workbench (left, right, top, bottom) that holds panels as tabs, in one or more tab groups side by side along its edge: the desktop's panels, the control panel among them, and the enlarged faces of instruments. It folds away and can be resized as a whole, all its tab groups at once, and the player drags a tab from one drawer to another. Where each panel sits is part of the playthrough.
_Avoid_: Dock, sidebar, pane, tray

**View menu**:
The menu of the top bar that lists every panel of the desktop the playthrough has, apart from Datasheets, ticking those open. Choosing a ticked one closes it; choosing another reopens it where it was. The player also closes a panel from its tab, and a closed panel stays closed until they reopen it or an action needs it.
_Avoid_: Panel list, window menu

**Datasheet menu**:
The menu of the top bar, next to the View menu, that lists the Datasheets of the parts the player knows, ticking those open. Choosing a ticked one closes its Datasheet; choosing another opens it, as a tab of the group the last one opened is in, and the player drags it beside another to read both. Greyed when the player knows no part.
_Avoid_: Part list, Datasheet picker

**Section**:
A part of an explanation under its own heading, which the player opens and closes. Which Sections of each tech are open is part of the playthrough.
_Avoid_: Drawer

**Tab group**:
A run of tabs within a drawer that shows one of them at a time, beside the drawer's other tab groups along its edge: across in the top and bottom drawers, stacked in the left and right ones. The player makes one by dropping a tab on an end of a drawer's open body, and a tab group with no tab left is gone. A tab group keeps the place of its panels not shown yet, so each appears where the player left it. A drawer starts with one.
_Avoid_: Pane, stack, split

**Zoom**:
How close the player looks. On the workbench it goes with where the view is moved, and decides whether pins' names are legible. On a panel it is the scale of everything the panel shows, text and drawings alike, except that pixel lettering goes to the nearest size at which it is sharp; it follows the panel from drawer to drawer, never changes the size of its drawer or tab group, and belongs to the player rather than to a playthrough, so every playthrough shows that panel at the same zoom.
_Avoid_: Scale, magnification, font size

**Palette**:
The set of colours of everything around the workbench: the main menu, the top bar, the drawers with their panels, the notices. The player picks one among the game's own; it changes colours alone, never shapes, places or how the workbench is drawn. It belongs to the player rather than to a playthrough, so every playthrough shows in the same one.
_Avoid_: Theme, skin, colour scheme

**Display**:
How the game fills the screen, full screen or a window. Like the Palette it belongs to the player, set in the Options of the main menu; the window is the default.

**Editor**:
Where the player writes what the build will hold: a chip's assembly source, its bytes in hex, the sketch an Arduino runs. From it a program is assembled and written into a chip through the programmer. The bytes it holds for a chip are its **image**, 32 KiB in the first milestone, kept with the playthrough; it has its own undo, apart from the build's.
_Avoid_: IDE, code window

**Assembly**:
The editor's way of writing a chip's program as mnemonics, labels and directives, assembled into bytes, rather than typing the bytes in hex. A tech opens it once the player has written a program byte by byte.
_Avoid_: Assembler mode, ASM editor, code mode

**Assembler**:
What turns an assembly source into the bytes a chip holds, for one processor: the processor's part names it. Besides the bytes it says which line each address came from, where each error lies (line and column), and what each piece of the source is (mnemonic, operand, label, directive, number, string, comment) so the editor can colour it; it may come with a disassembler, which reads bytes back into mnemonics. The core mod's follows the syntax of vasm's oldstyle module, which the videos use.
_Avoid_: Compiler, assembler engine, toolchain

**Console**:
Where the machine writes: the live stream of characters an instrument sends out, such as the Arduino logging the bus cycles it reads or the build talking through a serial adapter, and the keys the player types back to it. It shows only its last lines, and says so when some are missing: the instrument missed them, too slow for the clock, or wrote faster than the Console read. Nothing in it is kept.
_Avoid_: Terminal, serial monitor, log

**Calculator**:
A panel of the desktop, there from the start of a playthrough, that shows a value in binary, hex and decimal at once, 8 or 16 bits wide, unsigned or signed as two's complement, and lets the player type it in any of them. It also computes a value from two others (adding, subtracting, the logical operations, shifts and rotations) at that width, and shows the carry, zero, negative and overflow flags a 6502 would set for it. It touches nothing of the build, and nothing it holds is kept.
_Avoid_: Converter, tool

**Opcode sheet**:
A panel of the desktop that shows the instruction set of one processor the player knows (see Datasheet): each instruction with a short description and the flags it changes, and each of its addressing modes with its opcode, bytes and cycles, plus the cycles a page crossed or a branch taken adds. The player reads it by mnemonic, or as a grid of the 256 opcodes, undefined ones included, to decode raw bytes. The processor and the way it is read are kept with the playthrough. Not to be confused with the Instruction panel, which shows a tech's explanation.
_Avoid_: Opcode table, instruction reference, cheat sheet

**Datasheet**:
A panel of the desktop that shows one part the player knows: there is at most one for each part, which the player opens from the Datasheet menu of the top bar or from the part wherever it appears, and closes like any panel: what the game draws from the part's data (its pinout, its pins, its grades and what sets them apart) and, when the part's mod wrote one, a text per language like an explanation's. Every part has one, even with no text. The parts the player knows are those a tech of the playthrough put on sale and those in one of its builds or its inventory. Which Datasheets are open, and where, is kept with the playthrough.
_Avoid_: Tech sheet, part sheet, spec sheet

**Contact**:
Two pins of a part that a **Control** joins in one of its positions, and no other, such as the two sides of a push-button while it is pressed. With no control, it is bare metal and always joins them.
_Avoid_: Switch (a kind of control), relay, connection

**Control**:
A knob, switch or button on a part that the player operates by hand while the build runs, such as the clock module's frequency selector, its run/step switch and its step button. Where a control is set is kept and saved with the build (a push-button always as released), but operating it is not changing the build: the circuit stays as it is and the trial runs on. A grade may open only some positions of a selector. A knob, such as a potentiometer's, turns by pressing it and dragging, up or to the right for clockwise, through every position between its two stops, and starts where its part says. A control may have no place on its part: it is then set from a panel only, such as the part's **face**.
_Avoid_: Setting, knob, input, widget

**Control panel**:
A panel of the desktop, there from the start of a playthrough, that gathers what the player operates by hand on the workbench on screen: its power switch first, then one titled section per part placed that has a control, and one for each **programmer**, in the order they were placed. A section shows every control of its part, or the chip the programmer holds with the read and write buttons. A part gets its section by what its data declares, a mod's part included. A section is titled by the part's **Name** when it has one, and otherwise by its model's name; only the copies with no Name are told apart by a number, and only when there are several, so that of two push buttons one named "Reset" reads "Reset" and "Push button". The player renames a part by double-clicking its section's title. Pointing at a section highlights its part on the workbench. It is a second place to operate a control, never the only one, the first being the part on the workbench or another panel of its mod: all always show the same value.
_Avoid_: Control window, dashboard, console

**Equipment**:
A part that serves on the workbench and is never put into a product, such as an instrument, the programmer or the clock module. Like any part, each copy is bought at a grade and keeps it: buying a better grade buys one more copy at that grade and leaves the copies already owned or placed as they were.
_Avoid_: Tool, device, gear

**Face**:
The enlarged front of an instrument, shown as a panel in a drawer. Its tab appears once the part is placed, and the player opens it by that tab; a click on the part on the workbench only selects it. The Arduino Mega's shows each of its pins with its live level and the text of the sketch it runs. It changes nothing in the build. The Arduino Mega's only shows its **reading** and the levels of its pins; the oscilloscope's, its screen, also sets the instrument's controls, those that have no place on its front included.
_Avoid_: Front panel, inspector, detail view

**Grade**:
A better or worse version of the same part, with different electrical or measuring qualities: a clock module that goes faster, an oscilloscope with more bandwidth. Every part has at least one; a part that declares none has a single standard grade. What the Shop sells is a part at a grade, the lowest or a better one, each on its own; everywhere else a part at any grade is still that part. Each copy of a part, equipment included, is bought at a grade and keeps it. A worse grade never fails at random; it only behaves worse.
_Avoid_: Quality, tier, level, rarity

**Instrument**:
An off-board part the player wires to the build to watch it or drive it: an Arduino logging the bus, an oscilloscope, a multimeter, a power supply, a signal generator, a serial adapter. It reads only its own pins, and like any part it loads the circuit it touches, except by a pin that only watches a signal, such as a **probe**'s tip, which changes nothing in what the build does.
_Avoid_: Tool, probe, device

**Oscilloscope**:
The instrument that draws the voltage of a hole over time, on two channels at once, each read by its own **probe**. It starts its drawing where the signal crosses a level the player chooses, and measures the frequency, the rise time and the highest and lowest voltage by itself; two cursors measure the rest. Its **face** is where the player sets it. Its grades differ by bandwidth: a lower one draws an edge slower and its ringing smaller than they are.
_Avoid_: Scope, logic analyser

**Probe**:
One of the two leads that come with an oscilloscope, bought and removed with it. It has two ends the player places, its tip in the hole to read and its ground in a hole joined to ground. More than 2 cm between them distorts what the oscilloscope draws, never what the build does.
_Avoid_: Sensor, clip, ground lead

**Reading**:
What an instrument has measured or a display shows: values under names its part declares, each of a fixed size, which it writes as the build runs and which its drawing, a panel or a validation reads by name: the Arduino Mega's last bus cycles, how many it has read and how many it has missed; the character in each visible cell of an LCD and its contrast. It holds only what the pins do not say, and it is not saved. Skipping one loses nothing; what must be printed in full is read from it before it is overwritten.
_Avoid_: Measurement, sample, log

**Kept data**:
What a placed part keeps with the power off, as bytes or text under names its mod chooses, such as the program of an EEPROM and its source. It is part of the **build**: only a command changes it, as an **undo step**, never the part while it runs. It is lost when the part goes back to the **Inventory**, though an undo of that removal brings it back. The game keeps it without knowing what it means.
_Avoid_: Contents, memory, storage

**LCD**:
A character display the player wires to the build by its pins, such as the 8×1 and the 8×2: a controller (the ST7066U) behind a window of visible cells onto 80 characters of memory. It takes an instruction or a character on the falling edge of E and is then busy for a while, which the busy flag tells; a write that arrives meanwhile is lost, without a message. It forgets what it shows when its supply is cut. It is an instrument by its Reading, which holds what each visible cell shows.
_Avoid_: Screen, display module

**Contrast**:
What sets how dark an LCD's dots are: the voltage VDD − V0, which the controller writes into its Reading. Nothing shows at 3.8 V or less, the dots are pale but legible at 4.2 V, ideal at 4.4 V, the dots that are off start to show at 4.6 V, and at 5.0 V every dot of the lines scanned is a dark rectangle. The player sets it with a potentiometer on V0; an LCD whose V0 is left in the air is blank, because V0 is tied to VDD inside it.
_Avoid_: Brightness, backlight

**Readable screen**:
An LCD that is powered, has its display on and a contrast from 4.2 V to 4.6 V: what a validation counts of what it shows. A judge reads it from the LCD's Reading, never from its pins; turning the potentiometer out of that range makes the screen unreadable and breaks a trial that was open, and turning back does not resume it.
_Avoid_: Visible, legible

**Whole message**:
What the Whole message validation expects of an 8×2 LCD: each line of the message at the start of its own row, the other cells empty. A work unit is a character showing in its place, in any order; a wrong or erased character breaks the trial, and a screen that is not readable counts for nothing, so a contrast set after the writing completes the trial at once.
_Avoid_: Full text

**Busy flag**:
The bit of an LCD's status, read with RS low and R/W high, that is 1 while the controller works on its last instruction; with it the address counter is read.
_Avoid_: Ready bit

**Sketch**:
The program an Arduino runs. In the first milestone it is fixed, supplied by the tech that hands the Arduino out: the bus monitor, which reads the address, the data and R/W at each rising edge of the clock on its pins, and misses the edges that come while it reads. Later the player writes their own in the editor.
_Avoid_: Firmware, script, program

**Programmer**:
A device beside the breadboard that writes a programmable chip: the player moves the chip from the breadboard or the inventory into its holes, on the workbench, writes it from the editor or reads it back into the editor, and puts it back. Its holes are joined to nothing, so a chip in them is out of the circuit unless a wire still feeds its pins, and it moves with the programmer. The chip it holds is shown by its **Name** when it has one. Each programmable chip carries its own program as **kept data**, which goes with it on the workbench and is lost when the chip goes back to the **Inventory**.
_Avoid_: Burner, flasher

**Net**:
A set of points in the build joined by bare metal (breadboard strips, rails, wires, the legs a part joins inside it), which are therefore always at the same level. A switch or a push-button joins its two sides into one net while it is closed or pressed. A resistor or an LED joins two different nets; it does not merge them: a resistor pulls each side towards the voltage of the other, the harder the fewer its ohms, as a pull-up does. Burnt out, neither joins anything any more.
_Avoid_: Node, wire, connection

**Analog net**:
A net whose level is a voltage, at any value and not only near 0 V or 5 V, because a part that only makes sense in volts sets or reads it: a potentiometer, an LED, or a chip pin that takes a voltage, such as the LCD's V0. A net that a resistor joins to an analog net, or to another net that changes, is one too; a pull-up to a supply does not make its net analog. Digital chips still read it as 0 near ground and 1 near 5 V; in between it is an **undefined level** to them.
_Avoid_: Voltage net, analog signal

**Floating net**:
A net that nothing drives: no output, no supply, no resistor that brings it a voltage. It keeps its last voltage for a moment, then has an **undefined level**; one never driven since the power went on has none to keep.
_Avoid_: Open net, disconnected net, high impedance

**Undefined level**:
What a chip meets on a net it can read neither as 0 nor as 1, because the net floats or its voltage lies between the two. The chip reads noise, a 0 or a 1 that changes from one instant to the next and comes from the **Seed**; all the chips reading the net at one instant see the same. Noise never makes an edge.
_Avoid_: Unknown, X, random level

**Contention**:
Two outputs driving one net to opposite levels, or an output driving a net against a supply joined to it by bare metal. The net takes a voltage between the two, nearer the stronger one, or the supply's own; the pins in contention give their chips **Heat**. An output pulling against a resistor or an LED is not in contention.
_Avoid_: Conflict, bus fight, short circuit (reserved for supplies)

**Analog element**:
What inside a part makes the nets of its pins analog: a voltage behind a resistance on one pin, which the part's chip may change; a one-way element between two pins, which lets current through from its anode to its cathode only, above a threshold, as an LED does; or a resistance between two pins that a knob sets, as a potentiometer's two halves. A part may have several.
_Avoid_: Diode (one kind of it), component, source

**Overload**:
How far an element of a part, such as an LED or a resistor, has come towards burning out from too much current. It builds up while the current is above what the element stands, the faster the further above, and never goes down while the power is on; cutting the power clears it. When it is full the element burns out: it lets nothing through any more. An element with no limit never has any.
The element shines too bright while its overload builds up.
_Avoid_: Heat, wear, damage

**Supply**:
What holds a fixed voltage between its two terminals, whatever the current: 5 V between the rails of a powered breadboard or the pins of a power module, 9 V between the terminals of a battery. **Ground** is only the net the other voltages are counted from. Supplies that agree may hold the same nets. When bare metal joins supplies that cannot all hold their voltage, such as a + terminal and its own −, it is a short: the chips on those nets lose their power, and an **Overload** builds up in each of these supplies, so it burns out after 0.5 s of simulated time. A burnt supply holds nothing, and the whole part counts as burnt out: a burnt powered breadboard is an ordinary breadboard, its holes, strips and rails still joined, which a power module can power. Only a short between supplies burns one; a chip's output against a rail is another fault.
_Avoid_: Power source, power supply (the instrument)

**Heat**:
How far a chip has come, from 0 to 100 %, towards burning out from the **contention** of its pins. Only a part in a DIP package with outputs has any: a module, an LCD or an instrument in contention heats the chip it fights, never itself. It rises while pins of the chip do, the faster the more of them, and falls back while none does, settling according to the share of the time spent so; cutting the power clears it. At 100 % the chip burns out: it drives none of its pins and does nothing more. Of chips that would burn out at the same instant for the same contention, only one does, drawn from the **Seed**. What the heat has damaged stays damaged once it has fallen (**Damaged chip**).
_Avoid_: Overload, temperature, wear

**Damaged chip**:
A chip whose **Heat** has reached 25 % and that is not burnt out. Some of the levels its outputs take come out inverted: 1 % of the time once it reached 25 %, 5 % from 50 %, 15 % from 75 %, drawn from the **Seed**. The damage is permanent: the chip keeps the highest step it reached, power off and after the playthrough is opened again, and only a replacement repairs it. It shows a **crack** that grows at each step, with no announcement and no text. It can still go into the **Programmer**, but taken off to the **Inventory** it is lost, as a burnt-out part is; soldered on a **Circuit board**, it is repaired for its price as a burnt one is.
_Avoid_: Faulty chip, broken chip, worn chip

**Potentiometer**:
A part with a knob and three pins: a fixed resistance between its two ends, and a wiper that slides from one to the other as the player turns the knob, dividing the resistance in two. It sets a voltage, such as the one that adjusts an LCD's contrast. Its knob turns through 280°, from the wiper on one end to the wiper on the other, and starts halfway.
_Avoid_: Pot, trimmer, variable resistor

**Crystal oscillator**:
A part that gives a clock at one fixed frequency as long as it is powered, such as the 1 MHz one, with nothing to set. Its edges are far sharper than the clock module's, so a long wire from it rings.
_Avoid_: Crystal, quartz, clock chip

**Ringing**:
What a sharp edge does at the end of a long wire: the voltage overshoots and swings before it settles. On a clock, a swing deep enough counts as extra edges and derails the program, though the level never came back to the opposite one. The length of the wire, bends included, decides it, with how sharp the edge is and how strong the output that makes it: from about 25 cm for the crystal oscillator, and never for the clock module.
_Avoid_: Bounce, noise, echo

**Ground bounce**:
What eight outputs or more of one chip do by going up together: the chip's own ground jumps for an instant, and an output that should stay low gives a false pulse. A **decoupling capacitor** close to the chip prevents it.
_Avoid_: Ringing, power glitch

**Capacitor**:
A part with two pins that stores charge and gives it back: the voltage between its pins cannot jump, it only moves as current flows in or out. In French, always *capaciteur*.
_Avoid_: Condenser; in French, *condensateur*

**Decoupling capacitor**:
A capacitor placed between plus and minus close to a chip, which gives it the brief current its outputs need when they switch. Its value and its distance decide whether it protects the chip: one of 0.1 µF does up to about 5 cm when eight outputs go up, one of 100 pF never does, and two a little farther may do it together.
_Avoid_: Bypass capacitor, filter

**Simulation speed**:
How much simulated time passes for each real second; it only changes how long the player waits, never the metrics. Distinct from the build's clock frequency, which is a property of the circuit.
_Avoid_: Clock speed, game speed

**Workbench**:
A surface where the player places parts; what stands on it is a build. The main build has one, and each product in progress has its own. Only the workbench on screen is simulated.
_Avoid_: Bench, table, slot

**Part test bench**:
A small simulator of its own, shipped to modders, on which a test places a part, wires its pins to nets, drives them, advances simulated time and reads the levels, with a fixed seed. It is a tool for writing parts, not a place in the game: the player never sees it, and it is not a workbench.
_Avoid_: Workbench, test harness, sandbox

**Breadboard**:
A part that holds other parts: its strips and rails join what is plugged into them into nets. A workbench can hold several, joined by wires. It moves with everything it holds, and goes back to the inventory only once it is empty.
_Avoid_: Board, protoboard, support

**Powered breadboard**:
A breadboard that is its own 5 V supply: while its workbench is switched on, its + rails are at 5 V and its − rails at ground with nothing wired to them, and each of its strips has one hole more than a standard breadboard's. It is a part of its own, not a grade of the breadboard. Its supply burns out when its + rail is joined to a − rail.
_Avoid_: Premium breadboard

**Strip**:
A short row of a breadboard's holes joined by one piece of metal, on one side of its centre groove, where one pin of a chip meets the wires that go to it.
_Avoid_: Rail, column, row

**Rail**:
A line of holes along a long edge of a breadboard, joined by one piece of metal from end to end and marked + or −, that brings the supply or ground to whatever stands on the board.
_Avoid_: Strip, bus, power line

**Hole**:
A place on a part where a pin or the end of a wire plugs in, such as one of a breadboard's 830. Holes joined by the same piece of metal, a strip or a rail, are on the same net; the part declares which holes each piece of metal joins, and may join them to one of its own pins, as a powered breadboard joins its rails to its supply.
_Avoid_: Socket, slot, contact (what a control closes), tie point

**Pin**:
One of the legs a part plugs in by, into a hole or onto another part. Each has a number, from 1, and a name, such as RESB or PB0, that is never translated. The workbench writes a part's pin names beside its pins once it is drawn large enough to read them, and names the pin under the pointer at any size; a part whose pins only have numbers, such as a resistor, shows none. A group of pins a chip names together, such as the 65C22's port B, is not a pin but a **pin group**.
_Avoid_: Port, broche

**Pin group**:
Pins of a chip that it reads or drives as one number, such as its address, its data or the 65C22's port B. The chip declares it; the player still wires each pin on its own.
_Avoid_: Bus, port, word

**Bend**:
A point the player makes a wire pass through between its two ends, to choose the path it takes. A wire with none goes from one end to the other with a little slack. Bends are part of the build.
_Avoid_: Anchor, waypoint, control point

**Corner**:
A Bend at which the wire turns sharply instead of curving through it. The wire runs straight between two corners, and between a corner and an end of the wire. It is a single point, moved as any Bend is, even when it was made by joining two of them.
_Avoid_: Joined node, double bend, elbow

**Net trace**:
A mode of the workbench: while the player holds Alt with the pointer on a wire, a hole or a pin, the whole net it is on is highlighted (its wires, its holes, the pins joined to it) and the names of those pins are written. It shows the structure of the build, never levels, switched on or off, and a closed switch joins its two sides in it. Off while a part is in hand or a gesture is under way; it is neither an undo step nor part of the build.
_Avoid_: Trace alone (reserved for a Circuit board's tracks), highlight, probe

**Cable**:
A part like a wire with several conductors side by side, whose two ends each have one plug per conductor, in a row or, where its mod says so, each placed apart; conductor *i* joins plug *i* of one end to plug *i* of the other, each into its own net, and never to its neighbours. It is drawn, bent and removed as one wire is, and its bends are shared by all its conductors. Once placed, either of its ends can be moved.
_Avoid_: Ribbon, bus, harness, connector, multi-wire

**Circuit board**:
A part made from a board design: its parts soldered on, its nets turned into traces, and a connector with one pin for each net that leaves it. Programmable chips on it can still go to the programmer; a soldered part that burns out is repaired for its price. Its grade (layers, ground plane) sets how cleanly its traces carry signals.
_Avoid_: PCB, module, card

**Board design**:
What the player keeps to make circuit boards: a blueprint of a build that works, with the positions of its parts and the contents of its programmable chips. The player draws nothing; making a design costs a fixed fee, then each board costs its price. Changing the circuit means making a new design.
_Avoid_: Layout, schematic, revision

**Blueprint**:
A piece of a build saved to be placed again: the parts whose pins fall inside a selection, breadboards included when they lie wholly inside it, with their wires, settings and the contents of programmable chips. It belongs to no playthrough and travels between playthroughs as a string to copy and paste. Placing one on a workbench is like paying someone to wire it: it saves the wiring, not the checking. A board design is made from a blueprint.
_Avoid_: Template, prefab, macro

**Blueprint book**:
Where the player keeps blueprints. There is a global book, outside every playthrough, whose blueprints are there in all of them, and each playthrough has its own. A new blueprint goes into the playthrough's book, and either book can copy a blueprint into the other.
_Avoid_: Library, catalogue, notebook

**Product**:
What the player builds on a workbench to fill an order. It is delivered to the customer and leaves with its parts. On a breadboard each copy is wired again by hand; a product that is a single circuit board can be delivered in several copies once one of them has proved itself.
_Avoid_: Item, copy, build

**Customer**:
Someone who asks the player for a product built with techs already unlocked, and pays for it once it works.
_Avoid_: Client, NPC

**Order**:
A customer's request for one or more products, such as a display that shows a given message or a logger that reads a sensor at a given rate, with a price. It is checked by running its validation on the product at delivery: the customer gives a verdict and explains the gaps between what was asked and what came back, never the cause. Each failed delivery lowers the profit, never below zero. It never expires and can be dropped at no cost.
_Avoid_: Mission, quest, contract

**Price**:
What one copy of a part costs, at its grade. It belongs to the part, as its name does, whatever the player owns and whether or not the game mode has anything to buy.
_Avoid_: Cost, value, money

**Money**:
What the player owns and spends, at the price of each part: those put into a product, those that replace a burnt-out part, and equipment. Each tech pays a sum once, when it unlocks, meant to buy what its explanation has the player place, and customers pay it for orders; it can go negative, so the player is never stuck, and the next payment clears the debt first. A better grade of equipment is never needed, so it can only be bought out of a positive balance.
_Avoid_: Credits, coins, gold

**Shop**:
Where the player buys with money, a panel beside the inventory. It sells each part, at its grade, that a tech of the playthrough unlocked: from that unlock when the tech puts it on sale then, so that whatever its explanation has the player place they can buy, and replace when it burns out; otherwise once the tech is completed. It is the only way a copy enters the inventory. Beside the parts to place, the Instruction panel offers to buy in one go what the main build still lacks. Parts may be bought into debt; a better grade of equipment, a copy like any other, only out of a positive balance.
_Avoid_: Store, market, catalogue

**Search field**:
The field under the title of the Shop, of the Inventory and of the Opcode sheet that filters what they show as the player types. Case, accents and spaces are ignored, and every word typed must be there, in any order, even in the middle of a word. In the Shop and the Inventory it looks at the name shown in the player's language, never at a part's id nor its Datasheet. In the Opcode sheet it looks at the mnemonic, the description in the player's language and the opcode in hexadecimal, never at the addressing mode, its notation nor the flags: by mnemonic an instruction stays whole or goes, and in the grid the cells that do not match are dimmed, never removed. The list keeps its order, and the Shop searches only what is for sale. Each panel keeps its own text until the playthrough is closed; it is not saved, and a part in hand stays in hand when the filter hides its line. It is hidden while there is nothing to search, and never takes the focus by itself.
_Avoid_: Filter box, find

**Active panel**:
The panel of the desktop the player last clicked or typed in, even on its background or on its tab: the one the keyboard shortcuts that belong to a panel act on, such as Ctrl+F (Cmd+F on macOS), which puts the cursor in the Shop's or the Inventory's search field with its text selected, or opens the Assembly's search in the Editor. Several panels are on screen at once, so the keyboard focus alone does not tell it: a click on a panel's background gives it no focus. A click on the workbench leaves no panel active, and a panel whose tab is no longer shown is no longer the active one. A panel with nothing to search, such as the Console, the Datasheet or the Editor in hex, does nothing for the shortcut; nor does a modal window, which lets no shortcut through. It is not saved with the playthrough.
_Avoid_: Focused panel, selected panel, current panel

**Mod**:
A package that adds to the program, changes what other mods brought or takes things out of it: parts with their grades, panels, game modes, validations, techs. The game itself is one, the `core` mod, and nothing in it works in a way another mod could not. Each playthrough chooses its mods, when it starts or later from the main menu; whatever a mod took away or a missing mod brought stays in the playthrough, unused, until it comes back.
_Avoid_: Plugin, addon, extension, DLC

**Load order**:
The order in which the mods are loaded, which decides whose override wins: the last one. The modder chooses it, by naming the mods theirs needs or comes after; the player does not change it.
_Avoid_: Priority, rank

**Override**:
What a mod changes in something a mod loaded before it brought, by giving an item of the same kind with the same name: what it says takes the place of what was there, such as the price of a part, and what it does not say stays. It may also take a field, or the whole item, out.
_Avoid_: Patch, replacement, conflict

**Host**:
What loads the mods and owns the build, the logic thread and the save. It knows no mod by name.
_Avoid_: Engine, core, platform, launcher

**Contract**:
The public types and rules a mod is written against, with a version of its own, of which only a major one breaks the mods written against it. The host has one, and another for panels; a mod that others build on has one too, apart from its private code.
_Avoid_: API, SDK, interface

**Extension point**:
A named list that a contract publishes, that its mod opens and that mods add items to, in code or with data files, such as the techs or the panels.
_Avoid_: Hook, registry, slot

**Game mode**:
What sets the rules of a **playthrough**: which parts are available, what is allowed, what is won. A mod provides it; the **Career** and the **Sandbox** are two. Money, the Shop and the inventory are the Career's: another mode may have none of them. A playthrough has one, chosen when it starts and never changed, and nothing the mode keeps passes from one playthrough to another. The player chooses it, and sees its name beside each saved playthrough, only when several are installed.
_Avoid_: Ruleset, scenario

**Career**:
The game mode of the `core` mod: the player advances through the tech tree, buys parts with money and keeps records. In French, « Carrière ». It names the mode only, never a game the player has going, which is a **playthrough**.
_Avoid_: Campaign, story mode

**Sandbox**:
The game mode of the `sandbox` mod: every part of the playthrough's mods, free and without limit, and nothing to win. It serves to try a build or a part without playing the **Career**.
_Avoid_: Free play, creative mode, test mode
