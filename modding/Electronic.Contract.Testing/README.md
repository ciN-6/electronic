# Electronic.Contract.Testing

The part test bench, with which a modder tests a chip.

`ChipTestBench` places one chip with its part's electrical data, drives its pins from outside, advances simulated time and reads what the chip drives:

```csharp
var bench = new ChipTestBench(new Nand(), data);
bench.Drive([1, 2], 0b11);
bench.Advance(19);              // 18 ns of the datasheet, then 1 ns for the write to land
Assert.Equal(0, bench.Read(3));
```

- A clock is two calls to `Drive`, each followed by `Advance`. The first level a pin ever has is no edge: drive the clock to 0 first.
- To run a processor against its memory, read its address pins after each edge and `Drive` or `Release` its data pins from the test.
- A button or a selector of the part is `SetControl`. The part's data says how many controls there are (`ControlCount`). They start at 0, or where the constructor says, a value for each: `new ChipTestBench(chip, data, seed: 1, 1, 0)`.
- To check that a chip allocates nothing, count with `GC.GetAllocatedBytesForCurrentThread`, turn `TieredCompilation` off, and keep lists of pins in fields: a Debug build may allocate one written in place.

The bench has no nets, resistors, LEDs or supplies, and follows the rules of the program for pin groups, delays, edges, undefined levels and power.

**Goes here**

- The small simulator that drives the pins of one chip and reads their levels.

**Does not go here**

- The tests of this repository: `tests/`.
