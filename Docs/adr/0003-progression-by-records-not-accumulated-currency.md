# Progression by records, not by an accumulated currency

The game does not pay the player a balance for keeping the build running. It runs **validations** on the build (a stream of small transactions to handle fast, a large volume of data to process), supplies their inputs from the seed, and checks every answer. It measures **metrics** in simulated time (work units per second, latency, cycles per work unit, energy lost per work unit) and keeps the **record** of each one, on the main build only. A record only counts over a **trial**, a sustained run with no wrong answer. A **tech** unlocks when all of its **unlock conditions** are met, and almost all of them are another tech that succeeded, on thresholds of its own (ADR-0014). Leaving the game running, or closing it, earns nothing: only a better circuit or a better program moves the game forward. Because metrics are taken in simulated time, the **simulation speed** never changes them; techs raise its ceiling as a comfort.

The one exception is the first few steps of a career, a tutorial: there an unlock condition can be a given **part** placed on the main build, so that placing the CPU unlocks the clock and the parts arrive one at a time, before any validation can see the build answer. Placing a part judges nothing; whether it is wired right is still left to validations (ADR-0004). The tech unlocks when the part is placed, and it never locks again, even if the part is removed. This is a convention of `core`, not a rule of the contract: a mod may use it anywhere (ADR-0006), but a tech it adds to a career where the part is already placed waits until the part is placed again, so a mod meant for advanced careers unlocks its techs on a tech that succeeded.

**Money** comes from **customers** instead, and from a sum each tech pays once, when it unlocks, so the player can buy before the first order and replace a part burnt in the tutorial. It is paid for an understanding shown, never for time spent. Each unlocked tech adds parameterised **order** templates (a message to display, a sampling rate, sometimes a metric threshold or a quantity). The player builds each **product** on its own **workbench**, pays for its parts in money from the **inventory**, and delivers it; parts burnt along the way eat the margin, so mistakes send the player back to build more products, which is how the game makes them consolidate what they learned. On a breadboard every copy is wired again, by hand or, later, by paying for a blueprint to be placed (ADR-0009), and every copy runs its own trial; the printed circuit board later makes a design duplicable. Orders never expire, can be dropped at no cost, and money can go into debt, so the player is never stuck.

## Considered options

- **Research as a balance that accrues while the build runs, spent on techs, extrapolated while the game is closed** (the first design): it rewards waiting rather than understanding, and a build that merely runs fast gains as much as one that is well designed.
- **Research counted per work unit and multiplied by simulation speed**: still accumulative, and the speed lever measures the player's PC, not their circuit.
- **Only record thresholds, every first step folded into one tech's explanation** (ADR-0004 as first written): the player gets the CPU, power, clock, reset and Arduino at once, and nothing answers until all of them are in place.
- **A placed part counting only once it is wired right**: checking it would read nets and name the cause, which ADR-0004 rules out.
- **Products built by changing the main build's program**: trivial, so it consolidates nothing.

## Consequences

- A tech with no unlock condition is unlocked when a career starts; that is how the CPU arrives.
- No offline extrapolation; saves hold records, money, debt, open orders and workbenches in progress, not a research rate.
- Validations and orders share the same machinery: stimulus from the seed, a check, and a symptom (never the cause) on failure. There is no check button per tech; see ADR-0004.
- Only the workbench on screen is simulated, so several open orders do not multiply the CPU load.
- Prices, thresholds and order templates are balancing, outside this architecture.
