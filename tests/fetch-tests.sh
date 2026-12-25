#!/bin/sh
# Downloads the CPU reference tests into tests/data (git-ignored: they are GPL, never committed).
# `dotnet test` needs them: a CPU test whose data is missing fails and names this script.
#   - Tom Harte's WDC 65C02 single-step tests: the first ~250 KB of each opcode file
#     (about 600 tests per opcode; the full set is ~1 GB). Pass "full" to get everything.
#     The C# tests run the first 100 tests of each opcode; set HARTE_FULL=1 to run all that is downloaded.
#     The files for WAI ($CB) and STP ($DB) are empty upstream, and the server refuses a range of an empty file (416):
#     they are made here.
#   - Klaus Dormann's prebuilt 6502 and 65C02 functional test images.
# Run it from anywhere: sh tests/fetch-tests.sh [full]
set -e
cd "$(dirname "$0")"
mkdir -p data/harte data/klaus
range="-r 0-250000"
[ "$1" = "full" ] && range=""
: > data/harte/cb.json
: > data/harte/db.json
for i in $(seq 0 255); do printf '%02x\n' "$i"; done | grep -v '[cd]b' |
  xargs -P 16 -I{} curl -sSf --retry 3 $range -o data/harte/{}.json \
    https://raw.githubusercontent.com/SingleStepTests/65x02/main/wdc65c02/v1/{}.json
for f in 6502_functional_test.bin 65C02_extended_opcodes_test.bin; do
  curl -sSf --retry 3 -o "data/klaus/$f" "https://raw.githubusercontent.com/Klaus2m5/6502_65C02_functional_tests/master/bin_files/$f"
done
echo "Done. Run:"
echo "  dotnet test --project tests/Core.Tests"
