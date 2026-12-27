# Occular Mutation

Occular Mutation makes Caves of Qud playable with a screen reader. It reads the game's menus, messages, popups and character creation aloud and in braille. It helps you find your way around each map, describes what you are aiming at, and plays footstep sounds as you walk.

This page is the full manual. You don't need to know the game to follow it. A copy is installed as `README.md` in the mod's folder.

## Contents

- [What you need](#what-you-need)
- [Installing on Windows](#installing-on-windows)
- [Installing on Linux](#installing-on-linux)
- [Your first start](#your-first-start)
- [What kind of game is this?](#what-kind-of-game-is-this)
- [The game's own keys](#the-games-own-keys)
- [Occular Mutation keys](#occular-mutation-keys)
- [Finding your way](#finding-your-way)
- [What you hear while you play](#what-you-hear-while-you-play)
- [The tutorial](#the-tutorial)
- [The world map](#the-world-map)
- [Fighting](#fighting)
- [Character creation](#character-creation)
- [Menus, items and trading](#menus-items-and-trading)
- [Sifrah games](#sifrah-games)
- [Settings](#settings)
- [When something goes wrong](#when-something-goes-wrong)
- [Updating and uninstalling](#updating-and-uninstalling)
- [Credits and licence](#credits-and-licence)

## What you need

- Caves of Qud from Steam, on Windows 10 or 11, 64-bit, or the Linux version of the game.
- A screen reader. Occular Mutation is developed and tested with NVDA. JAWS, Narrator and other screen readers are supported through the Prism speech library, but have had less testing. On Linux it speaks through Orca 49 or later, Linda or Speech Dispatcher.
- A keyboard. All of the mod's commands are on the keyboard.

Occular Mutation reads the game in English, the language Caves of Qud is written in.

## Installing on Windows

Close the game first, whichever way you choose.

### With the installer

1. Download `OccularMutation-Installer.exe` from the [latest release](https://github.com/zersiax/occular-mutation/releases/latest).
2. Run it. Windows may say it doesn't recognise the program, because the installer isn't signed. If so, choose "More info", then "Run anyway".
3. The installer looks for the game in your Steam libraries and reads out what it found. Press Enter to install. If it didn't find the game, type the game folder or use the Browse button. The right folder contains `CoQ.exe`.
4. Wait for the message that Occular Mutation is installed.

The installer puts the mod in the game's own mods folder, `CoQ_Data\StreamingAssets\Mods\OccularMutation`. It also turns on the game's "Allow scripting mods" option. Caves of Qud only runs a mod that contains scripts while that option is on, and you couldn't reach it without speech. Your other options and your saves are not touched. If Windows refuses access to the game folder, choose "Restart as administrator" in the installer.

### With the Accessibility Mod Manager

If you use the [Accessibility Mod Manager](https://github.com/RealAmethyst/AccessibilityModManager), add the Zersiax source, then install Occular Mutation under Caves of Qud. The manager asks before it runs a small script that turns on "Allow scripting mods". Say yes, or the mod won't run.

### By hand

1. Download `OccularMutation-v` followed by the version number and `.zip` from the [latest release](https://github.com/zersiax/occular-mutation/releases/latest). The file with `amm` in its name is for the mod manager.
2. In Steam, open the game's Properties, then Installed Files, then Browse. This opens the game folder.
3. Extract everything from the ZIP into that folder, so that the `CoQ_Data` folder from the ZIP merges with the game's own.
4. Turn on "Allow scripting mods". The easiest way is to run `OccularMutation-Installer.exe` from the ZIP once. Otherwise open the folder `%USERPROFILE%\AppData\LocalLow\Freehold Games\CavesOfQud\Local` and edit `PlayerOptions.json` in Notepad, so that it contains `"OptionAllowCSMods":"Yes"`. If the file doesn't exist yet, create it with this content:

   ```json
   {"OptionEnableMods":"Yes","OptionAllowCSMods":"Yes"}
   ```

## Installing on Linux

Linux support is new. The setup and the speech library have been tested on Ubuntu, but not yet with the real game on a Linux computer, so please report how it goes.

Occular Mutation needs the Linux version of Caves of Qud, which Steam installs by default. If you told Steam to run the game through Proton, turn that off first: open the game's Properties in Steam, choose Compatibility and turn off "Force the use of a specific Steam Play compatibility tool". Steam then downloads the Linux version.

1. Close the game.
2. Download `OccularMutation-v` followed by the version number and `-linux.zip` from the [latest release](https://github.com/zersiax/occular-mutation/releases/latest).
3. In a terminal, extract it and run the setup:

   ```sh
   unzip OccularMutation-v0.7.6-linux.zip
   cd OccularMutation-linux
   bash setup.sh
   ```

The setup finds the game in your Steam libraries, including the Flatpak version of Steam, installs the mod into the game's `CoQ_Data/StreamingAssets/Mods` folder and turns on "Allow scripting mods". It then tells you which screen reader it found and sends it a test sentence: "Occular Mutation is installed. Live and drink." If you heard that, the game will speak too.

- Pass `--game-dir` followed by the folder that contains `CoQ.x86_64` if the game is somewhere the setup doesn't look.
- `bash setup.sh --uninstall` removes the mod again.

Speech goes to the first of these that answers:

- **Orca**, version 49 or later.
- **Linda**, the screen reader based on NVDA. Linda answers programs the way Orca does, so nothing else needs setting up. Leave its speak service on, which is the default.
- **Speech Dispatcher**, if neither runs. This uses your system voice rather than your screen reader.

Start your screen reader before the game. The setup needs Python 3 to change Qud's options file, which most distributions include. The speech library needs glibc 2.34 or later, which every current distribution has. The Steam Deck should work the same way in desktop mode, with a keyboard, but hasn't been tried.

## Your first start

Start your screen reader, then start Caves of Qud through Steam. When the title menu appears you hear "Occular Mutation active. Main menu." followed by the selected entry. Use Up and Down to move through the menu and Enter to choose.

If you hear nothing, see [When something goes wrong](#when-something-goes-wrong).

The first time, choose **New Game** and then **Tutorial**. The tutorial is short. It teaches movement, picking things up, equipping them, looking at things, fighting and making camp, and Occular Mutation reads every instruction. After it you start a real game in the village of Joppa. [The tutorial](#the-tutorial) section has tips for the parts that work differently with speech.

## What kind of game is this?

Caves of Qud is a science-fantasy roguelike set in a strange far future, thousands of years after a lost civilisation. You play a mutant or an unmutated human with cybernetic implants, exploring jungles, salt deserts, ruins and caves, talking to villagers and mutated animals, and taking on quests.

A few things are good to know before you start:

- **It's turn-based.** Nothing happens until you act. Each step, attack or item you use takes a turn, and then everything else gets its turn. You can take as long as you like to think, listen and review.
- **Each map is a zone**, a rectangle 80 squares wide and 25 high. Walking off the edge of a zone takes you into the next one. Zones can also have floors above and below, reached by stairs.
- **The world map** joins the zones together. On it, each step crosses a parasang, a region of three by three zones. You climb onto the world map to travel quickly and descend into the place you want to explore.
- **Death can be permanent.** In Classic mode your character is gone when they die. Roleplay and Wander modes save a checkpoint each time you visit a settlement, so you can go back to it. Wander also makes most creatures neutral to you and gives experience for discoveries instead of kills. Roleplay or Wander is a good choice for your first real game.
- **Talking is important.** Many creatures can be spoken to. The water ritual, sharing water with someone, builds friendship with their faction. Water is also the game's money: prices are in drams of fresh water.
- **You learn by trying.** The game rarely says what an item does until you look at it, and some things are dangerous. Read the descriptions, and save often by playing in a mode with checkpoints.

## The game's own keys

These are Caves of Qud's default keys. You can change them under Options, Key Bindings. Occular Mutation always reads the keys you have actually set when the game names one.

| Key | What it does |
| --- | --- |
| Arrow keys, or numpad 2, 4, 6 and 8 | Move north, south, east and west. Moving into a creature attacks it. |
| Shift+arrow keys, or numpad 7, 9, 1 and 3 | Move diagonally: Shift+Up is northwest, Shift+Right northeast, Shift+Down southeast and Shift+Left southwest. |
| Numpad 5 or Shift+Space | Wait one turn. |
| Numpad 0 | Autoexplore: walk around the zone until something interesting happens. |
| Space | Use or interact with what is next to you, such as a door or a chest. |
| Ctrl+Space | Interact with something nearby, choosing from a list. |
| G | Pick up what is under you. |
| C | Talk to someone. |
| L | Look around with a cursor. Escape stops looking. |
| I | Inventory. |
| E | Equipment. |
| Tab or X | The character sheet, with attributes, skills, abilities, journal, quests and more. |
| A | Abilities. Number keys 1 to 0 use the abilities on your ability bar. |
| F | Fire a missile weapon. R reloads it. |
| T | Throw something. |
| Shift+comma, S or numpad minus | Go up stairs, or climb onto the world map from the surface. |
| Shift+period, D or numpad plus | Go down stairs, or descend from the world map into a place. |
| Backquote | Rest until healed. |
| Backspace | Move to a point of interest. |
| Escape | Close a menu, or open the system menu with Save and Quit. |
| F1 | Help. It includes an Occular Mutation topic that lists the mod's keys. |

## Occular Mutation keys

These keys are listed under Accessibility in the game's Key Bindings, where you can change them. Page Up and Page Down work the same way as in many other screen reader game mods.

| Key | What it does |
| --- | --- |
| Page Down / Page Up | Next or previous target in the current category, nearest first, with its direction, distance and place in the list. |
| Ctrl+Page Down / Ctrl+Page Up | Next or previous category: everything, creatures, items, doors and stairs, points of interest, and map notes. On the world map the category is known locations. |
| Home | Start guidance to the selected target, or stop it. |
| End | Speak the way to the guided or selected target. |
| Delete | Walk to the selected target automatically. Any key stops the walk. |
| F3 | List the current category as a menu. Choose an entry, then Look, Guide my steps or Autowalk. |
| F4 | Repeat: reads the tutorial instruction, the open popup, the selected menu row with its details, or else the last thing said. |
| F6 | Your location and status: the zone, your column and row, health, effects, food and water, level and experience, carried weight, money, temperature and time of day. |
| Shift+F6 | Light and time: the part of the day, how far you can see and by what light, when dawn or dusk will change it, and whether your torch is lit. |
| F7 | The eight squares around you, clockwise from north. |
| Shift+F7 | How far you can go in each of the eight directions, and what stops you: a wall, a creature, the zone edge, darkness or ground out of sight. |
| Ctrl+F7 | This place: its shape and exits, the ground, everything of note around you, and the light. |
| F8 | Your current target and its wounds, then the creatures within eight squares, nearest first, with where they are, how hurt they are and how they feel about you. |
| F10 | Turn footstep and wall sounds on or off. |
| Shift+F10 | Change how much of your surroundings is described as you walk: off, brief, standard or full. |

Occular Mutation never uses the Insert key, so your screen reader keeps it.

## Finding your way

The locator lists what you have seen in the current zone. Creatures and items are listed while you can see them. Doors, stairs and containers stay listed once you have seen where they are. Hostile creatures are marked "hostile".

Press Page Down to hear the nearest target, for example "Wooden door, 3 east, 2 north, 1 of 4". Directions are counted in squares from where you stand. Keep pressing Page Down for the next one, and Ctrl+Page Down to change category.

When you've chosen a target:

- **Delete** walks there with the game's own pathfinding. It stops when something interesting happens, such as a hostile creature coming into view, and any key stops it.
- **Home** guides you there step by step instead. After each step you hear how far there is still to go. Press Home again to stop. You hear "Arrived" when you get there.
- **End** tells you the way again at any time.
- **F3** lists the whole category as a menu, which is quicker when there is a lot to choose from.

The **map notes** category lists places from your journal within three zones, with their distance in zones. Reach them through the world map.

To understand the space around you, **F7** reads the eight squares next to you, and **Shift+F7** reads how far each direction stays open. A square called "dark" has nothing lighting it; "out of sight" means something is in the way. **Ctrl+F7** puts it into words, such as "Small room, 3 by 3. One exit, door east. Chest, 1 north. Well lit." **F6** gives your column and row. Columns and rows count from 1 in the northwest corner, so column 1 is the west edge and row 1 the north edge.

The game's own **numpad 0** autoexplore is very useful too: it walks around the zone and stops when it finds something.

## What you hear while you play

- **Footsteps.** Each step plays a footstep, or a splash when you walk through liquid. Walking into a wall or other solid object plays a dull knock, and the game usually says what stopped you. F10 turns these sounds off.
- **What you walk past.** The game itself says what you pass, such as "You pass by a torch". If you turn on the game's terse messages option, which leaves that line out, Occular Mutation says "Here: torch" instead.
- **Creatures coming into view.** Hostile creatures are announced with where they are, for example "In view: snapjaw scavenger, hostile, 4 east, 1 north". When a hostile creature slips out of view you hear where it was: "Lost sight of snapjaw scavenger, last 6 east". Settings can include every creature, or turn this off.
- **Messages.** Everything the game writes in its message log is read as it appears.
- **Your health.** You hear a warning when your health drops to half and again at a quarter. New and ended status effects, such as being on fire or stuck, are announced too.
- **New zones.** Entering a zone announces where you are.
- **Things around you.** As you walk you hear what comes near, with where it is: "Door, 5 west, 2 north. Sign, 4 east. Chest, 6 north." Danger comes first, such as "Danger, acid, 2 east", and again when it is one step away. Each thing is named once, until you have been away from it for a while. Shift+F10 chooses how much you hear:
  - **Brief** names one thing per step: danger, doors and stairs.
  - **Standard** names up to three, and adds landmarks such as signs, shrines and campfires, containers, items and furniture.
  - **Full** names up to five from further away, and adds large groups of plants, such as "Watervine, 14 together, 4 to 11 west".
  - **Off** names nothing.

  While you walk automatically you only hear of danger, and when the walk ends you hear where it brought you: the shape of the place, the ground and what is near. While you are being guided you hear the brief level.
- **The shape of the space.** You hear when you enter a corridor and which way it runs, side passages, dead ends, doorways and rooms: "Corridor, east to west", "Opening, north", "Dead end. The way back is west", "Small room, 3 by 3. One exit, door east". Elsewhere, such as in most caves, you hear which ways you can go whenever they change: "Passage, north and southeast", "Junction, north, south and west", "Open north to southeast, way west", "Open, wall west". Irregular rooms are called chambers underground and enclosed spaces outdoors. A room you haven't seen all of is "at least" so big. The brief level only has doorways and dead ends.
- **The ground.** When the ground changes you hear what you are walking on and which way a path runs, such as "Dirt path, north to south", "Path crosses here: north, south, east, west", "Off the path" or "Salty water". The brief level leaves this out.
- **Time of day.** Outdoors and on the world map you hear each new part of the day in Qud's words and in plain ones, such as "Hindsun, mid-afternoon". Around dawn and dusk you also hear what the light will do: "Jeweled Dusk, early evening. Light starts to fail in about 10 turns. Full dark in about 90 turns." Underground, new parts of the day are only announced at the full level of description.
- **Light.** When the light changes you hear how far you can see before darkness, and what lights the way: "Dark beyond 4 squares, lit by your torch", "Dim. You see about 38 squares" or "Full daylight". Going underground, total darkness and blindness are announced too. In the dark you also hear of lights further off, such as "Light in the dark, 9 east, 2 north, torch sconce".

Press F4 at any time to hear the last thing again.

## The tutorial

The tutorial is a good place to get used to the mod. Some tips:

- When the tutorial highlights a square, press Page Down: the first entry is "Tutorial target". Press Home to be guided to it, or Delete to walk there. When a lesson points past the edge of the map, the target is that edge, for example "Tutorial target, north edge". Once you are there, take one more step in that direction to enter the next area.
- When a lesson points at a menu row, such as "equip (auto)" for the torch and dagger from the first chest, you hear it named: "Tutorial choice: equip (auto)". If you pick something the lesson doesn't allow, you hear "Not available in this lesson" and the instruction again.
- When the lesson asks you to make camp, you hear the key that uses the Make Camp ability, or that A opens the list of abilities.
- When the lesson asks you to look at the snapjaw, press F3 and choose "Look at snapjaw". Look opens on the snapjaw and reads its description, and the lesson continues. You can also press L and move the cursor yourself: each square is read with its position counted from you. Escape stops looking.
- Lesson text names keys in words, such as "Shift+comma, S, or numpad minus". Press Space for the tutorial's Continue prompts, and F4 to hear an instruction again.

## The world map

Climbing onto the world map tells you the region, your column and row on the world map, the terrain and any place you know of there. Each step plays a footstep and reads the terrain you pass.

On the world map the locator lists known locations, nearest first: places from your journal and the nearest square of each named landmark. Press Delete to travel there, or Home to hear the remaining distance after each step. When you arrive, you hear the key that descends into the place. If the place sits off-centre in its parasang, you also hear which way to walk once you are inside.

## Fighting

Walk into a creature to attack it with your weapon. **F8** tells you where nearby creatures are and how hurt they are.

When you throw something (T) or fire a missile weapon (F), you hear what you are using and its range. Each move of the aiming cursor reads where it is, the creature there with its wounds, attitude and difficulty, whether it is out of range, what is in the way, and how much cover protects the target. Space or Enter fires, and Escape cancels. Abilities that need a target are aimed the same way.

Look (L) works the same way when you only want to look. Where the game has a description, you hear it with the creature's attitude, difficulty and wounds.

## Character creation

Everything in character creation is read: each step, every choice, mutation costs and levels, and starting locations. Choosing a preset character is the quickest way to start.

The **Attributes** screen: Left and Right move between attributes, Up and Down choose Raise or Lower, and the Accept button applies it. You hear each score, the cost to raise it and the points left.

The **Build Summary** at the end opens on its first card. Left and Right read whole cards, Up and Down read the lines on a card, and Right from the last card reaches Next.

## Menus, items and trading

Moving through any list reads the selected item and its position. Popups read their title, text and first choice. When you type a name, each character is read back.

- **Inventory and containers** announce each category as you move into it.
- **Item stats** that the game shows as symbols are read by name: armour as "AV 2, DV 0", weapons as "PV 6, damage 1d2+1", with the strength limit where the game shows one.
- **Alt** on an item reads its description and the equipped item it would replace.
- **Equipment** reads each body part and what is in it. F4 repeats the selected slot.
- **The character sheet** tabs read your attributes, skills, abilities, journal, quests, reputation with each faction and the message history. In Skills, Abilities and Tinkering, F4 adds the selected entry's details.
- **Tinkering** reads each recipe with its cost in words, such as "Cost 2 scrap metal, 1 scrap electronics", and F4 adds the description and which ingredients you have.
- **Trading** marks each row and category as Theirs or Yours. Whenever the selection changes you hear the offer you are putting together, such as "Offer: theirs 11.43 drams, yours 1.75 drams. You would pay 10 drams. You have 96 drams." Nothing changes hands until you make the offer.
- **Conversations**, books, terminals, saved games and the mod manager are read too.

## Sifrah games

Some actions, such as haggling or examining an artifact, can start a Sifrah game, a small puzzle. When it opens you hear the description, the turn, the solved slots and your chances. Left and Right read the selected slot: what it needs, what you chose, and each option you've already tried there. Enter picks an option for the slot, Space completes the turn, I uses insight and Escape quits. You hear the result of each turn. F4 repeats the slot. If you'd rather not play them, the game can turn Sifrah games off in its Options.

## Settings

Under Options, Accessibility:

- **Footstep and wall sounds**, on or off. F10 does the same.
- **Announce creatures coming into view**: hostile ones, all, or none.
- **Describe surroundings while walking**: off, brief, standard or full. Shift+F10 does the same.
- **Announce changes in light**, on or off.
- **Announce the time of day**, on or off.

Other options in the game that help:

- **Terse messages** shortens the message log. Occular Mutation then reads what you walk past itself.
- **Sifrah games** can be turned off.

## When something goes wrong

**No speech at all.** Start your screen reader before the game. Check that Occular Mutation is installed: the installer shows the installed version. Run the installer again to make sure "Allow scripting mods" is on. On Linux, run `bash setup.sh` again and listen for the test sentence.

**The game says there are mods with errors.** Reinstall with the installer's "Reinstall all files" button. If that doesn't help, report it with the game's log.

**Something isn't read.** Press F4 to hear the current screen again. Please report screens that stay silent.

The game's log is `Player.log` in `%USERPROFILE%\AppData\LocalLow\Freehold Games\CavesOfQud` on Windows, and `Player.log` in `~/.config/unity3d/Freehold Games/CavesOfQud` on Linux. It records which speech output Occular Mutation chose, in a line starting with "[OccularMutation] Speech backend".

Report problems at https://github.com/zersiax/occular-mutation/issues.

## Updating and uninstalling

To update, close the game and run the new installer, or update in the mod manager. Files from the old version that the new one doesn't use are removed. On Linux, run the new `setup.sh`.

Up to version 0.7.5 the mod was called Qud Access, and it lived in a `QudAccess` folder. The installer, the mod manager and `setup.sh` remove that folder from the game folder. If you installed by hand, delete `CoQ_Data\StreamingAssets\Mods\QudAccess` from the game folder yourself, or the game loads both and you hear everything twice. Saves made with Qud Access load as before. The mod's two settings and any keys you changed for it go back to their defaults.

To uninstall, run the installer and choose Uninstall, or remove the mod in the mod manager. On Linux, run `bash setup.sh --uninstall`. Your saves and the game's options stay as they are.

## Credits and licence

Occular Mutation is made by Florian Beijers and released under the MIT License. See [LICENSE](LICENSE). Speech and braille go through [Prism](https://github.com/ethindp/prism) by Ethin Probst, which has its own licence. The code that talks to Prism is adapted from Happy Starfish's [Accessibility Mod Template](https://github.com/HappyStarfish/Accessibility-mod-template). See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for both.

To build the mod yourself, see [DEVELOPING.md](https://github.com/zersiax/occular-mutation/blob/main/DEVELOPING.md).

Occular Mutation is an unofficial fan project. It is not affiliated with or endorsed by Freehold Games or Kitfox Games. Caves of Qud is a trademark of its owner. The mod contains no game files: it needs your own copy of the game.
