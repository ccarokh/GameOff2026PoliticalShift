# Political Shift

Our entry for the [GitHub Game Off 2026](https://itch.io/jam/game-off-2026) (theme: **SHIFT**).

**Play it on itch.io:** [ccarokh.itch.io/political-shift](https://ccarokh.itch.io/political-shift)

A first-person game about rigging an election. Pick your party, red or blue, and work your shifts at the polling station: slip into the voting booth and mark ballots by hand before the poll worker checks on you, forge votes at the counting table at night, keep the election supervisor busy, and spend what you earn on upgrades, tools and helpers that automate the fraud. Win the ladder of elections before the polls close for good.

Music by Kevin MacLeod plays in the main menu, through the day and in the counting night, and outside the polling station you hear the street, from a recording of our own; indoors it comes through the walls.

## Team

Benjamin "Arokh" Hempel, Justin Schmidt

## Controls

The main menu and the pause menu (Esc / Start) list all controls under **Controls**, and every key also shows in the game where you need it. Who made what is on the **Credits** page of the main menu.

| Action | Keyboard / mouse | Gamepad |
|---|---|---|
| Walk | WASD / arrow keys | Left stick |
| Look around | Mouse | Right stick |
| Sprint | Shift | Press left stick |
| Crouch | Hold Ctrl, or toggle with C (in the browser only C) | Press right stick |
| Use – booth, mirror, shop, printer, counting table | E | A |
| Report a voter in a booth | E on the voter | A |
| Punch out – fast forward | Hold E at the punch clock | Hold A |
| Punch, use the tool in your hand | Left mouse button | Right trigger |
| Grab | Right mouse button | Left trigger |
| Choose a tool (fists, hammer, water pistol, dart blaster) | 1–4 | D-pad left / right |
| Put the tool away, take it again | Q | Y |
| Reload | R | X |
| Warn the counter you bought | G | Left shoulder |
| Expand the HUD (hold: while held) | Tab | View |
| Pause | Esc | Start |

In the voting booth and at the counting table:

| Action | Keyboard / mouse | Gamepad |
|---|---|---|
| Take, mark, fold and drop ballots | Left mouse button | – |
| Get out of the booth, stand up, close info cards | Space | B (cards: A) |
| Onto the opponent's, the invalid or your pile | A / S / D | – |
| Swap in a ballot from your pocket · undo the last stroke | W · Backspace | – |
| Sign the record – you stand up by yourself | Space (when the box is sorted) | B |

## Requirements

- Unity **6000.3.28f1**
- [Git LFS](https://git-lfs.com/): textures, models, audio and fonts are stored in LFS (see `.gitattributes`). Run `git lfs install` once before you clone.
- Two free packages from the Unity Asset Store (see below). They are **not** in this repository, because the Asset Store licence does not allow us to publish their files.
- Target platforms: WebGL and Windows (Linux works too).

## Setting up the Asset Store packages

The voters' bodies, faces and head props and some of the school furniture come from two free Asset Store packages. Without them the project opens and compiles, but the voters and these props are missing in the scenes. `setup.sh` puts them in place for you:

| Package | Publisher | Where it goes |
|---|---|---|
| [Default Capsule – GameDev Essential Kit (Free Edition)](https://assetstore.unity.com/packages/3d/characters/default-capsule-gamedev-essential-kit-free-edition-307339), version 1.0.0 | AssetHunts! | `Assets/External/AssetHunts!/GameDev Essential Kit - Capsule/` |
| [School assets](https://assetstore.unity.com/packages/3d/environments/school-assets-146253), version 1.0 | A.R.S\|T. | `Assets/External/school/` |

1. Open both links, sign in with your Unity account and click **Add to My Assets** (both are free).
2. In Unity (any project), open **Window > Package Manager > My Assets**, select each package and click **Download**. Don't import them.
3. In the repository folder, run:

   ```bash
   ./setup.sh
   ```

   It finds the downloads in Unity's cache (`~/.local/share/unity3d/Asset Store-5.x` on Linux, `~/Library/Unity/Asset Store-5.x` on macOS) and copies the files we use into `Assets/External/`, with their original GUIDs, so the scenes and prefabs find them. You can also give it the two `.unitypackage` files: `./setup.sh path/to/one.unitypackage path/to/other.unitypackage`.
4. It checks every file against `Setup/external-assets.tsv` and ends with "Done … Open the project in Unity 6000.3.28f1", or tells you what is missing.

`./setup.sh --check` only checks what is there. Running it again does no harm. `.gitignore` keeps both packages out of Git.

We changed the school table and computer: they use the pack's colour palette texture (`school/material/1.png`) in a URP material. `setup.sh` restores these settings from `Setup/overrides/`, which holds only the material and import settings Unity wrote for us, no model or texture of the packages (see [`Setup/README.md`](Setup/README.md)).

**Windows:** run `setup.sh` in Git Bash (it comes with [Git for Windows](https://gitforwindows.org/)) or in WSL. In Git Bash it also looks in `%APPDATA%\Unity\Asset Store-5.x`. In WSL give it the two files from the Windows cache, e.g. `./setup.sh "/mnt/c/Users/<you>/AppData/Roaming/Unity/Asset Store-5.x/…/School assets.unitypackage" …`.

Don't import the packages into Unity directly: they would land in `Assets/AssetHunts!` and `Assets/school` with the same GUIDs as the copies in `Assets/External`. If that happened, delete those two folders and run `setup.sh`.

## Getting started

```bash
git lfs install
git clone https://github.com/ccarokh/GameOff2026PoliticalShift.git
```

1. Open the folder in Unity Hub with Unity 6000.3.28f1.
2. Run `./setup.sh` to put the Asset Store packages in place (see above).
3. Open `Assets/MainMenu/Scenes/MainMenu.unity` and press Play. The game itself is `Assets/Game/Scenes/GameScene.unity`.

If textures or models show up broken after cloning, LFS was not installed before cloning. Run `git lfs install` and then `git lfs pull`.

## Building

The build profiles for WebGL and Windows are in `Assets/Settings/Build Profiles`. Build them with **File > Build Profiles**, or from the command line:

```bash
Unity -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod PlatformBuild.BuildWebGL
Unity -batchmode -quit -projectPath . -buildTarget Win64 -executeMethod PlatformBuild.BuildWindows
```

The builds are written to `Builds/` (ignored by Git). **Tools > Political Shift > Configure WebGL for itch.io** sets up the WebGL player settings we upload to itch.io.

## Project structure

| Folder | Content |
|---|---|
| `Assets/Components/` | Systems that don't depend on this game: player controller, interaction, ballot mini game, character generator, doors, time system, localization, savegame, settings, HUD helpers |
| `Assets/Game/` | Everything specific to Political Shift: scripts, prefabs, scenes, art, audio, music and the EditMode tests |
| `Assets/Config/` | The game's settings and data assets by area: game, HUD, guards, counting, distractions, shop, sound library (see [`Assets/Config/README.md`](Assets/Config/README.md)) |
| `Assets/MainMenu/`, `Assets/PauseMenu/` | Main menu and pause menu |
| `Assets/Localization/` | Locales (English, German) and string tables |
| `Assets/Settings/` | URP assets and build profiles |
| `Assets/External/` | The Asset Store packages - not in this repository, `setup.sh` puts them there (see above) |
| `setup.sh`, `Setup/` | Setup of the Asset Store packages: the list of their files we use and our changes to them |
| `Tools/` | Python scripts that make our sounds (synthesised, rendered on synths or cut from our own recordings), cut the street ambience and the music, and build the symbol font |

The EditMode tests run with **Window > General > Test Runner**.

## Licence

**All rights reserved.** This is not an open-source project: the source is published as our Game Off entry. You may look at it, learn from it and take inspiration from it, and build and run this project from it. Any other use - copying our code or content into other projects, changing it to pass it on, or passing it on - needs our permission, see [`LICENSE`](LICENSE). Everything we did not make ourselves - fonts, animations, music, Unity packages and the Asset Store packages - is listed with its source and licence in [`CREDITS.md`](CREDITS.md) and keeps its own licence. Most of the textures and models of the polling station were made with AI tools and then reworked by the team, and parts of the code and the tools were written with the help of AI assistants; see [AI-generated content](CREDITS.md#ai-generated-content).
