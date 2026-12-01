# Flintkeep: decisions log

Product and design decisions, newest first, with the reasons. The code is the source of truth for
numbers (`godot/core/upgrades.gd`, `defs.gd`, `workshop.gd`, `research.gd`, `cards.gd`, `powers.gd`).

## 0.7: cards, eight champions, research-only workshop, edge to edge

From the 2026-12-01 playtest feedback; the full checklist is `PLAN_0.7.md`.

### Cards replace perks and heroes

- **Perks were dull** (+10% this, ×1.3 that) and could be pointless (multishot offered at its
  cap). **Cards** come every 25 waves with a rarity (Flint 60, Steel 28, Gilded 10, Starforged
  2.5 weight; rarer later and on champion waves) and three kinds: surges (huge, for a few
  *waves*, so game speed doesn't shorten them), boons (the rest of the run) and fortress cards
  (Outposts, an extra ring for the run, free tower levels, free walls).
- **Cards are the only way past a cap.** Upgrades keep their caps (multishot, bounce and
  pushback 80%); cards go to 95%. Crit chance is no longer an upgrade at all: every shot has 5%
  and only cards add more (critical *damage* is still an upgrade, and the workshop's crit item
  became Critical damage, levels kept).
- `Cards.can_offer` drops cards that would do nothing; unique cards come once.
- **Heroes removed**: the playtester wanted enemy variety, not allies. Old saves drop the hero.

### Champions from wave 50

- Eight champions, one every 50 waves from 50 to 400 (Warlord, Ogre Chieftain, Siege Golem,
  Wyvern Matriarch, Blood Oracle, Storm Khan, Demolisher, Dragon), then they take turns on every
  50th wave. Before, the first came at 250, which most players never saw.
- New ones reuse an enemy's art with a tint (`"art"`, `"tint"` in `Defs.ENEMIES`); all are drawn
  2.2x bigger (capped so the Dragon fits). First survival of each pays 25 gems.

### Economy

- **No instant workshop buys** and no finishing with coins: coins alone made gems pointless.
  Everything is researched; gems finish early. Labs: 1 to start, up to 10 (100 to 3,000 gems).
  New research: Lab speed (-3%/level, to -60%), Lab discount (-2.5%/level, to -50%), Mortar lore
  (runs start with Wall regeneration 2 levels up per level).
- **Game speed** in 0.5x steps to 10x (18 levels). Times grow ×3.73 a level: 1.5x takes 10
  minutes, 4x about five days, later levels a week each (capped). It is the long gem sink.
- **Coins were inflated** (a mid run made ~125K; with tiers and coin upgrades, millions):
  per-kill coins about 20% lower and growing +0.8% a wave (was 2%), tier coin bonus +50% a tier
  (was 75%), Coin bounty and Coins per wave now add and are capped (they compounded with no cap),
  Coin bonus research capped at +250%. A mid run now makes ~20-40K. Cash and enemy health are
  unchanged: flattening their exponential curves changes difficulty and needs its own pass.
- **Multishot targets** is its own upgrade (+1 to +11, steep prices; cards up to +14). Before,
  targets rose silently with multishot levels (max 4).

### Walls

- Wall regeneration: 0.1% steps to 10%/s (99 levels); prices climb ×exp(6·(level/99)³) at the top.
  Cards add up to 5% more (15% hard cap).
- Broken sections regrow while raiders stand in the gap (half speed) but only stand again once
  it is clear: walls never close on raiders, and walls with regeneration stay breakable.
- Auto-buy Walls also buys +HP (the cheapest of +HP and add-ons, after missing sections).

### Runs can be continued

- The run is saved (`Battle.to_dict`) every wave and when the app goes to the background; the
  menu offers Continue. Coins are banked before every save, so a continued run never pays twice.

## 0.6: champions, heroes, later tiers, a balancing guide

### Something new ahead in long runs

- **Champions** arrive as the boss of waves **250, 500 and 750** (in every tier), after the last
  regular raider (wave 45), so long runs still have new threats ahead:
  - **Goblin Warlord** (250): his war banner makes raiders within reach 30% faster and 30% tougher.
  - **Siege Golem** (500): huge and armoured; six times the damage against walls.
  - **Dragon** (750): flies, and breathes fire at the Keep from just beyond its starting reach,
    so range upgrades and outer towers matter.
  - After arriving they come back as the boss of **every 50th wave**, taking turns.
  - Health 450 / 1,100 / 750 (2-5x a Juggernaut). At 700 / 1,600 / 1,100 they ended mid-game
    runs a champion earlier (wave 401 instead of 451); the aura strength mattered little.
- **Heroes** are the reward for beating a champion's wave for the first time (any tier). One
  hero stands by the Keep each run (picked on the menu). Each has a small passive (at most
  ~10%) and an ability with a cooldown that is cast like a power or set to auto:
  - **Captain** (beat 250): towers +10% damage; *Rally*: towers fire 60% faster for 10 s.
  - **Engineer** (beat 500): walls mend 1%/s faster; *Rebuild*: every wall back to full.
  - **Archmage** (beat 750): Keep shots arc to a second raider (50%); *Meteor*: 30x Keep damage
    to the toughest raider, and some to those around it.
- **Why both:** champions give long runs a challenge to look forward to, heroes a reward.
  Locked heroes say which champion to beat, and the bestiary lists champions as silhouettes.

### Tiers unlock at wave 100 (was 25)

- A fresh profile reaches ~30, so 25 unlocked tier 2 on the first or second run. Wave 100
  takes some research (about 5 workshop levels). Players who already unlocked a tier keep it.

### Balancing guide and tools

- `docs/BALANCE.md`: what balanced means here, the targets, how to run the tools, the rules
  that keep runs finite (each learned from a bug), a checklist for new content, and how to
  find out why a run never ends.
- Tools: `tools/balance.gd` (profiles x seeds, time-limited so runaways show as `N+`, with
  `tier=` and `hero=`), `tools/ladder.gd` (waves per workshop level), `tools/sweep.py`
  (variants side by side in temporary copies of the project).

### Balance (simulated player)

- Fresh 28-32, light 32-42, mid ~450 (runs end just after a returning champion), late reaches
  the cap. With the Captain mid runs go a little further; tier 2 mid runs reach ~400.
- The workshop ladder now climbs in 50-wave steps past wave 250, one per returning champion.

## 0.5: day and night, a bestiary, planned enemy arrivals

### Day and night (visual only)

- **A loop of sunrise, day, sunset and night.** Modes: **Auto** (a full loop every 5 minutes of
  real time, so 3x game speed does not spin it), **My clock** (follows the phone's time; a free
  dark mode for night players) or a fixed **Sunrise, Day, Sunset or Night**. Picked from a
  sun/moon button in the battlefield's corner or in Settings, and saved.
- **It never changes the rules.** Players can pick a fixed time, so a harder night would only
  make everyone pick Day.
- **How it is drawn, and why it is cheap:** the ground and everything standing are tinted with
  one colour each (no extra drawing). Effects stay untinted, so shots light up the night. Dawn
  and dusk add a golden light from the sun's side and a coloured edge haze. Night adds a lamplit
  pool round the Keep, lit windows, tower lanterns, brighter glows and fireflies, all with the
  existing additive glow sprites. The Keep and towers cast soft shadows that swing with the sun.
  The benchmark shows no measurable cost (night ~25 ms a frame, the same as day, on the
  software renderer).
- **Not 3D:** 3D would mean new models for everything, a heavier renderer and worse battery
  life for real light and shadow; tint plus glow gets most of the mood in 2D.

### Enemies

- **Planned arrivals:** a new kind arrives only on a wave ending in 5 (never with a boss on the
  10s), one at a time, with a banner: Sprinters at 15, Armoured brutes at 25, War balloons at
  35, Sappers at 45, so all of tier 1 has arrived by wave 45. Wyverns raid from tier 2 and
  Shamans from tier 3 (from wave 5). One roster (`Defs.ENEMY_ROSTER`) drives the waves, the
  banner and the bestiary.
- **Speeds:** raiders were too slow. Raiders now move at 16 (was 11), Sprinters (the renamed
  runners) at 32 (was 19), heavies at 9-12 and the Juggernaut at 6.
- **Bestiary** ("Enemies" on the menu): each raider you have met, with what it does and its
  wave-1 health, speed, damage, armour, ward, flying, healing and bounty. Unmet ones are dark
  silhouettes that say when they arrive. Older saves are credited from their best waves.

### Walls

- **Walls mend themselves; there is no paid repair any more.** Every built section regenerates
  from the start at **0.1% of its health a second**; the Wall regeneration upgrade raises that
  to 3%. The Fix button (and the once-per-wave repair rule it needed) is gone; the Walls tab is
  build, +HP and add-ons.
- **Broken sections regrow too**, as rubble that raiders walk through, and **not while a raider
  stands on them**. They stand again (and block) at **50%** of their health
  (`Defs.WALL_REBUILD_SHARE`). Blocking from the first sliver of health would let raiders hack
  at a sliver for ever, so walls with regeneration could never be broken through.
- Sections mending themselves do not count towards the "build or reinforce walls" mission.

### iPhone safe areas

- The battle screen is edge to edge: the wood top bar runs up under the status bar and the
  wood panel down to the bottom edge; only their contents keep clear of the notch and home
  bar. (The green strips above and below were the grass background showing through.)

### Balance (simulated player, 4 seeds)

- Fresh 31-32 waves, light ~40, mid ~480-510, late reaches the 1,000 cap. Workshop levels:
  5 ~295, 10 ~325, 20 ~380, 30 ~430. The jump between 3 and 5 levels is still there.

## 0.4: performance, tower add-ons, a Towers tab

### Performance (late runs slowed to a crawl on an iPhone 15 Pro, even at 1x)

- **Measured first.** `tools/bench.gd` builds a wave-60 battle (three full rings of upgraded
  towers, 70 raiders) and times the simulation and the drawing separately. Drawing took ~37 ms
  a frame; the simulation 0.5 ms. So the fix was drawing, not game rules.
- **Nothing redraws every frame unless it moves.** Everything standing (wall pieces, towers, the
  Keep, bushes) is its own node under a y-sorted layer, so the engine sorts it, and it redraws
  only when it changes. Enemies are pooled sprites that only move. The ground redraws when the
  fortress or a selection changes.
- **Wall pieces are one mesh each.** A piece used to be dozens of polygons, outlines, battlement
  rectangles and spikes; three rings were ~6,500 draw commands a frame. Now ~200.
- **A bug that logged errors every frame:** the wall face polygon folded over itself where a
  ring runs up the screen, so Godot logged "triangulation failed" (and skipped the face) a
  couple of times a frame. Faces are now drawn as quads.
- **Effects are capped** (90 tracers, 24 floating numbers, 300 sparks; the oldest go first) and
  drawn as one mesh.
- **60 fps cap.** 120 Hz iPhones were drawing everything twice as often.
- **Result** on the benchmark (software renderer): 46.9 ms -> about 24 ms a frame. A phone's
  GPU does the remaining fill work much faster than the software renderer.

### Towers

- **Add-ons:** towers no longer get the Keep's critical hits, bounce and pushback for free. Each
  tower can buy **Critical hits, Multishot, Bounce and Pushback**; a tower with an add-on uses the
  Keep's values from the Attack tab. Price: the build price x 4 (crit), 8 (multishot, bounce)
  or 5 (pushback), x1.35 for every tower that already has that add-on.
- **Towers tab** (sixth tab): upgrade every tower one level, give an add-on to every tower (as
  many as cash allows, cheapest first), set targeting for all, and auto-buy.
- **Smaller outer rings:** ring 3 holds **6** towers (was 8) and ring 4 holds **8** (was 12).

### Walls

- **Wall add-ons, ring by ring:** walls no longer get the Keep's thorns for free. Each ring buys
  **Thorns** (needs Thorns unlocked in Defense) and **Absolute defense** separately, on the
  Walls tab; they then use the Keep's values. Price: the ring's +HP base price x 6 (thorns) or
  5 (absolute), x1.35 for every ring that already has it. Only rings with Thorns grow spikes.
- Walls tab auto-buy also buys wall add-ons once the sections are built and repaired.

### Balance after the change (simulated player, 3-4 seeds)

- Fresh profile waves 22-33; a light profile ~40; a mid profile ~490-550. Workshop levels add
  waves steadily past the first few (5 levels ~310, 10 ~320, 20 ~390, 30 ~450).



### Research and the workshop

- **Upgrades can be opened during a battle** (the **Lab** button on the battle bar). The battle
  keeps running behind it, and anything finished applies **immediately**: the battle reads the
  profile's research and workshop levels live, and a ring researched mid-run opens at once.
- **Workshop items can be bought or researched.** "Buy" is instant at full price. "Lab" costs
  **40%** of the price and takes lab time (90 s × 1.25 per level, capped at 12 h).
  - A workshop research can be **finished early with coins**: the rest of the difference to the
    full price, shrinking as the timer runs down.
  - **Any** research can be finished early with **gems**: one gem per 10 minutes left.

### Gems (premium currency, earned in play for now)

- **You start with one lab.** Slots 2, 3 and 4 cost **150, 500 and 1,500 gems**. Saves from
  before this change keep the two labs they had.
- **Earned (rarely):**
  - 2–3 gems per daily mission;
  - first-time milestones in each tier (wave 50, 100, 250, 500 and 1,000 pay 10, 20, 40, 80
    and 150);
  - a 15% chance from each Juggernaut.
- **Spent on:** lab slots, instant finishes, and re-rolling a perk choice (10 gems).
- **Later:** in-app purchases and ads are deliberately not built yet.

### Thorns

- **The first Thorns level is an expensive unlock** ($400; later levels are cheap).
- **It works on walls as well as the Keep:** anything hacking at a wall takes a share of the
  damage it deals.
- **It is visible:** walls grow iron spikes along their outer face, a ring of spikes appears
  around the Keep's foot, and red sparks fly when thorns bite.

### Look

- **Range rings are a solid line** with a subtle gradient: clear in the middle, a faint white
  haze growing towards a whitish edge. The Keep's ring is always shown.
- **The Keep throws yellow-orange firebolts** (hot core, orange trail), and its crystal is now an
  ember to match.
- **Towers sit flush on the walls:** walls are as tall as the tower pedestals (they were 2.5
  units lower, which made towers look perched above them).

### Music

- **Three tracks instead of one 34-second loop:** a calm menu theme (76 bpm), a battle theme
  with an A and a B section (112 bpm, about a minute), and a driving boss theme (132 bpm).
- **Adaptive:** a drum layer fades in as the run goes on and when the Keep is hurt, and the boss
  theme crossfades in while a Juggernaut is on the field.
- **Richer sound:** plucked-string lute arpeggios (Karplus-Strong), a detuned lead spread left
  and right, soft strings, bass, shaker, and a small reverb. The loops are seamless.
- **Still generated in code** by `tools/make_audio.py`, so it is free to change.
- **Size:** stereo WAVs in the repo, compressed (QOA) when imported, about 1.2 MB a track in
  the game.

### Balance

Simulated runs showed that, with the same research, one run would die at wave 12 and the next
would never end. Three causes were found and fixed:

- **Regeneration compounded on top of health.** It is a share of max health, but its upgrade
  multiplied itself every level (×1.1), so late runs healed thousands of times their health a
  second. Now each level adds 0.05% (up to 4%/s), and everything together is capped at 8%/s.
- **The run could keep up with the enemies.** The player fell behind by only ~0.7% a wave, so a
  good start lasted 900 waves and doubling your power was worth ~100 waves. Now:
  - enemies grow ~3.6% a wave late (`SCALE_C` 0.02 → 0.035), with a gentler start
    (`SCALE_A` 1.5 → 1.0, `SCALE_B` 10 → 20);
  - cash per kill grows with enemy strength to the power 0.45 (was 0.7);
  - Cash bounty and Cash per wave pay ×1.02 / ×1.025 a level (were ×1.03 / ×1.04) and cost
    ×1.16 (was ×1.15). Income upgrades that pay for themselves were the hidden runaway.
  - waves grow by 0.7 enemies a wave (was 1.2), so the first waves are less of a wall;
  - wyverns arrive at wave 15 (was 12) and are weaker (3 dps, was 5; slower), since they fly
    over walls and were ending most first runs.
- **Results** (simulated player, 4 seeds): fresh profile waves 32–36. Past the first few
  workshop levels each level adds a steady ~4 waves (10 levels ≈ 300, 20 ≈ 370), and runs with
  the same setup end within ±20 waves of each other. Nothing reaches wave 1,000 for ever.
- **Still to tune with real play:** a hump right after the start (3 workshop levels already
  reach ~280). The capped upgrades (crit, armour, multishot, bounce) add up to about ×100 once a
  run can afford them, which carries it a long way.
- **Each wall ring can be repaired once per wave.** Late in a run repairs had become cheap next
  to the cash income, so walls never fell: one simulated run reached wave 830 with 1,200
  raiders piled outside an untouched Keep. Now a heavy wave can break a wall, and
  reinforcing (+HP) and wall regeneration matter more.

## 0.2: progression rework (for a long, idle-friendly run)

### The goal: a run you can leave running

- **Waves go to 1,000** (`Defs.MAX_WAVE`). After wave 1,000 the last wave repeats until the
  Keep falls or the player retreats. (10,000 was considered and dropped as too long.)
- **The game should play itself:** players put the phone down while the towers keep fighting
  and levelling. That drove auto-buy, auto-cast powers and the perk timer below.
- **Game speed is researched:** 1x at the start; the labs' *Game speed* research unlocks 2x,
  3x, 4x and 5x, one level each.

### Why the old balance hit a wall around wave 10-20

- Enemy health grew 11.5% a wave, while cash income allowed only about 9% a wave of player
  growth. Every run fell behind by about 7-8% a wave, whatever you did.
- Research added flat percentages to that losing curve (+15% damage was worth about 1 wave).
- Research that raised a tower's starting level also raised its upgrade prices (upgrades were
  priced by level), so it often made runs harder.

