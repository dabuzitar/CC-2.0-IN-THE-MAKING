# Iron Meridian: guide

Start the game: `build\IronMeridian.exe`. It opens in full screen, measures the PC on the first start and picks one of five graphics levels. You can change all of it under Options.

## Mouse

**Right selects and sends. Left attacks.** The right button never attacks anything.

| Button | What it does |
|---|---|
| **Right** on your own unit or building | selects it |
| **Right**, hold and drag | selects everything in the box |
| **Right** on the ground | **go there** |
| **Right** on an enemy | shows what it is |
| **Left** on an enemy, a city, a building, a bridge | **attack it** |
| **Left** on the ground | **attack that place**: the army fights its way there, jets bomb the spot |
| **Left** with nothing selected | selects, like the right button |

`Esc` or the Deselect button lets go of the units. The mouse pointer and the line next to it always say what a click will do. You don't have to hit exactly: a click close to an enemy counts.

Options has two other schemes: "left does everything" (like the old classics) and "right gives orders" (like most newer games).

## A match in five steps

1. **Skirmish**: choose your country, the opponent, easy / medium / hard, map, weather and time of day. Weapon groups such as nuclear weapons can be switched off here.
2. **Build**: select a construction rig, then a power station, a logistics centre and a barracks. Trucks fetch raw materials by themselves.
3. **Earn**: put oil pumps on oil wells, take cities with soldiers and hold the trade route in the middle. The list at the top left always shows what to **take**, **attack** and **protect** and what it is worth. A click on a line jumps there.
4. **Grow**: fighting, building and research raise your rank. A new rank opens new projects in the Research Institute.
5. **Win**: destroy every building of the enemy.

Watch the power bar at the top. With too little electricity everything is built more slowly, and below 75 percent radar, defences and silos switch off.

## Weapons

- The five sections at the bottom (F1 to F5) hold everything you can build or order: Offensive, Defensive, Economy, Intelligence, Satellites. Point at a picture to read what it does, what it is good against and what stops it.
- **Strike planner** (Offensive > Strikes): pick a type of strike, choose aircraft and air base, click the target, press Enter. The jets fly there, strike and come back.
- **Super weapons** are on the right side: every one you have, its loading time and one click to aim. Aiming switches to the satellite picture when you have one. You can also click a silo and then the target.
- **Research** (F6 or T): the tree starts with F-16 and F-15 class jets. Stealth jets, heavy bombers, the flying wing, small nuclear bombs for jets, ballistic missiles, the hydrogen bomb and the secret projects have to be researched.
- **Stealth aircraft** cannot be seen by radar. They strike and come home unharmed, unless they fly above the enemy for too long. Then he sees them for some seconds and shoots.
- **Radar** makes air defence and interceptors reach much further. With a radar station, missiles are stopped far outside the base.
- **Live pictures** open above the radar when your defences meet a missile or your own strike arrives somewhere outside the view. Click on the picture to go there, or on the cross to close it. They can be switched off in the options.
- Everything can be destroyed: cities, bridges, oil wells, harbours, power lines. World opinion falls when civilians die, and that costs trade.

## Keys

| Key | Action | Key | Action |
|---|---|---|---|
| Q | whole army | A | attack move |
| W | all aircraft | G | guard |
| E | all of the same type | S | stop |
| Ctrl + 1-9, 1-9 | set and call a group | H | hold position |
| Space | jump to the last alarm | X | scatter |
| Home | jump to your base | B | aircraft return |
| Tab | satellite view | U | unload |
| F1-F5 | sections | F6 or T | research |
| R | turn a building before placing | P | pause |

Arrow keys or the screen edge scroll, the wheel zooms, dragging with the middle button turns the view, End turns it back. A click on the radar jumps there.

## How to change things

**In the finished game, without tools:** put a file with the same path into `build\custom\`. It wins over the original. Example: another picture for the main tank goes to `build\custom\photos\tank_citadel.jpg`. Delete it and the original is back.

**In the project:** everything that is not code is a separate file in `game\`:

| Folder | Contents |
|---|---|
| `data\countries\<region>\<id>.json` | one file per country: name, leader, army, economy, intelligence |
| `data\` (other folders) | weapons, units, buildings, strikes, operations, research, explosions, weather, difficulty, interviews, texts |
| `photos` | the real photographs, one per unit; `<id>.east.jpg` is used for countries with eastern equipment |
| `models` `textures` `icons` `flags` `portraits` `sounds` `globe` | 3D models, pictures and sound |

The code is in `game\scripts\`: `sim` (rules, no graphics), `ai` (computer opponent), `view` (3D), `ui`, `audio`, `app`.

The recipes that make the models, pictures and sounds are in `pipeline\`:

    python pipeline/make.py models tank_citadel     one model (no name = all)
    python pipeline/make.py photos                  the photographs named in pipeline/photos/choices.json
    python pipeline/make.py textures | effects | icons | flags | globe | portraits | sounds | music
    python pipeline/make.py check                   lists missing files
    python pipeline/make.py test                    checks all data and the three difficulty levels
    python pipeline/make.py test strikes            every strike with every aircraft: does it destroy something?
    python pipeline/make.py test operations         every special operation: does it have an effect?
    python pipeline/make.py test sky                how many missiles are stopped, how many jets come home
    python pipeline/make.py test mirror doctrine 8  how strong each army style is
    python pipeline/make.py export                  builds the finished game in build\

After changing data, run `check` and `test`, then `export`. A misspelled field is reported, not ignored. `export` replaces the original files in `build\`, but not your own files in `build\custom\`.

All tests run through `pipeline/hidden_run.py`: invisible and silent.

**Another photograph:** add or change a line in `pipeline\photos\choices.json`: which picture from `tools\photos`, which part of it (`crop`), signs or lettering that should become unreadable (`blur`), and `whole` for an object on a plain background that must not be cut off. A name ending in `.east` is the picture for countries with eastern equipment. Then run `make.py photos`. New candidates are collected by `pipeline\photos\from_categories.py` from the lists in `pipeline\photos\lists`; each list has the name of its folder in `tools\photos`.

## Where the pictures come from

All photographs are real and in the public domain or released under CC0; most were taken by photographers of the US government. Author, licence and original page of each one are in `game\photos\credits.json` and in the main menu under "Photos and sources". `make.py photos` reads the licence again before it uses a picture and refuses everything else. Models, textures, explosions, flags, faces, music and sounds are made by the recipes in this project.

The game is made with the Godot Engine and .NET, both free under the MIT licence.

## Known gaps

- No saving during a match.
- Never tested on a real weak PC.
- The sound has only been measured, not listened to.
