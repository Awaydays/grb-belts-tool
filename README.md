# GRB Belts

A Belts category for your character in Tom Clancy's Ghost Recon Breakpoint (PC): the game's belts with EDIT COLOR, and up to 99 slots for belt mods.

Until now, you got a belt mod by picking another item, like an eye colour or pants. With this program, each belt has a slot of its own, and you can have many
belts installed. In the game, open CUSTOMIZE, then GEAR SKINS. Belts is the last category, in the second row.

[README.txt](README.txt), also in the download, says how to use it.

## What it does

`grb-belts.exe` is a console program for 64-bit Windows, a single file with nothing to install.

- It adds the category, the belts, the slots and their names to `DataPC_patch_01.forge` and `DataPC_Resources_patch_01.forge` in the player's game
  folder. It works on these files as they are, with other mods in them. If a mod has changed something in a way it doesn't know, it stops
  or leaves that part out, and says so.
- Everything of the game is copied from the player's own files at run time. Neither this repository nor the program holds any game data.
- It writes a new `DataPC_patch_01.forge` beside the old one, reads it back, and only then replaces the old file. The files in it keep the game's own order.
  The game's start-up file has to come first, because other files need a table in it. With that file at the end, the game can crash
  when it starts.
  This needs as much free space as the file is large, plus about 0.5 GB. If there isn't enough, the program says so before it writes anything. It keeps what
  the belt slots replaced, so that taking them out gives back exactly the same file.
- `DataPC_Resources_patch_01.forge` can be much larger with mods in it, so the program doesn't copy it. The new files go to the end, and only the 92 bytes at the
  start that say where the list of files is are changed. The list still begins where other programs look for it. Before it writes, the program saves a note, so
  that the next start can undo a write that was interrupted. Then it reads the result back and compares it.
- It offers a backup in a folder the player chooses. The default is no backup.
- At every start it checks if the belt slots are all there. If a mod has taken them out, or if they're from an older version, it says what to do: one choice in
  the menu, or a repack. Belt mods in the slots stay when it repairs or updates the slots. If the belt mods are gone too, it names
  their slots, so that the player can get them back.
- The belt slots share a few files with other mods. Mod tools copy whole files, so the last copy wins, and another mod's change can get lost without a word. The
  program keeps a copy of these changes in its folder and compares them at every start. It names what is gone, and puts it back if the player wants that and
  the files it needs are still there.
- Taking the belt slots out removes exactly what was added. If nothing else has changed the two files since, they are byte for byte the same as before.
- If the player has a folder with the two files unpacked by a mod tool, the program makes the belt slots' files for that folder too, with the names and numbers used
  there. Once the player has copied them, the belt slots stay when the tool repacks. All other files keep their numbers. With AnvilToolKit, use version 1.3.7
  or newer.
- It makes a slot version from a belt mod that sits on another item, like an eye colour or pants. This happens on the player's PC. If the belt follows the vest's
  colour, the program can give it EDIT COLOR. Several versions of one mod can be in several slots, because what differs between them gets IDs of its own.
- The player can give a slot another name. The tooltip then still says "Belt slot 07", which is what the program knows it by.
- `details.txt` in the program's folder is a report of the last ten runs, for whoever helps the player. It says what the program found and did. The only path in it
  is the game folder's.

It uses the Oodle library of the player's own game to read compressed files, and loads it only when its SHA-256 is the one it knows.

## Building

You need the .NET 10 SDK and, for the single-file program, the C++ build tools of Visual Studio (NativeAOT links with them).

```powershell
dotnet test tests/GrbBelts.Tests
dotnet publish src/GrbBelts -c Release -r win-x64 -o out
```

The tests use only data they make themselves.

## The code

| File in `src/GrbBelts` | What it holds |
|---|---|
| `App.cs`, `Program.cs` | what the player sees and types |
| `Window.cs`, `Words.cs` | how a screen is laid out, and the plain words for a belt's parts |
| `TextTable.cs` | every text a player reads |
| `Running.cs` | whether the game runs from this folder |
| `Patcher.cs`, `Store.cs` | reading, checking, and the backup a player may ask for |
| `Append.cs` | writing to the end of a file, and undoing it |
| `Anew.cs` | writing a file whole in the game's order, and getting the old one back |
| `Belts.cs` | the belt slots put into the game's records, taken out of them, and looked for |
| `Others.cs` | what other mods have in the files the belt slots share with them: noted, missed when it is gone, put back |
| `Items.cs`, `Looks.cs`, `Recipe.cs` | the items, the look tables and colours, and the IDs of everything |
| `Drawing.cs` | the picture of a belt that a slot shows in the menu, drawn by the program |
| `Skeleton.cs` | the bones of a skeleton part and of a model |
| `Unpacked.cs` | a mod tool's unpacked folder, read and written for |
| `Converter.cs` | a belt mod made ready for a slot |
| `Choices.cs` | the settings of a belt that has its own menu in the game: which parts go with which holster |
| `Forge.cs`, `Formats/` | the game's file formats |
| `Stores.cs` | where Ubisoft Connect and Steam put the game |

## Licence

GPL-3.0-or-later, see [LICENSE](LICENSE), with an additional permission for the Oodle library of the user's game install, see
[LICENSE-EXCEPTION.md](LICENSE-EXCEPTION.md). Third-party parts: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

This is a fan-made tool. It isn't made or approved by Ubisoft.
