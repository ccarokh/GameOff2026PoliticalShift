# Config

The settings and data assets of the game (#3560), by area. Moved here with their `.meta`, so every reference still finds them by GUID.

| Folder | Holds |
|---|---|
| `Game/` | GameSettings, the election ladder, shifts, time and the day-night profile |
| `Hud/` | HudSettings |
| `Guards/` | the guards' day, sight and post sight; `Resources/GuardWalk` |
| `Counting/` | CountingSettings |
| `Distractions/` | DistractionSettings, ColaSettings |
| `Shop/` | ShopCatalog, `Items/`, `Effects/` |
| `Audio/Resources/` | SfxLibrary |
| `Tools/Resources/` | ToolModels |

Assets loaded with `Resources.Load` by name (GuardWalk, SfxLibrary, ToolModels) sit in a `Resources` folder of their area - the name stays the same, so the loaders are unchanged.

The data of the character generator stays with the component (`Assets/Components/CharacterGenerator/Data`): it belongs to that system, not to this game's configuration.
