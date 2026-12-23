# Iron Meridian: guide

Start the game: `build\IronMeridian.exe`. It opens in full screen, measures the PC on the first start and picks one of five graphics levels. You can change all of it under Options.

## How to play

1. **Skirmish**: choose your country, the opponent, easy / medium / hard, map, weather and time of day. Weapon groups such as nuclear weapons can be switched off here.
2. Select a construction rig and build a power plant, a logistics centre and a barracks. Trucks bring in raw materials by themselves; derricks bring oil.
3. **Trade route**: the marked strip in the middle of the map. Whoever holds it earns from world trade. If the enemy holds it, your income falls until you take it back.
4. Destroy all enemy buildings.

The five sections at the bottom (F1 to F5):

| Section | What it holds |
|---|---|
| Offensive | army, aircraft, ships, strike planner, attack operations, research |
| Defensive | guns, air defence, missile interceptors, repairs, smoke |
| Economy | power, supply, oil, trade |
| Intelligence | spies, sabotage, radar jamming |
| Satellites | satellite pictures; the more you know, the closer you can zoom in on the enemy base |

**Strike planner** (Offensive > Strikes): pick the type of strike, choose how many aircraft from which air base, click any target, then press Enter. The jets strike and fly back.

### Keys

Left button selects, right button gives orders (Options has a classic mode with orders on the left button).

| Key | Action | Key | Action |
|---|---|---|---|
| A | attack move | Q | whole army |
| G | guard | W | all aircraft |
| S | stop | E | all of the same type |
| H | hold position | Space | jump to the last alarm |
| X | scatter | Home | jump to your base |
| B | aircraft return | Tab | satellite view |
| U | unload | P | pause |
| R | turn a building before placing | Ctrl + 1-9, 1-9 | set and call a group |

Arrow keys or the screen edge scroll, dragging with the right button pans, dragging with the middle button turns the view, End turns it back.

## How to change things

**In the finished game, without tools:** put a file with the same path into `build\custom\`. It wins over the original. Example: a new flag goes to `build\custom\flags\...` under the same file name as in `build\flags\`. Delete it and the original is back.

**In the project:** everything that is not code is a separate file in `game\`:

| Folder | Contents |
|---|---|
| `data\countries\<region>\<id>.json` | one file per country: name, leader, army, economy, intelligence |
| `data\` (other folders) | weapons, units, buildings, strikes, operations, weather, difficulty, interviews, texts |
| `models` `textures` `icons` `flags` `portraits` `sounds` `globe` | pictures, 3D models and sound |

The code is in `game\scripts\`: `sim` (rules, no graphics), `ai` (computer opponent), `view` (3D), `ui`, `audio`, `app`.

The recipes that make the models, pictures and sounds are in `pipeline\`:

    python pipeline/make.py models tank_citadel     one model (no name = all)
    python pipeline/make.py textures | icons | flags | globe | portraits | sounds | music
    python pipeline/make.py test                    checks all data and the three difficulty levels
    python pipeline/make.py export                  builds the finished game in build\

After changing data, run `test`, then `export`. A misspelled field is reported, not ignored. `export` replaces the original files in `build\`, but not your own files in `build\custom\`.

All tests run through `pipeline/hidden_run.py`: invisible and silent.

## Known gaps

- No saving during a match.
- Navy-focused armies (Sea Control, 8 countries) are too weak on maps with little water.
- Never tested on a real weak PC; the sound has only been measured, not listened to.
