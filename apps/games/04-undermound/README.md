# Undermound

A 3D colony sim inside a living glass ant farm. Dig the nest, mark nurseries and food stores, and
guide your colony through a year in the garden: rain and floods, a wolf spider at the entrance,
winged queens in summer, a race for food in autumn and a frozen winter. *Every tunnel you dig,
your colony fills.*

The vision: [`docs/GAME_DESIGN.md`](docs/GAME_DESIGN.md). Decisions: [`docs/DECISIONS.md`](docs/DECISIONS.md).

![Spring overview](docs/screenshots/03-spring.jpg)

| | |
|---|---|
| ![The wolf spider at the entrance](docs/screenshots/05-spider.jpg) | ![The nuptial flight](docs/screenshots/07-flight.jpg) |
| ![The queen and her brood](docs/screenshots/04-nest.jpg) | ![Autumn](docs/screenshots/09-autumn.jpg) |
| ![Winter](docs/screenshots/10-winter.jpg) | ![Spring meltwater](docs/screenshots/12-melt.jpg) |

Built in **Godot 4.7 with C#** (.NET 8). The simulation (`godot/core/`) is plain C# with no Godot
types, so it can move to Unity later; the 3D view is in `godot/game/`.

## Status: 0.3.0-beta

**Playable from start to finish:** title screen, tutorial, a full year, the year report, and following a
daughter queen into a new garden, with saves, settings and a lineage that grows across colonies.
Builds for Windows and Linux.

### The colony (0.1–0.2)
- [x] Dig tunnels by painting; ants dig, carry soil up and build a mound
- [x] Nursery and food store rooms; the queen settles in the deepest dry nursery cell
- [x] Brood grows with warmth and nurses' care; castes: workers, soldiers, winged queens
- [x] Foraging with scent trails; painted trails to lead foragers; avoid flags; alarm scent
- [x] Priority sliders: dig, forage, nurse, and the soldier share of new brood
- [x] Four seasons with temperature by depth; winter, snow and spring meltwater
- [x] Rain and floods; ants climb out of deep water; brood and the queen are carried to dry cells
- [x] The wolf spider; soldiers fight it; the nuptial flight; game over when the queen dies

### New in the beta (0.3)
- [x] **Save and load:** autosave every season and on quit, Continue on the title, F5/F9; a loaded
      game plays on exactly as the saved one would have
- [x] **Menus:** title, pause (Esc), settings (volumes, fullscreen, autosave, hints), controls
- [x] **Tutorial: the first spring**: eight guided steps checked against the colony; rain and the
      spider wait for their lessons; resumes after loading
- [x] **The lineage:** after a year, follow one of your daughter queens into a new garden; she
      carries a trait earned by how her colony lived (Well-fed, Hardy, Fierce, Swift, Diggers,
      Swimmers), up to three in all; a family tree of every colony
- [x] **Look tool (7):** click an ant or the queen to see what it is doing; F follows it, Q finds the queen
- [x] **Music** composed by the game: a loop for each season and a tension layer for floods and the spider
- [x] **Food balance:** ants eat less as the air cools; the queen keeps a reserve and stops laying in
      autumn; a decent nest gets through its first winter without starving
- [x] **Fixes:** ants no longer wait for ever at the edge of flooded rooms (a colony could starve
      beside plenty of food; 40+ diggers could sit idle all winter)
- [x] **Look:** soil drawn per pixel (grain, pebbles, crisp ragged layers); app icon

| | |
|---|---|
| ![Title](docs/screenshots/01-title.jpg) | ![Tutorial](docs/screenshots/19-tutorial.jpg) |
| ![Daughters](docs/screenshots/14-daughters.jpg) | ![Lineage](docs/screenshots/15-lineage.jpg) |
| ![Look tool](docs/screenshots/18-inspector.jpg) | ![Pause](docs/screenshots/16-pause.jpg) |

Next: a playtest round, then recorded sound, a second species and garden, controller support and
the Steam page (see the vision, §16).

## Play the beta

Download a build (or make one, below), unzip it and run `Undermound.exe` (Windows) or
`Undermound.x86_64` (Linux). .NET is included. The player's readme is
[`docs/BETA_README.txt`](docs/BETA_README.txt).

## Run from source

Needs the Godot 4.7 **.NET** edition and the .NET 8 SDK.

```bash
cd godot
dotnet build Undermound.csproj   # compile the C#
godot --path .                   # or open project.godot in the Godot editor and press F5
```

| Control | Does |
|---|---|
| Left drag | Use the tool (Shift + drag erases) |
| 1–7 | Tools: Dig, Nursery, Store, Trail, Avoid, Cancel, Look |
| `[` `]` | Brush size |
| Right drag, WASD | Move the camera |
| Mouse wheel | Zoom toward the pointer |
| F, Q | Follow the picked ant; find the queen |
| R | Rain now |
| T | Show or hide scent trails |
| Space, `+`, `-` | Pause and speed (1×, 2×, 4×) |
| F5, F9 | Quick save, quick load |
| Esc | Menu |

Trail, Avoid and Cancel work on the surface (above the ground line); the other tools on the soil.

## Tools

```bash
./tools/test.sh                 # 47 core tests, no engine needed (./tools/test.sh save: only "save" tests)
./tools/balance.sh [years] [seeds]   # play whole years headless, season by season, two player profiles
./tools/balance.sh trace good 4 74   # every 30 s of one colony: jobs, food, water, weather
./tools/flow_check.sh           # click through the real game: new, pause, save, title, continue,
                                # a year, a daughter, the tutorial (own save files) -> FLOW OK
./tools/screenshots.sh out/ [n] # a scripted year: 19 PNGs (xvfb on Linux); n = stop after n shots
./tools/export.sh [windows|linux|all]   # builds/ and zips (needs the 4.7 .NET export templates)
python3 tools/make_icon.py      # redraw godot/icon.png
```

Saves live in `%APPDATA%\Undermound\` (Windows) or `~/.local/share/Undermound/` (Linux):
`colony.sav`, `lineage.json`, `settings.cfg`.
