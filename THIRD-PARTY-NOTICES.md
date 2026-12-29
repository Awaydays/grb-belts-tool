# Third-party notices

GRB Belts is licensed GPL-3.0-or-later (see [LICENSE](LICENSE)), with an additional permission under section 7 for the Oodle library of the user's game
install (see [LICENSE-EXCEPTION.md](LICENSE-EXCEPTION.md)).

## The program

The program has no package references. Its LZO1X reader and writer are its own, written from a description of the format, not from any LZO library's code.

| Part | Licence | Note |
|---|---|---|
| .NET 10 runtime and base class library | MIT | compiled into the released `grb-belts.exe` (NativeAOT). The release download holds the runtime's licence and its own third-party notices in `THIRD-PARTY-NOTICES.txt` |

## The tests

Only needed to run the tests, never part of the program:

| Package | Licence |
|---|---|
| `Microsoft.NET.Test.Sdk` | MIT |
| `xunit` | Apache-2.0 |
| `xunit.runner.visualstudio` | Apache-2.0 |

## Not included

The Oodle Data Compression library belongs to its owner. The program loads the copy in the user's own game folder and never ships one. Tom Clancy's Ghost
Recon Breakpoint and its data belong to Ubisoft; no game data is in this repository or in the program.
