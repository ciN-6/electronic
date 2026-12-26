# A mod watches the parts it names, and `core` builds its judges on that

The program knows nothing of **validations**. It offers one mechanism, the **run observer**: a mod names placed parts, and is called when what they show changes. **Judges**, **trials** and **metrics** are the business of `core`, which has no other way into the simulation than any mod.

```csharp
// Electronic.Contract: a sketch, the names may change
public interface IRunObserver
{
    void Begin(in ObservedParts parts);     // the watch starts
    void Observe(in ObservedParts parts);   // in the simulation loop
    void Raised();                          // between two slices, outside the loop
}
```

## What an observer sees, and when

- **It reads the parts it named and nothing else**: the level and the voltage of their pins, the current and the brightness of their analog elements, their **Reading**, and simulated time. Never a net, a wire, another part or the inside of a chip.
- **It reads a level as a chip would**: a 0 or a 1, noise when the level is undefined (ADR-0018). Reading draws nothing.
- **It is called once per instant, last.** The engine applies the changes of the instant, wakes the chips, then calls each observer of which a part changed, however many did. It is not called when nothing changes.
- **It changes nothing in the run.** It cannot drive a pin or wake a chip: a run is the same with and without it.
- **`ObservedParts` is a `ref struct`**, valid for one call, like `Pins` (ADR-0019). Nothing is allocated in the loop.
- **It acts outside the loop.** An observer that has something to say asks to be heard, and the host calls `Raised` once the current slice of simulation ends, once however often it asked. There it may allocate, publish its state or pay money.
- **A watch lasts until the power goes off, the build changes or the mod drops it.** The mod starts another when the host tells it of the change (ADR-0026).

## What `core` builds on it

- **A validation names its interface part by id**, says whether one judge reads every copy of it, gives its trial length and its metrics, and makes its judge. It is an item of the extension point `Validations` of `Core.Contract`.
- **`Core.Validations` holds the judges, `Core.Rules` runs them.** The rules find the copies of the interface part on the main build and start a watch, for each validation that an unlocked tech still needs. They learn the id of the part from the validation and never name one themselves.
- **A judge says three things**: a trial may start, a work unit, or a break with what it expected and what it received. The rules count the work units, take the metrics over the complete trial in simulated time, and compare them with the success conditions. Money, the record and the next tech wait for `Raised`.
- **The Instruction panel shows the current trial** from the state the rules publish, renewed at most once per slice.

## The validation of the trial tech

**Decided by the author:** the player wires three LEDs to address lines, and the tech succeeds when they count in binary.

- **The judge reads which LEDs are lit**, from the brightness the engine works out. The threshold stays in the data of the LED.
- **A work unit is one step of the count**, 7 being followed by 0. A trial is 16 steps, twice through the count. Any speed will do.
- **The LEDs may lie in any order.** The judge keeps the orders that still agree with what it has seen; when none is left, the trial breaks.
- **Exactly three LEDs on the main build.** With any other number no trial starts.
- **A pattern counts once it has held for 100 ns**, because three address lines do not have to change at the same instant. The judge decides at the next change, so it needs no call at a set time.

Three lines in a row are needed, A0 to A2 being the ones the explanation gives. The logic of the judge was tried in a throwaway script on made-up sequences of addresses, not on an engine: it counted A0 to A2 in two orders and with 5 ns between lines, and refused three LEDs on the clock, one on the clock beside A0 and A1, and lines that do not follow each other.

It shows a symptom, as every judge does: the processor steps through its addresses. A data bus wired by mistake to another instruction that only steps on, such as `INX` (`$E8`) instead of `NOP` (`$EA`), counts just as well.

## Considered options

- **One LED that blinks**: fewer parts, but an LED wired straight to the clock blinks too, and the tech would succeed without a processor.
- **Reading the pins of the processor**: hard to fool, but the tech would succeed with no LED, on something the player does not see.
- **Validations known to the program**, as in V1: simpler for `core`, but a mod with another idea of winning would have to go through them.
- **A call for each part that changes**, as in V1: three LEDs that change together would be judged three times.
- **An observer that may drive pins**, as V1's generators do: no validation of the slice sends inputs, and an observer that only reads cannot change a run.

## Consequences

- The first contract leaves out what V1 has and the slice does not use: a part's Reading, validation parameters, generators, copies ordered along the workbench, and whether two pins share a piece of metal. Each comes with the first validation that needs it, as a minor version.
- A build that stops answering breaks no trial by itself, since nothing calls the observer. A judge that must notice a silence will need a call at a set time, also a minor version.
- An observer costs time at each change of its parts. The 1 MHz of the slice is measured with this validation running.
- An observer that throws switches the workbench off, and the message names the mod.

Decided in [Observer la simulation et juger une Validation](https://github.com/ciN-6/electronic/issues/17).
