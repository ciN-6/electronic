# Core.Tests

The tests of `Core`, and the only project that references it. The processor's tests need the reference suites of Harte and Klaus Dormann, which are GPL and never committed: `sh tests/fetch-tests.sh` downloads them into `tests/data/`.

**Goes here**

- Parts on the part test bench, rules, validations, panels.
- The drawings of its parts, with a `RecordingPainter`, and their data, read by the loader from its sources.

**Does not go here**

- A whole build, or `core` through the loader: `Electronic.Integration.Tests`.
