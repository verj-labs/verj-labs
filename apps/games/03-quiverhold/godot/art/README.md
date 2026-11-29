# Art slots

The art direction is not decided yet, so every model in the game is a **placeholder** made from
plain shapes in code (`game/Models.cs`). To replace one, put a model file here at its slot path;
the game uses it instead the next time it starts, with the file's own materials. No code changes.

- Formats: `.glb` / `.gltf` (recommended), `.tscn`, `.obj`, or a saved mesh (`.tres`, `.res`, `.mesh`).
  A scene contributes its **first mesh**, so merge each model into one mesh.
- Scale: 1 unit = 1 tile (about 2 m). Stand on y = 0, centred on the footprint.
- Facing: +X is "forward" for weapons, settlers, enemies, carried goods and projectiles (the game
  turns them about Y). Splash and piercing weapons (catapult, ballista) aim toward -Z.
- Many copies are drawn at once for settlers, enemies, goods, shots, trees and rocks: keep them light.

## Slots

Slots are named after the ids in the content pack (`godot/content/<pack>/*.json`), so a new
building or enemy gets a slot automatically.

| Slot | What | Placeholder chosen by |
|---|---|---|
| `buildings/<building id>` | every building (`buildings/archer_tower`, `buildings/fletcher`, ...) | its `model` archetype |
| `buildings/site_1`, `site_2`, `site_3` | construction site of that size | — |
| `weapons/<building id>` | the part of a tower that turns to aim | the tower's `shot`: arrow, arc, bolt, pour |
| `walls/<building id>` | one wall or gate tile (`walls/palisade`) | `model`: wall, stonewall, gate |
| `enemies/<enemy id>` | each enemy (`enemies/brute`) | its `model` |
| `goods/<good id>` | what a carrier has on its back (`goods/arrows`) | the good's `model` |
| `shots/<archetype>` | projectiles: `arrow`, `arc`, `bolt`, `pour` | — |
| `units/settler`, `units/cart` | carriers and stable carts | — |
| `nature/pine`, `broadleaf`, `stump`, `rock`, `iron`, `nest` | trees, rocks, ore and the nests | resource `model`: tree, rock, ore |

Placeholder archetypes for buildings: `hall`, `house`, `camp`, `quarry`, `mine`, `field`,
`workshop`, `forge`, `kiln`, `stockpile`, `depot`, `tower`, `platform`, `bastion`, `cauldron`,
`outpost`, `watchtower`, `forester`, `fishery`, `forager`, `tarpit`, `market`, `stable`; anything
else is a coloured box with a roof. Enemies: `husk`, `runner`, `brute`, `crow`, `wallbreaker`,
`heart`, `gnawer`, or a coloured blob. Colours come from each entry's `color`.

Colours of the ground come from each resource's `ground`; the HUD and lighting are in
`game/Hud.cs`, `game/Palette.cs` and `game/Main.cs`.
