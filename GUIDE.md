# Iron Meridian: guide

Start the game: `build\IronMeridian.exe`. It opens in full screen, measures the PC on the first start and picks one of five graphics levels. You can change all of it under Options.

## Mouse

**Right selects. Left attacks what it points at, and otherwise simply sends your units there.** The right button never attacks anything.

| Button | What it does |
|---|---|
| **Right** on your own unit or building | selects it |
| **Right** or **left**, hold and drag | selects everything in the box |
| **Right** on the ground | go there |
| **Right** on an enemy | shows what it is |
| **Left** on an enemy, a city, a building, a bridge | **attack it** |
| **Left** on empty ground | **go there**, without shooting at the ground |
| **Left** with nothing selected | selects, like the right button |
| **Ctrl + left** on the ground | fire at that spot |

`Esc` or the Deselect button lets go of the units. The mouse pointer and the line next to it always say what a click will do. You don't have to hit exactly: a click close to an enemy counts.

Options has two other schemes: "left does everything" (like the old classics) and "left selects, right gives orders" (like most newer games).

## The screen

At the bottom are five sections, also on the keys `F1` to `F5`: **Offensive**, **Defensive**, **Economy**, **Intelligence** and **Satellites**, and next to them **Research**. On the right edge are your super weapons with the time until they are ready; click one, then the target. The radar is at the bottom left, the selected units at the bottom right.

## A match in five steps

1. **Skirmish**: choose your country, the opponent, easy / medium / hard, map, weather and time of day. Weapon groups such as nuclear weapons can be switched off here.
2. **Build**: select a construction rig, then a power station, a logistics centre and a barracks. Trucks fetch raw materials by themselves.
3. **Earn**: put oil pumps on oil wells, take cities with soldiers and hold the trade route in the middle. The list at the top left always shows what to **take**, **attack** and **protect** and what it is worth. A click on a line jumps there.
4. **Research**: a project takes 6 to 24 seconds. Click any project, however far away: the Research Institute works through everything it needs before it, one after the other.
5. **Win**: destroy every building of the enemy.

Destroying enemies, finishing buildings and research, taking cities and bringing convoys home raise your **rank**. A higher rank opens stronger weapons.

Watch the power bar at the top. With too little electricity everything is built more slowly, and below 75 percent radar, defences and silos switch off.

## Strikes with aircraft

Offensive > Strikes opens the strike planner:

1. Pick the bomb. Every aircraft carries what the real one carries, and every bomb has its price: plain bombs are cheap, guided ones cost more, the big bunker busters cost most. The planner shows how many each jet takes along.
2. Pick the aircraft and the air base.
3. Click the target and press Enter.

Everything on the way and at the target lights up: enemies, buildings, air defence and how far it reaches. While the strike is on its way you see the bombs and what they destroy.

A small **live picture** above the radar shows strikes, interceptions and missiles that happen somewhere else. Click it to fly along with that jet or missile, or to look at that place. The cross closes it, and Options can switch it off.

Everything can be bombed: units, bridges, oil wells, whole cities. When civilians die, world opinion falls, and that costs trade.

Aircraft fly like aircraft: they need a runway, they climb, bank and circle, and never stand still in the air. Above Mach 1 you see the cone of vapour and hear the double bang when it reaches you.

**Bunker busters** go through concrete: the deep bomb for normal buildings, the heavy one (Northwind, Highland and Manta Wing) for silos and headquarters, the giant one only in the Manta Wing.

## Missile silos

Click a silo (or its picture on the right edge), choose the missile, then the target. The lid opens, the missile climbs out and flies to the target; the shaft stays empty for a while and then loads again.

- **Missile Silo**: cruise missile, ballistic missile, salvo of six, hypersonic missiles.
- **ICBM Silo**: intercontinental missile with a conventional, nuclear or hydrogen warhead. The last two need research.

## Seeing the enemy

- **Radar** makes air defence and interceptors reach much further, so that aircraft and missiles are stopped long before they arrive. Research extends this once more.
- **Discovery Satellite** (research, needs the Space Centre): one click shows every enemy on the whole map. Ready again every 60 seconds, free of charge.
- **Tab** switches to the live satellite picture: bases, movements and cities from above.
- An enemy who comes close or shoots at you always stays visible. `F` jumps from one known enemy to the next.
- **Stealth aircraft** cannot be seen by radar. They strike and come home unharmed, unless they fly above the enemy for too long. Then he sees them for some seconds and shoots.

## Secure an area

Select soldiers, vehicles or aircraft, press `G`, click the middle of the area and drag to make the circle bigger. A shield marks the middle. The units spread out inside, aircraft take turns circling above it, everybody attacks whatever comes in and returns to their post afterwards. Click the shield to see who is there, to change the size or to end it. Send more units there by clicking the shield with them.

## Against tanks

Anti-tank missiles destroy a tank with one hit: the **Anti-Armour Post** (Defensive), soldiers with guided missiles, attack helicopters and most infantry fighting vehicles. The heaviest tanks have a protection system that catches the first missiles.

## Keys

| Key | Action | Key | Action |
|---|---|---|---|
| Q | whole army | A | attack move |
| W | all aircraft | G | secure an area |
| E | all of the same type | S | stop |
| Ctrl + 1-9, 1-9 | set and call a group | H | hold position |
| Space | jump to the last alarm | X | scatter |
| Home | jump to your base | B | aircraft return |
| Tab | satellite view | U | unload |
| F | next known enemy | P | pause |
| F1-F5 | sections | F6 or T | research |
| R | turn a building before placing | Esc | one step back |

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
    python pipeline/make.py surfaces | leaves       concrete, brick, soil ... and the leaves of the trees, from free photographs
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

All photographs are real and in the public domain or released under CC0; most were taken by photographers of the US government. Author, licence and original page of each one are in `game\photos\credits.json` and in the main menu under "Photos and sources". `make.py photos` reads the licence again before it uses a picture and refuses everything else. Surfaces (concrete, brick, soil) and leaves are made from photographs by ambientCG.com (CC0), the coastlines after Natural Earth (public domain). Models, explosions, flags, faces, music and sounds are made by the recipes in this project.

The game is made with the Godot Engine and .NET, both free under the MIT licence.

## Known gaps

- No saving during a match.
- Never tested on a real weak PC.
- The sound has only been measured, not listened to.
