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

## Status: 0.4.0-beta

**Playable from start to finish:** a new colony begins with its founding queen landing in the garden;
a field journal sets the next goal at every moment; a storm and a windfall shape each year; the year
ends with the nuptial flight and the choice to follow a daughter, who lands in a new garden and starts
again. Saves, settings, a field-guide interface and builds for Windows and Linux.

### The hook and the loop (0.4)
- [x] **Founding:** a winged queen comes down in the garden, breaks off her wings (they stay on the
      ground), digs a small chamber alone, seals herself in and raises a first clutch of 8 workers on
      her own reserves. About three and a half minutes; the camera follows her down. Every new colony
      and every daughter starts this way, so the lineage loop closes on the opening.
- [x] **Field journal (J):** 15 milestones in the order a colony reaches them. The next one is always
      on screen with its progress ("Next: A granary, 12/20 store cells"); reaching one plays a chime.
      The journal also shows how close this year is to earning each daughter trait.
- [x] **A storm and a windfall each year:** the storm is announced a minute ahead (heavy rain, a real
      test of the drainage); the windfall is a 260-food picnic crumb far from the nest, worth a trail.
- [x] **Feel:** dust puffs where cells are dug, thunder, a fanfare when the colony is born.
- [x] **Field-guide interface:** paper panels and ink, IM Fell English headings, handwritten field
      notes, a specimen plate on the title screen.
- [x] **Short years** option (36 minutes) for a first try; tutorial rewritten around the founding.
- [x] **Balance:** founded colonies raise winged queens in their first year (5 of 6 test gardens);
      queen eggs need food to spare instead of a 40%-full store, so big granaries are no longer
      a handicap; flooded nurseries no longer stop laying; floods drain faster.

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
| ![The founding queen lands](docs/screenshots/f01-landing.jpg) | ![Her wings on the ground](docs/screenshots/f02-wings.jpg) |
| ![Sealed in with her first eggs](docs/screenshots/f04-sealed.jpg) | ![The field journal](docs/screenshots/f06-journal.jpg) |
| ![A storm is coming](docs/screenshots/f07-storm.jpg) | ![A windfall](docs/screenshots/f08-windfall.jpg) |
| ![Title](docs/screenshots/01-title.jpg) | ![The tutorial starts with the founding](docs/screenshots/f03-digging.jpg) |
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
| J | Field journal |
| R | Rain now |
| T | Show or hide scent trails |
| Space, `+`, `-` | Pause and speed (1×, 2×, 4×) |
| F5, F9 | Quick save, quick load |
| Esc | Menu |

Trail, Avoid and Cancel work on the surface (above the ground line); the other tools on the soil.

## Tools

```bash
./tools/test.sh                 # 52 core tests, no engine needed (./tools/test.sh save: only "save" tests)
./tools/balance.sh [years] [seeds] [profile]   # whole years headless: idle, good nest, founding
./tools/balance.sh trace good 4 74   # every 30 s of one colony: jobs, food, water, weather
./tools/flow_check.sh           # click through the real game: new, pause, save, title, continue,
                                # a year, a daughter, the tutorial (own save files) -> FLOW OK
./tools/screenshots.sh out/ [n] # a scripted year: 19 PNGs (xvfb on Linux); n = stop after n shots
./tools/screenshots.sh out/ 99 founding   # the opening: the founding queen, journal, storm, windfall
./tools/export.sh [windows|linux|all]   # builds/ and zips (needs the 4.7 .NET export templates)
python3 tools/make_icon.py      # redraw godot/icon.png
```

Saves live in `%APPDATA%\Undermound\` (Windows) or `~/.local/share/Undermound/` (Linux):
`colony.sav`, `lineage.json`, `settings.cfg`.
