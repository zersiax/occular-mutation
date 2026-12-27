# Developing Occular Mutation

Caves of Qud compiles a mod's C# files itself when it loads them, so the release ships source files, not a DLL. The build here only checks that the code compiles against your copy of the game.

## What you need

- Caves of Qud installed.
- The .NET SDK 8 or later, with the .NET Framework 4.8 targeting pack. Windows has it; elsewhere, Mono's reference assemblies work.
- PowerShell 7.4 or later, to package a release.
- Python 3 with NumPy, only to regenerate the sounds.

## Layout

| Path | What it is |
| --- | --- |
| `OccularMutation/` | The mod: C# sources, the game's XML for commands, options and the help topic, `manifest.json` and the sounds. |
| `OccularMutation.csproj` | A compile check against the game's assemblies. |
| `installer/` | The Windows installer, a .NET Framework 4.8 program that carries the mod files, and its checks in `installer/tests`. |
| `linux/setup.sh` | The Linux installer. |
| `scripts/Enable-ScriptingMods.ps1` | Turns on Qud's scripting-mods option. The Accessibility Mod Manager runs it after installing. |
| `scripts/Package-Release.ps1` | Builds all release downloads. |
| `dev/make_sounds.py` | Generates the footstep, splash and wall sounds. |
| `dev/SurroundingsChecks.csproj` | A console program that checks the wording and rules of the surroundings announcements without starting the game. |
| `dev/SpeechCheck.csproj` | A console program that speaks one sentence through Prism without starting the game. |

## Building

```sh
dotnet build OccularMutation.csproj -p:QudDir="path/to/Caves of Qud"
```

`QudDir` defaults to the usual Steam folder on Windows. The build references the game's own assemblies and copies none of them.

To try the mod, copy the `OccularMutation` folder into Qud's mods folder, with a `Native` folder inside it holding Prism: `prism.dll` on Windows or `libprism.so` on Linux. `scripts/Package-Release.ps1` downloads the right versions into `obj/prism`. Qud's mods folder is `%USERPROFILE%\AppData\LocalLow\Freehold Games\CavesOfQud\Mods` on Windows and `~/.config/unity3d/Freehold Games/CavesOfQud/Mods` on Linux. Turn on "Allow scripting mods" in Qud's options. Compile errors appear in the game's `Player.log` and in the Mods screen.

## How it fits together

Every feature is a set of Harmony patches on the game's screens and systems, one file per area: menus, character creation, exploration, the world map, targeting, Sifrah games, the tutorial and so on. `SpeechWish.cs` owns the speech session. It loads Prism once, queues and deduplicates announcements, and keeps separate channels so that a health warning isn't cut off by the next message. `SpokenText.cs` turns the game's markup and font glyphs into words. `KeyNames.cs` names keys from the player's current bindings.

`SurroundingsSpeech.cs` describes the world as the player moves. Qud calls its start-of-turn callbacks before it works out light and sight for the turn, so `TurnSpeech.cs` only marks a reading as due, and the reading runs in a callback after the next redraw. `LightSpeech.cs` reads the light and `ThingSpeech.cs` finds and ranks what is near, and `GroundSpeech.cs` follows the ground underfoot. The wording and rules are in `SurroundingsText.cs` and `SpaceText.cs`, which use none of the game's types so that they can be checked on their own.

The key bindings in `Commands.xml` follow the convention of other screen reader mods, with the locator on Page Up, Page Down, Home, End and Delete, and F1 left to the game's help. Never bind Insert, which screen readers use.

## Surroundings checks

```sh
dotnet build dev/SurroundingsChecks.csproj
dev/bin/Debug/net48/OccularMutation-SurroundingsChecks.exe
```

It lists each check and ends with "All checks passed" or the number that failed.

## Speech check

```sh
dotnet build dev/SpeechCheck.csproj -c Release
```

Copy `prism.dll` next to `dev/bin/Release/net48/OccularMutation-SpeechCheck.exe` and run it. It names the screen reader that Prism chose and speaks a test sentence.

## Sounds

```sh
python dev/make_sounds.py
```

This overwrites the WAV files in `OccularMutation/Sounds`. Qud plays a random variant when names end in `-1`, `-2` and so on.

## Packaging a release

1. Set `Version` in `OccularMutation/manifest.json`.
2. Run:

   ```sh
   pwsh -File scripts/Package-Release.ps1 -Version 1.2.3
   ```

   The script downloads the pinned Prism releases and checks their hashes, builds the installer around the mod files, runs the installer checks, and writes the installer and three ZIP files to `dist/`: the manual-install ZIP, the Linux ZIP and the Accessibility Mod Manager ZIP. It prints their SHA-256 hashes at the end.

`linux/setup.sh` must keep LF line endings, which `.gitattributes` enforces.

The installer checks can also be run alone, against an installer the packaging script has built:

```sh
dotnet build installer/tests/InstallerChecks.csproj -c Release
installer/tests/bin/Release/net48/InstallerChecks.exe installer/bin/Release/net48/OccularMutation-Installer.exe
```

## Pull requests

Keep `README.md` a manual for players. Explain changes that matter to developers in the pull request or in this file.
