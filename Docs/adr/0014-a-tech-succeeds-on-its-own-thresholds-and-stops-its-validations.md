# A tech succeeds on its own thresholds, then its validations stop judging for it

A **validation** is a tool the techs use to tell when they succeed, not a scoreboard that runs for the whole career. Each tech carries its **success conditions**: for one of its validations, one metric reaching a threshold over a complete **trial**, such as `core.blink` at so many work units per second. When a trial meets one, its metrics are kept as that tech's **records**, which never change afterwards, and the validation stops judging for that tech. Once no unlocked tech has a condition on a validation still unmet, its judge is gone from the main build. A tech whose conditions are all met has succeeded, and the next tech unlocks on that success: an **unlock condition** names a tech that succeeded, or, in the tutorial, a part placed (ADR-0003).

The threshold lives in one place, the tech that uses the validation. When it sat in the next tech's unlock condition instead, the validation had to run for good, in case a later trial beat it, and two thresholds could disagree. Judges that only run while a tech needs them also leave the main build quiet once a step is behind the player: Blink no longer breaks its trial on the LEDs while the player programs the rotation.

## Considered options

- **Records that keep rising for the whole career, unlock conditions as record thresholds** (what ADR-0003 and ADR-0004 first described): every validation an unlocked tech names judges forever, a tech succeeds at its first record whatever its value, and the threshold that matters sits in another tech.
- **Validations that stop when the tech completes rather than when it succeeds**: they would keep judging a tech already succeeded, for records nothing reads.

## Consequences

- A succeeded tech shows a mark and its records, never a current trial; its hints keep the pointers already shown, but no judge says any more what it saw, even if the build stops working later.
- A record is the value of the trial that met the condition, not the best ever reached; improving a circuit after its tech succeeded earns nothing on the main build. Orders, which run a validation on a product at delivery, are where better metrics pay.
- A career saved before this change has records but no succeeded state per condition; its format changes freely until the first published release (AGENTS.md).
