# Quiverhold

A 3D base-building survival strategy game. Build a frontier settlement, turn the land's trees,
stone and iron into ammunition, and have your carriers walk it to the towers that keep the horde
out. **Your walls are only as strong as your supply lines.**

The design: [`docs/GAME_DESIGN.md`](docs/GAME_DESIGN.md). How the code is built:
[`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md). Decisions: [`docs/DECISIONS.md`](docs/DECISIONS.md).
Why this genre: [`docs/MARKET_RESEARCH.md`](docs/MARKET_RESEARCH.md).

![The settlement on day 6](docs/screenshots/09-day-overview.jpg)

| | |
|---|---|
| ![Main menu](docs/screenshots/01-main-menu.jpg) | ![Choosing difficulty and doctrines](docs/screenshots/02-map-setup.jpg) |
| ![Landing](docs/screenshots/13-landing.jpg) | ![Fog of war and the tutorial objective](docs/screenshots/14-fog-and-objectives.jpg) |
| ![Carriers on the supply lines](docs/screenshots/04-supply-lines.jpg) | ![The supply view at night](docs/screenshots/06-supply-view.jpg) |
| ![A market's trade orders](docs/screenshots/07-market.jpg) | ![A tower and its upgrade](docs/screenshots/08-upgrade.jpg) |
| ![The final siege](docs/screenshots/11-final-siege.jpg) | ![The end screen with unlocks](docs/screenshots/12-end.jpg) |
| ![The same engine as a cyberpunk theme](docs/screenshots/neon-02-day.jpg) | ![Neon at night](docs/screenshots/neon-03-night.jpg) |

Built in **Godot 4.7 with C#** (.NET 8). The rules (`godot/core/`) are plain C# with no engine
types; the 3D view and interface are in `godot/game/`.

**Everything game-specific is data.** Goods, recipes, buildings, ammunition, enemies, waves,
maps, doctrines, achievements and the game's name live in a content pack
(`godot/content/<theme>/`). The code only has generic systems (producers, harvesters, planters,
towers that fire an ammo good, storage, a market and a treasury...). A second pack,
`content/neon`, turns the same engine into a cyberpunk game where scrap becomes bullets, as proof.
See [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md).

**The art direction is not decided: every model, colour and sound is a placeholder.** Any model
can be replaced by dropping a file into `godot/art/` under its slot name
([`godot/art/README.md`](godot/art/README.md)); no code changes.

## Status: 0.2, systems and content

- [x] Data-driven content packs with validation that names the file and entry of every mistake
- [x] 28 buildings, 13 goods, 7 enemies (medieval pack): wood → arrows; arrows + pitch → fire
      arrows; stone → shot; ore + charcoal → iron → bolts; grain, fish and foraging for food
- [x] Foresters plant saplings that grow back into forest; lumber camps leave young trees alone
- [x] Gold: taxes at dawn, bounties, a market that sells surplus above a stock line and buys
      below one; gold costs (stables, top upgrades)
- [x] Stables with carts that carry four loads, on roads only
- [x] Tower and workshop upgrades, delivered and fitted like construction
- [x] The Pitch Cauldron (burning area damage), fire arrows that set enemies alight
- [x] Gnawers that go for your stores and eat them
- [x] Fog of war; watchtowers that see far and sound a warning
- [x] Choosing where to land the Town Hall; arrows at the screen edge toward tonight's nests
- [x] 10 maps: a tutorial with step-by-step objectives, a 5-map campaign (Ashen Vale,
      Riverbend, Iron Hills, Blackmarsh, The Last Pass), 3 challenge maps (Arrows Only, No Walls,
      One Depot) and Endless Plains
- [x] Campaign progress: winning opens maps and unlocks buildings and doctrines; 8 doctrines
      chosen before a map; 13 achievements; best scores
- [x] Save and load (3 slots, F5/F9 quick save), settings (volume, camera, edge pan, shadows,
      fullscreen, theme), pause menu, main menu
- [x] 47 core tests (every system, every map, save/load continuing identically, 2,000 enemies
      at about 2 ms per tick), an in-engine input test, and a bot that wins every campaign map

From 0.1: day and night with waves at dusk and the final siege, the Blight, supply view,
build radius and outposts, walls and gates, catapults and ballistae, crews and carriers.

Next: real art and audio once the direction is set, playtests with people, balance from those
playtests, and the Steam build.

## Run it

Needs the Godot 4.7 **.NET** edition and the .NET 8 SDK.

```bash
cd godot
dotnet build              # compile the C#
godot --path .            # or open project.godot in the Godot editor and press F5
```

### Build the Mac app

`godot/export_presets.cfg` has a macOS preset: a universal app (Apple Silicon and Intel), ad-hoc
signed, with the content packs included. With the Godot 4.7 .NET export templates installed:

```bash
cd godot
godot --headless --export-release "macOS" ../out/Quiverhold-macOS.zip
```

The app is not notarized (that needs an Apple Developer account), so the first time macOS asks,
right-click the app and choose Open, or run `xattr -cr Quiverhold.app`.

| Control | Does |
|---|---|
| Build bar (bottom) | Pick a building; click to place. Shift keeps the tool |
| Drag | Draw walls, gates and roads (Ctrl-drag removes roads) |
| Left click | Select a building: priority, pause, recipe, upgrade, trade orders, demolish |
| Right click | Cancel the tool or the selection |
| WASD, arrows, right-drag, screen edges | Move the camera |
| Mouse wheel | Zoom toward the pointer |
| Q / E | Turn the camera 45 degrees |
| Tab | Supply view |
| Space, 1, 2, 3 | Pause and speed |
| Esc | Pause menu: save, load, settings, help |
| F5 / F9 | Quick save / quick load (slot 1) |
| Delete | Demolish the selected building |

## Tests and screenshots

```bash
./tools/test.sh                 # 47 core tests (no engine needed)
./tools/test.sh market          # only tests whose name contains "market"
./tools/uitest.sh               # the real game driven with mouse and keys (xvfb on Linux)
./tools/screenshots.sh out/     # the bot plays a map and saves PNGs; add --pack=neon or --map=first_light
```

Without a GPU, set `VK_ICD_FILENAMES` to a software Vulkan driver (lavapipe).
