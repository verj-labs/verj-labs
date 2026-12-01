# Flintkeep: game design

> **0.2 changed progression a lot** (waves to 1,000, workshop, five upgrade tabs, perks,
> powers, game speed research, ring 1 as an X and ring 2 as a plus). The reasons and the
> current rules are in [`DECISIONS.md`](DECISIONS.md), which wins where this file disagrees.

**One line:** an endless fortress defense for phones. Hold a central Keep against goblin
raiders, build a castle around it ring by ring during the run, and research permanent upgrades
between runs so the next one goes further.

**Setting:** flintlock fantasy. Muskets, cannons and rifle nests alongside arcane spires, set
at night, with glowing shots and magic. We chose it because fantasy does
far better than sci-fi on the mobile top-grossing charts, and few mobile games use the
gunpowder-and-magic mix.

All numbers live in `godot/core/defs.gd` (runs) and `godot/core/research.gd` (research).
This document explains the intent; the code is the source of truth for values.

## Look and feel

Casual cartoon, built for a two-inch screen and a player who glances: every object reads from
its silhouette alone.

- **Sprites:** chunky shapes in a 3/4 top-down view, two or three flat colour bands per surface
  (light left, base, shadow right), a thick dark-brown outline around each silhouette, and a
  glossy white highlight in the same top-left spot on every object. Saturated colours: lavender
  stone, red, blue and green roofs, orange wood, cyan and violet crystals, green goblins.
- **Battlefield:** a sunny checkered meadow with grass tufts and flowers, a sandy courtyard that
  is strongest at the Keep and fades out past the outer wall, and trodden paths along each ring.
- **Walls:** each ring's wall is one continuous white-stone ring with outlined battlements.
  Hurt sections turn brown, and broken ones fall to rubble.
- **Slots:** stone foundations marked with a cross. They glow when you can afford a tower, and
  their outline pulses gold when you can build.
- **Gradients** fade from the source outward: the courtyard, a selected tower's range, and shot
  tracers (bright at the muzzle).
- **UI:** wood panels holding cream cards; glossy rounded buttons with a dark outline, a darker
  lip underneath and white outlined text; a blue sky behind the menus. Lilita One for titles,
  buttons and numbers; Fredoka (rounded) for everything else.
- **Sound:** soft pops, chimes and little bugle calls (not harsh chiptune), plus a bouncy
  music loop. Rapid-fire sounds are quieter and rate-limited so a big wave stays pleasant.

## Camera and depth

The battlefield is seen by a camera tilted about 50 degrees: the ground layer (grass,
courtyard, paths, range circles) is squashed vertically to 60%, while walls, pedestals,
towers, enemies and decorations are drawn upright and sorted back to front. Walls have
height with a lit face on the near side. It is still 2D (cheap on phones); the code is in
`game/battle_view.gd` (`proj()`) and `game/wall_drawer.gd`.

## Tower looks

Each weapon has three looks, one new detail per step: level 1 plain, level 5 adds a gold band
and a banner, level 10 adds a golden crown and a gem.

## Retention features

- **Continue:** a run is saved every wave and when the app closes; the menu offers to continue it.
- **Daily missions:** three goals a day picked from a pool (defeat enemies, shoot down flyers,
  reach a wave, build or upgrade towers, build walls, defeat a Juggernaut), sized to the
  player's best wave, each paying coins. The day is chosen by date, so the list is stable across
  restarts. The menu's Missions button turns green when one is ready to claim.
- **Offline earnings:** while the game is closed the garrison collects coins (6 + 2 x best
  wave x tier per hour, for up to 8 hours), shown on a "Welcome back" card.
- **Call the next wave early:** once a wave has finished arriving, the >> button starts the
  next one immediately and pays cash for the time skipped.

## The loop

1. **Defend (a run).** Tap DEFEND. Waves arrive every 24 seconds and never stop. Kills pay
   **cash** (spent only in this run) and a trickle of **coins** (kept forever). The run ends
   when the Keep falls, or when you retreat. Your score is the wave reached, with a best
   score per tier.
2. **Research (between runs).** Spend coins on permanent upgrades. Each takes real time in
   a lab (one to start, up to ten bought with gems) and keeps running while the game is closed.
3. **Repeat.** Research makes the next run start stronger and go further, which pays more
   coins. Reaching wave 100 unlocks the next tier: tougher enemies, more coins.

Two time scales keep players coming back. A run is a 5–15 minute session (idle games
average about 8 minutes). Research timers are a reason to check back in a few hours.

## Currencies

| | Cash | Coins |
|---|---|---|
| Earned | every kill, plus cash per wave | a few per kill and a few per wave (Economy upgrades raise both) |
| Spent on | towers, walls, Keep upgrades, economy upgrades | research |
| Lasts | this run only | forever |

Coins are not a fixed ratio of cash. Cash has to grow very fast to keep up with upgrade
prices, so tying coins to it would break the research economy. Coins have their own formula
with their own multipliers (Coin Bounty during a run, Coin Bonus in research, and the tier
multiplier).

## The fortress

```
              . . . ring 4: 12 slots (every 30°)
          . . ring 3: 8 slots (every 45°)
        . ring 2: 4 towers (plus: N, E, S, W)
      ring 1: 4 slots (N, E, S, W)
          [ KEEP ]
```

- **The Keep** sits in the centre. It always shoots (cyan arcane bolts) and has its own
  upgrades: damage, fire rate, range, health, regen and armour. If it falls, the run ends.