### The new curve

- **Enemy strength is one smooth curve**, `Upgrades.enemy_scale(wave)`: steep for the first
  waves, then a steady ~2% a wave. Health uses it directly, enemy damage `^0.97`, and cash
  per kill `^0.7`.
- **Tiers are the same curve, raised:** tier N multiplies every enemy's health by 2.2^(N-1)
  (damage by its square root), so the shape stays the same and only sits higher. Tier N also
  pays more coins.
- **The rule that keeps runs finite:** every in-run upgrade gets pricier faster than it gets
  stronger (tested in `test_prices_grow_faster_than_effects`), and income upgrades much faster.
  So a run's power grows a little slower than the enemies and every run eventually ends.
  How far it gets is decided by what you bring in.
- **What you bring in multiplies:** workshop levels compound (×1.08 per level), and research
  unlocks weapons, powers, rings, speed and *Siege lore*, which slows enemy growth itself.
  Multipliers matter more the later the wave, because the curve flattens there.
- **Tower upgrade prices count only levels bought in the run**, so starting higher from
  research is never a penalty.
- **Bugs found while tuning:** stats that scaled with *enemy* health made the Keep immortal,
  so they were changed:
  - **Thorns** now hand back a share of the damage taken (not a share of the attacker's
    health).
  - **Lifesteal** heals only from the Keep's own shots, counting only damage that lands.
  - **Pushback** works at most once every 2 seconds per enemy.
  - **Wall regeneration** is capped at 3% a second.
  - **Cash-per-wave** used to grow exactly as fast as its price, which made cash explode
    (10^16 by wave 300).

