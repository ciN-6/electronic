# PROTOTYPE: what the engine of the first slice costs

Throwaway. It answers [Portée du moteur dans la première tranche](https://github.com/ciN-6/electronic/issues/9); never merge it.

The engine and the chips are those of `../chip-contract`. Added: `Analog.cs`, a nodal solver with or without time steps, and the weighing of contended nets in `Engine/Circuit.cs`.

Run with `dotnet run -c Release` here, with V1 (`6502-builder`) cloned beside this repository; a number as argument runs one case. Results: `Docs/research/engine-first-slice.md` on `main`.
