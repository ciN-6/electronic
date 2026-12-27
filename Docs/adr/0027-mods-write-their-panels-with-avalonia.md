# Mods write their panels with Avalonia, and only show and ask

A **panel** comes from a mod, `core` included, and is a real Avalonia control in a tab the program places (ADR-0010, ADR-0011). The program knows its id, its title, its default drawer and whether the playthrough has it, and nothing of what it shows.

- **The types of panels are in a contract apart**, `Electronic.Contract.Panels`, with a version of its own that follows Avalonia's: a new major version of Avalonia refuses the mods that have panels and no other (ADR-0006).
- **A panel shows the state and sends commands.** It never changes anything itself. When a command is refused, the program shows the message, as for its own commands.
- **It is made the first time it is shown and kept until the session ends**, closed or not. What the player typed in the Shop's search is still there when they come back.
- **It saves nothing itself.** What must outlive the session, such as the tech the Instruction panel shows, is in the state its mod already saves, and changes by a command.
- **The program provides the look**: Avalonia's usual controls already in the roles of the **palette**, the drawing of a part, and an explanation laid out. A panel paints its own drawings with the roles, never with a colour of its own, and a mod adds no role.
- **Texts are asked for by key** and follow the language without the panel being made again.
- **A panel that throws shows its error in its tab**, with the name of its mod and a button that makes it again. The rest goes on, whether it threw while it was made or later, on a click.

## Considered options

- **A neutral toolkit of our own**: mods would not depend on Avalonia's versions, but one rich enough for the Editor or the oscilloscope is a project in itself.
- **A panel described by data**: safe and stable, for lists and buttons only.
- **A panel made again each time it opens**: less memory, but the player loses what they were doing by closing a tab.
- **A small save for each panel**: the mod writes less, but there would be two ways to save, and two versions to migrate.
- **Closing the playthrough when a panel throws after it was made**: simpler, but the game's state is on the logic thread, which a panel does not touch.
- **Roles added by mods**: a palette written before the mod would have no colour for them.

## Consequences

- An instrument's face is a panel like the others and obeys the same rules.
- An error on a click or while drawing reaches the program through Avalonia's dispatcher, which does not say which panel it came from. The program finds it from the assemblies in the stack trace. When it cannot tell, the playthrough closes without saving over the last good file. The dispatcher's event was read in the source of Avalonia 12.2.1; finding the panel has since been tried, as said below.
- An infinite loop in a panel hangs the window, as in a part (ADR-0006).
- A mod replaces a panel of another by giving one with the same id. It takes the place of the first in the layout.
- Taking a part in **hand** and pointing at one on the workbench are asked of the program, which owns the workbench.

Decided in [Le contrat des panneaux](https://github.com/ciN-6/electronic/issues/16).

## Amendment: the panel at fault is found, and a panel may scroll itself

Finding the panel behind an error of the dispatcher has been tried. The program looks at the mods whose assemblies are in the stack trace; among several panels of one mod, at the types of the trace. The panel the input came from is taken first, when its mod is in the trace. Mods are looked at from the outermost call, and one present only by its contract is not blamed while another mod is in the trace. When that leaves none or several, the playthrough closes as said above.

The program scrolls a view that is too tall, unless the panel says it scrolls itself, such as a list under a header that stays in sight.

Amended in [Jouer en Career : acheter et poser ses Parts](https://github.com/ciN-6/electronic/issues/70).

## Amendment: a panel hands over messages, and mods answer the marks of a text

"Texts are asked for by key" left the panel with a translated string, whose key was lost: nothing could translate it again. **A panel now says which message to show in which property of which control**, and the program keeps the message and writes its text at each change of language. A panel may still read a translated text to search, sort or draw it itself, and is told when the language changes; one that shows such a text stays in the old language, and only that panel is wrong.

**A named value or a figure in an explanation starts with the id of the mod that answers it**, as in `{core.w65c02s.price}`. The program passes the rest without reading it, asks for every mark when it loads the mods, and reports those without an answer. The mod that draws a pinout colours it, since the expected connections are its own.

Considered:

- **A live text the panel binds itself**: closer to Avalonia, but every author of a mod would have to know its bindings.
- **Translated controls given by the program**: simple for a label, but one is needed for each kind of control.
- **No reading of a translated text**: the program would have to provide searching and sorting, and a mod that wants another way would be stuck.
- **The path of a field of the data, read by the program**: nothing for the mod to write, but it only reaches what is in the data, and the frequencies of the clock module are in its chip.
- **Every value published by name when the mods load**, as in V1: everything has to be made in advance.

Amended in [Textes traduits en direct et complétés par un mod](https://github.com/ciN-6/electronic/issues/94).