### Currencies

- **Coins every wave:** a few (2 at the start), raised by the Economy tab's new *Coins per
  wave* upgrade. They replace the old "wave number × coins" payout, which grew too fast.
  Coins per kill and offline earnings remain.

### Workshop and labs (the "Upgrades" screen)

- **Workshop (new):** instant permanent stat upgrades for coins. They are deliberately
  expensive (150-300 coins to start, +16-20% a level) and compound: Keep damage, health,
  regeneration, fire rate, critical chance, tower damage, cash bonus, starting cash and masonry.
  The stat research from 0.1 moved here, and old saves keep their levels.
- **Labs (timed):** game speed, Siege lore, coin bonus, Quartermaster, weapons, powers and
  rings.

### Battle panel: five tabs, two-column cards

| Tab | Upgrades |
|---|---|
| Attack | damage, fire rate, range, critical chance, critical damage, multishot, bounce (max 80%), pushback chance (max 80%), pushback distance |
| Defense | health, regeneration, armour, absolute defense, thorns, lifesteal (max 5%) |
| Walls | per-ring build all / repair / +HP, wall regeneration |
| Economy | cash bounty, coin bounty, cash per wave, coins per wave, interest |
| Powers | Arrow Rain, Freeze, Thunderstorm, Golden Hour: cast, or switch each to auto |