- **Rings 1–4** hold towers: 4 / 4 / 6 / 8, so 22 at most (ring 1 an X, ring 2 a plus). Ring 1 is open from the
  start; rings 2–4 are unlocked by research, in order. Slots grow with ring size, so a new
  player has 4 decisions and a veteran has 30. We used 4 rather than 2 for ring 1 because
  enemies come from every side.
- **Towers stand on the walls.** Every slot is a stone pedestal on its ring's wall line, and
  the wall **sections are the arcs between neighbouring towers** (ring 1: N-E, E-S, S-W, W-N).
  Tap an arc to buy that section; the Walls tab can also buy all missing sections at once.
  Finishing every section of a ring **fortifies** it: +50% wall HP and +15% damage for that
  ring's towers. Ground enemies stop at the first built, intact section in their path and hack
  at it; gaps let them through. Walls can be reinforced (more HP, fully healed) or repaired.
  Flyers ignore walls.
- The camera starts close and zooms out once you have three rings, so the castle always
  fills the screen.

## Weapons (built in slots with cash)

| Weapon | Hits | Role | Unlock |
|---|---|---|---|
| Musket Tower | ground + air | cheap, steady | free |
| Cannon Battery | ground | splash damage | research |
| Volley Gun | air | shreds flyers | research |
| Rifle Nest | ground + air | long range, armour-piercing, targets the biggest enemy | research |
| Arcane Spire | ground + air | magic damage (ignores armour), chains to 2 more enemies | research |

Each tower levels up with cash: +32% damage, +4% fire rate and a little range per level.
Selling refunds half of what you spent on it.

**Weapon research:** the first level unlocks a weapon, and each level after that makes its
towers **start one level higher** and makes their in-run upgrades 4% cheaper (up to 50%).

## Enemies (goblin raiders)

New kinds arrive on planned waves (ending in 5, never with a boss), one at a time, with a
banner; the source of truth is `Defs.ENEMY_ROSTER`.

| Enemy | Arrives | Notes |
|---|---|---|
| Raider | wave 1 | the basic footman |
| Juggernaut | every 10th wave | boss: huge health, armour and ward |
| Sprinter | wave 15 | very fast, fragile |
| Armoured brute | wave 25 | slow; armour blocks 35% of physical damage, so bring cannons or magic |
| War balloon | wave 35 | flyer; only some towers reach it |
| Sapper | wave 45 | carries a bomb: blows up against the first wall (or the Keep) and pays nothing |
| Wyvern | tier 2, wave 5 | fast flyer; warded: blocks 50% of magic |
| Shaman | tier 3, wave 5 | heals raiders within reach by 4% of their health a second |
| Goblin Warlord | wave 50 (champion) | war banner: raiders near him 30% faster and tougher |
| Ogre Chieftain | wave 100 (champion) | heavily armoured; three times the damage against walls |
| Siege Golem | wave 150 (champion) | six times the damage against walls |
| Wyvern Matriarch | wave 200 (champion) | flies over every wall; warded against magic |
| Blood Oracle | wave 250 (champion) | heals every raider around her, fast |
| Storm Khan | wave 300 (champion) | as fast as a sprinter, much harder to stop |
| Demolisher | wave 350 (champion) | eight times the damage against walls |
| Dragon | wave 400 (champion) | flies and breathes fire at the Keep from beyond its reach |

Champions are the boss of their wave, then take turns as the boss of every 50th wave. They are
drawn 2.2x bigger than other raiders, with a crown; new ones reuse another enemy's art, tinted.
Surviving a champion's wave for the first time pays 25 gems. (Heroes were removed in 0.7.)

## Cards

Every 25 waves the player picks one of three cards (picked at random after 20 s). Rarity:
Flint (common), Steel, Gilded, Starforged (rare); later waves and champion waves roll rarer.
Surges last a few waves (×10 damage for 5 waves ...), boons the rest of the run (lifesteal,
wall mending, crit chance, multishot past its cap ...), and fortress cards change the castle
(Outposts outside the walls, the next ring opened, two free levels for every tower). Cards that
would do nothing are never offered; cards are the only way past an upgrade's cap.

Enemy strength follows one smooth curve (`Upgrades.enemy_scale`). Each tier is the same curve
raised: enemy health ×2.2 per tier (damage by its square root) and coins +75%.

## Damage types

Physical damage (muskets, cannons, rifles, the Keep) is reduced by **armour**; rifles pierce
60% of it. Magic damage (arcane) ignores armour but is reduced by **ward**. Mixing weapons
beats stacking one.

## Workshop and research (coins)

- **Workshop** (researched in a lab, expensive, compounding): Keep damage, health, regeneration,
  fire rate, critical damage, tower damage, cash bonus, starting cash, masonry. No instant buys.
- **Labs** (timed): game speed (1.5x-10x in 0.5 steps; late steps take days), Siege lore (slower
  enemy growth), coin bonus, Quartermaster, Lab speed, Lab discount, Mortar lore (walls start
  mending faster), the five weapons, four powers, rings 2-4. Gems finish research early.

## Balance targets (checked by `tests/test_balance.gd`; how to measure: `BALANCE.md`)

- A brand-new player falls within a few minutes (the simulated player reaches wave ~30).
- Workshop and research multiply how far runs go; strong setups reach the hundreds, and wave
  1,000 is the long-term goal.
- Higher tiers end sooner for the same upgrades.

## Not built yet (next steps)

- Several weapon mounts per tower (for example a cannon plus a rifle on one stone bastion).
- Ranged enemies that shoot towers, and towers that can be damaged.
- Offline earnings, cards or perks, cosmetics (tower skins), achievements.
- Gems (premium currency), ads or IAP, leaderboards.
- Store screenshots and adaptive Android icon layers.
