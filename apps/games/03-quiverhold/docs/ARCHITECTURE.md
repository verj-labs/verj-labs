# Quiverhold: architecture

The game is an engine of **generic systems** fed by a **content pack** of plain data. Nothing in
the code knows what an arrow, a Lumber Camp or a Husk is. A theme (medieval, cyberpunk, ...) is a
folder of JSON files; a new chain ("bullets from iron") is a few lines of JSON.

```
godot/
  core/        the rules: plain C#, no engine types (runs in tests without Godot)
  content/     content packs: one folder per theme
    medieval/  the game as designed (Quiverhold)
    neon/      a cyberpunk pack that proves the systems are generic (Neon Bastion)
  game/        the Godot view: 3D, HUD, menus, sound; reads the core and the pack
  art/         drop-in models that replace the placeholders (see art/README.md)
tests/         core tests, run with tools/test.sh
```

## The systems

| System | What it does | Driven by |
|---|---|---|
| **Goods** | Anything that can be stored or carried. Tags give meaning: `material`, `food` (eaten), `ammo` (towers, depots), `currency` (the treasury, never carried) | `goods.json` |
| **Resources** | What is on a tile: amount, walkable, buildable, path cost, regrowth, fertile | `resources.json` |
| **Producer** | A building with recipes: inputs to outputs in a time; the player picks the active recipe | `buildings.json` → `producer` |
| **Harvester** | Takes outputs from resource tiles in a radius; depleting (logging) or not (fishing) | `harvester` |
| **Planter** | Turns open ground near it into young growth of a resource (foresters) | `planter` |
| **Regrowth** | Young tiles gain amount over time up to full; harvesters skip tiles below `harvestMin` | resource `growEvery` |
| **Storage** | Capacities by good, by tag or for all; `front` marks an armoury that ammo goes to first | `storage` |
| **Logistics** | Requests (towers, sites, upgrades, inputs, armouries, markets) matched to offers by priority then distance; carriers walk A* paths; carts carry 4× but only on roads | `carts`, `road` |
| **Work orders** | Construction and upgrades: goods are delivered, then a builder works | `cost`, `upgrades` |
| **Towers** | Range, interval, splash, pierce, air; fire their first loaded ammo; ammo sets damage and burning | `tower` |
| **Workers** | Settlers are a count; towers are crewed first, then buildings by priority; the rest carry | `workers`, `housing` |
| **The horde** | Flow fields per target group (`any`, `storage`); behaviours: fly, hunt carriers, eat stores, break walls, spawn | `enemies.json` |
| **Waves** | A daily budget buys a mix of enemies from their first day; final siege and boss; endless mode | `waves.json`, map `waves` |
| **The Blight** | Spreads from nests each day; halves harvests on blighted ground | map nests, `blight.spread` mod |
| **Fog of war** | Buildings reveal around them; you build only where you have seen; watchtowers warn | `sight`, `warns`, map `fog` |
| **Market** | Per good: sell above a stock line, buy below one, at the good's value | `market`, good `value` |
| **Treasury** | The currency good: taxes at dawn (`income`), bounties, trade; costs in it are paid at once | `income`, enemy `bounty` |
| **Maps** | Terrain operations (noise, blob, line with fords, scatter, rect, clear), nests, start goods, rules, objectives | `maps/*.json` |
| **Rules** | Per map: disabled buildings, limits, modifiers (challenge maps) | map `rules` |
| **Modifiers** | Multipliers by key from difficulty, doctrines and map rules (below) | `mods` |
| **Objectives** | A sequence of goals (the tutorial) checked every half second | map `objectives` |
| **Profile** | Maps open and won, unlocked buildings and doctrines, achievements, best scores | map `unlocks`/`rewards`, `achievements.json` |
| **Save/load** | The whole state as versioned JSON; a loaded game continues exactly like the original (tested) | — |

`Sim` is split by system: `Sim.cs` (state, placing, commands), `Sim.Economy.cs` (workers, food,
production, planting), `Sim.Logistics.cs` (requests, carriers, carts), `Sim.Combat.cs` (towers,
projectiles, the horde), `Sim.Waves.cs` (days, waves, blight, fog, market, objectives) and
`Sim.Save.cs`. `Content.cs` holds the schema and validates every reference on load, reporting
the file and entry of each mistake.

## Theming: how to change the ammo, the theme or the name

- **New ammo chain** ("bullets from iron"): add the goods (`iron`, `bullets` with tag `ammo`),
  a building with `"producer": { "recipes": [ { "in": { "iron": 1 }, "out": { "bullets": 20 }, "time": 5 } ] }`,
  and a tower with `"ammo": [ { "good": "bullets", "damage": 5 } ]`. Logistics, depots, the HUD,
  alerts, the bot and the supply view pick it up without code.
- **New theme**: copy `content/medieval` to `content/<id>`, rename things, change `pack.json`'s
  `title`, `tagline`, `enemyName`, categories and texts. It appears under Settings → Theme.
  `content/neon` is a complete small example (scrap → bullets, alloy → rail slugs, credits).
- **New name**: `pack.json` → `title`. The window title, menus and end screen use it. (The C#
  namespace is still `Quiverhold`; renaming it is mechanical and does not affect players.)
- **Looks**: every building, enemy, good, projectile and resource has a `model` archetype for its
  placeholder and a slot for real art (`art/buildings/<id>.glb`, ...). See `godot/art/README.md`.

## Modifier keys

Multipliers, combined by multiplying. Used by difficulties, doctrines and map rules.

| Key | Multiplies |
|---|---|
| `cost.<good>` | building and upgrade costs in that good |
| `out.<good>` | output of every recipe and harvest of that good |
| `time.production`, `time.<building>` | production time (lower is faster) |
| `build.time` | construction time |
| `tower.damage`, `tower.range`, `tower.interval` (and `.<building>`) | towers |
| `enemy.hp`, `enemy.speed`, `enemy.damage` (and `.<enemy>`) | the horde |
| `wave.budget` | the size of every wave |
| `carrier.speed`, `carrier.capacity` | carriers and carts |
| `growth.interval`, `food.eat` | settlers |
| `grow.<resource>` | regrowth time |
| `blight.spread`, `sight`, `income`, `bounty`, `market.sell`, `market.buy` | as named |

## Stats (for achievements, the end screen and objectives)

`kills`, `kills.<enemy>`, `settlersLost`, `buildingsLost`, `ammoFired`, `ammoLeft`, `goldEarned`,
`goldSpent`, `goodsTraded`, `made.<good>`, `built`, `built.<building>`, `upgrades`, `planted`,
`eaten`, `delivered`, `daysSurvived`, `peakSettlers`, `victory`, `objectives`.

Objective types: `place_hall`, `build` (target, count), `have` (good, count), `survive` (days),
`upgrade`, `trade`, `kill` (optional enemy), `roads`, `settlers`, `event` (an interface event such
as `supply_view`).

## Tests and tools

```bash
./tools/test.sh            # 47 core tests: content, every map, every system, save/load, profile,
                           # a 2,000-enemy benchmark, the neon pack, and a bot that must win the maps
./tools/uitest.sh          # the real game driven with mouse and keys (xvfb on Linux)
./tools/screenshots.sh out # the bot plays; PNGs of each feature (add -- --pack=neon or --map=first_light)
```

The bot (`core/Bot.cs`) plays any map and any pack by reading components, not names: it fells
whatever makes the main building material, feeds the people, builds each tower's ammo chain,
and puts towers, depots, watchtowers and walls toward every awake nest.