- Every upgrade tab has an **Auto-buy** switch: it buys the cheapest affordable upgrade in that
  tab every half second. On the Walls tab it builds missing sections and repairs.
- Critical hits, multishot, bounce and pushback apply to every shot (Keep and towers).

### Perks

- **Every 50 waves** (`Defs.PERK_EVERY`) the player picks one of three perks for the rest of the
  run. If nobody chooses within 20 seconds, one is **picked at random** and the game carries on.
  (Every 10 waves was too often; every 100 was too rare for 1,000 waves.)

### Fortress layout

- **Rings 1 and 2 have four towers each.** Ring 1 is an **X** (diagonals), so no tower hides
  behind the Keep; ring 2 is a **plus** (N, E, S, W). Rings 3 and 4 have 8 and 12.

### Feedback and quality of life

- The **Keep's range is always shown** (soft fill, dashed edge).
- **Critical-hit numbers**, a **boss health bar**, a "**New enemy**" warning the first time each
  type arrives, and **screen shake** on blasts, boss kills and powers.
- **Targeting per tower:** First, Strongest, Closest or Flyers.
- **Run report:** share of damage by source and what broke the Keep.
- **Bigger tap targets** for towers and wall arcs, and a short vibration on taps and purchases.

### Still to do

- Finer balance: the simulated player shows the curve has a "cliff". Runs that survive the
  first ~25 waves tend to go far. A longer tuning pass with real play data should smooth it, so
  that each workshop and lab level adds a predictable number of waves.
- Store assets, release signing, monetisation (gems, optional ads).

## 0.1

- Endless fortress defense with the Keep, four rings, buyable wall sections between towers,
  research labs, daily missions, offline coins, tilted pseudo-3D view, casual-cartoon art.
  See `GAME_DESIGN.md`.
