# Art slots

The art direction is not decided yet, so every model in the game is a **placeholder** made from
plain shapes in code (`game/Models.cs`). To replace one, put a model file here at its slot path;
the game uses it instead the next time it starts, with the file's own materials. No code changes.

- Formats: `.glb` / `.gltf` (recommended), `.tscn`, `.obj`, or a saved mesh (`.tres`, `.res`, `.mesh`).
  A scene contributes its **first mesh**, so merge each model into one mesh.
- Scale: 1 unit = 1 tile (about 2 m). Stand on y = 0, centred on the footprint
  (buildings are 2x2 tiles unless noted).
- Facing: +X is "forward" for weapons, settlers, the Hollowed, carried goods and projectiles
  (the game turns them about Y). Catapult and ballista weapons aim toward -Z.
- Many copies are drawn at once for settlers, enemies, goods, shots, trees and rocks: keep them light.

| Slot | What |
|---|---|
| `buildings/town_hall` (3x3), `house`, `lumber_camp`, `quarry`, `mine`, `farm` (3x3), `fletcher`, `stonecutter`, `forge`, `stockpile`, `depot`, `archer_tower`, `catapult`, `ballista`, `outpost` | Buildings (catapult and ballista: the base only) |
| `buildings/site_1`, `site_2`, `site_3` | Construction site of that size |
| `weapons/archer`, `weapons/catapult`, `weapons/ballista` | The part of a defence that turns to aim |
| `walls/palisade`, `walls/stone_wall`, `walls/gate` | One wall tile (1x1) |
| `units/settler` | A carrier or builder |
| `goods/log`, `stone`, `ore`, `food`, `arrows`, `shot`, `bolts` | What a carrier has on its back (placed for a settler at the origin) |
| `enemies/husk`, `runner`, `brute`, `crow`, `wallbreaker`, `heart` | The Hollowed |
| `shots/arrow`, `shots/stone`, `shots/bolt` | Projectiles |
| `nature/pine`, `broadleaf`, `stump`, `rock`, `iron`, `nest` | Trees, rocks, ore and the Blight nests |

Colours of the ground, the HUD and the lighting are in `game/Palette.cs`, `game/Hud.cs` and
`game/Main.cs` (`BuildEnvironment`, `Light`).
