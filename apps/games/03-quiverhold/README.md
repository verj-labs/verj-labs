# Quiverhold

A 3D base-building survival strategy game. Build a frontier settlement in Ashen Vale, turn the
land's trees, stone and iron into arrows, catapult shot and ballista bolts, and have your carriers
walk them to the towers that keep the horde out. **Your walls are only as strong as your supply
lines.**

The design: [`docs/GAME_DESIGN.md`](docs/GAME_DESIGN.md). Why this genre:
[`docs/MARKET_RESEARCH.md`](docs/MARKET_RESEARCH.md). Decisions: [`docs/DECISIONS.md`](docs/DECISIONS.md).

![The settlement on day 6](docs/screenshots/07-day-overview.jpg)

| | |
|---|---|
| ![Carriers on the supply lines](docs/screenshots/03-supply-lines.jpg) | ![The first night](docs/screenshots/04-first-night.jpg) |
| ![The supply view](docs/screenshots/05-supply-view.jpg) | ![Catapults and the palisade at night](docs/screenshots/06-catapults.jpg) |
| ![The final siege and the Blight Heart](docs/screenshots/09-final-siege.jpg) | ![The end of the map](docs/screenshots/10-end.jpg) |

Built in **Godot 4.7 with C#** (.NET 8), like Undermound. The simulation (`godot/core/`) is plain
C# with no Godot types, so it can be tested outside the engine and moved to Unity later; the 3D
view is in `godot/game/`.

**The art direction is not decided: every model, colour and sound is a placeholder.** Models are
plain shapes made in code. Any of them can be replaced by dropping a model file (`.glb`, `.obj`,
...) into `godot/art/` under its slot name; no code changes. See
[`godot/art/README.md`](godot/art/README.md) for the slots and conventions.

## Status: 0.1, the first playable map

- [x] Ashen Vale: a 72x72 map with forest, stone, iron, fertile fields, ponds and three Blight nests
- [x] Build radius from the Town Hall and Outposts; construction sites that carriers supply and build
- [x] 18 buildings: Town Hall, House, Lumber Camp, Quarry, Mine, Farm, Fletcher, Stonecutter,
      Forge, Stockpile, Depot, Archer Tower, Catapult, Ballista, Outpost, Palisade, Stone Wall,
      Gate, plus free roads (1.5x carrier speed)
- [x] Three ammunition chains: logs → arrows, stone → shot, ore + logs → bolts; food for growth
- [x] Logistics: requests and offers matched to carriers by priority (dry towers first, then
      sites, workshops, surplus to storage); depots as forward armouries; carriers you can see
      carrying logs, stone and arrow bundles
- [x] Settlers as a count: houses and food grow them; towers are crewed first, a slider keeps a
      share free as carriers and builders
- [x] Towers with magazines: ammo bars that flash amber when low, flags that drop when dry,
      alerts when a tower runs out; catapult splash and minimum range; ballista bolts that pierce
      armour and lines
- [x] The horde on a flow field: goes around short walls, breaks long ones; Husks, Runners and
      Crows that hunt carriers, armoured Brutes, Wallbreakers, and the Blight Heart boss
- [x] Days and nights: a wave from announced nests at dusk, gone at dawn; the Blight spreads and
      halves harvests; the final siege on the last night; victory, defeat and a score
- [x] Difficulty (Easy, Normal, Hard) and length (5, 8 or 12 days)
- [x] Strategy camera, supply view, territory overlay, placement ghosts and range rings,
      building panel with priority, pause and demolish, clickable alerts
- [x] Day and night lighting with torches, smoke, dust and hit effects; sound made in code
- [x] Placeholder art that a drop-in `godot/art/` folder replaces slot by slot
- [x] 30 core tests, a build-order bot that must win the map, an in-engine input test, and a
      scripted screenshot run

Next (0.2): save and load, fog of war and watchtowers, tower upgrades, fire arrows and pitch,
carts and stables, the tutorial day, a second map; art and sound once the direction is set.

## Run it

Needs the Godot 4.7 **.NET** edition and the .NET 8 SDK.

```bash
cd godot
dotnet build              # compile the C#
godot --path .            # or open project.godot in the Godot editor and press F5
```

| Control | Does |
|---|---|
| Build bar (bottom) | Pick a building; click to place. Shift keeps the tool |
| Drag | Draw walls, gates and roads (Ctrl-drag removes roads) |
| Left click | Select a building (priority, pause, demolish in its panel) |
| Right click, Esc | Cancel the tool or the selection |
| WASD, arrows, right-drag, screen edges | Move the camera |
| Mouse wheel | Zoom toward the pointer |
| Q / E | Turn the camera 45 degrees |
| Tab | Supply view |
| Space, 1, 2, 3 | Pause and speed |
| Delete | Demolish the selected building |
| F1 | Help |

## Tests and screenshots

```bash
./tools/test.sh                 # 30 core tests incl. the bot playing a full map (no engine needed)
./tools/test.sh tower           # only tests whose name contains "tower"
./tools/uitest.sh               # drives the real game with mouse and keys (xvfb on Linux)
./tools/screenshots.sh out/     # the bot plays a map; saves 10 PNGs (xvfb on Linux)
```

Without a GPU, set `VK_ICD_FILENAMES` to a software Vulkan driver (lavapipe).
