# PROTOTYPE: the contract of a chip

Throwaway. It answers [Le contrat d'une Part](https://github.com/ciN-6/electronic/issues/8); never merge it.

`Contract.cs` is the interface under trial. `Parts/` holds the four cases: a gate, a memory, V1's whole W65C02S with only its pin layer rewritten, and an LED with no code. `Engine/` is just enough of an engine to run them.

Run with `dotnet run -c Release` here, with V1 (`6502-builder`) cloned beside this repository.

What it does not cover: the solver, thresholds in volts, contention at unequal strengths (always read as undefined here), a pin read in volts, power by the supply pins, a port with a direction register.

Measured on a shared 4-core Xeon at 2.3 GHz, not the author's machine; two series varied by up to 30 %:

| Build | Speed | Allocated |
|---|---|---|
| NOP wired by resistors | 3.5 MHz | 0 bytes |
| W65C02S, EEPROM, RAM, two gates | 1.0 MHz | 0 bytes |
| Same, one wire at a time | 0.7 MHz | 0 bytes |
| Same, 20 idle memories added | 0.4 to 0.6 MHz | 0 bytes |
| Same, and they never sleep | 0.1 MHz | 0 bytes |

Over 20 000 cycles and five wirings, three of them faulty or incomplete, the bus cycles are the same with and without grouping and sleep.
