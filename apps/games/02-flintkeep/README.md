# Flintkeep

An endless fortress defense for Android and iOS, made in Godot 4.7. Hold the Keep against
goblin raiders, build a castle around it ring by ring, and research permanent upgrades between
runs. Bright casual-cartoon look: glossy, outlined vector art (SVG), Lilita One and Fredoka
fonts, wood panels with cream cards and chunky glossy buttons.

Design: [`docs/GAME_DESIGN.md`](docs/GAME_DESIGN.md). Balancing (read before changing numbers): [`docs/BALANCE.md`](docs/BALANCE.md).

![Menu, battle and research](docs/screenshots/overview.png)

## Status

- [x] Endless runs: waves every 24 s, a boss every 10th wave, tiers unlocked at wave 100
- [x] The Keep plus 4 rings of towers (4 / 4 / 6 / 8; ring 1 an X, ring 2 a plus) on their walls; wall sections
      between towers are bought one at a time, and a finished ring is fortified
- [x] A tilted "3D" camera: the ground squashes into ellipses, everything else stands upright
- [x] 5 weapons (musket, cannon, volley gun, rifle nest, arcane spire), armour and ward
- [x] 11 enemies (raider, sprinter, brute, sapper, shaman, war balloon, wyvern, juggernaut and three
      champions), with
      walking animations; towers look grander at levels 5 and 10
- [x] Cash upgrades during a run: Keep, walls, economy (bounty, coin bounty, interest)
- [x] Coins and research with 2 timed labs that keep running while the game is closed
- [x] Saving, best wave per tier, coins banked every wave
- [x] Screens: menu, battle (HUD, field, upgrade panel, slot sheet, pause, summary), research
- [x] Cartoon vector art for the Keep, 5 towers, build foundations, 6 enemies and icons;
      continuous ring walls; a sunny checkered meadow; gradients that fade from the source outward
- [x] Sound effects and a music loop (synthesised), with Music and Sound switches in Settings
- [x] First-run tutorial with a pointer to the first foundation (removed in 0.7)
- [x] Daily missions: three goals a day that pay coins
- [x] Offline earnings (up to 8 hours) and calling the next wave early for bonus cash
- [x] 0.2: waves to 1,000; five upgrade tabs in two columns with auto-buy (crits, multishot,
      bounce, pushback, thorns, lifesteal ...); coin workshop; researched game speed; four
      powers; perks every 50 waves (auto-picked after 20 s); targeting modes; run report.
      Decisions and reasons: [`docs/DECISIONS.md`](docs/DECISIONS.md)
- [x] 0.3: research during battles (applies at once); workshop items bought or researched,
      finished early with coins or gems; gems (missions, milestones, boss drops) for lab slots
      (start with one), instant finishes and perk re-rolls; thorns on walls with spikes;
      solid gradient range rings; Keep firebolts; three adaptive music tracks
- [x] 0.4: smooth late runs (only what changes is redrawn; one mesh per wall piece; capped effects;
      60 fps cap); tower add-ons (crit, multishot, bounce, pushback); a Towers tab to upgrade
      or kit out every tower at once; wall add-ons (thorns, absolute defense) per ring
- [x] 0.5: day and night (auto loop, your clock, or a fixed time) with lamplight, fireflies
      and moving shadows; a bestiary; new enemies on planned waves (15, 25, 35, 45; tier 2 and 3
      exclusives); faster raiders and sprinters; edge-to-edge battle screen on notched phones
- [x] 0.6: champions at waves 250, 500 and 750 (Warlord, Siege Golem, Dragon); heroes unlocked by
      beating them (Captain, Engineer, Archmage); tiers unlock at wave 100; balancing guide
- [x] 0.7: edge-to-edge battle screen with a floating top bar and a bottom dock (health and wave
      with the wave's threat right above six icon tabs; tap the open tab to fold the panel away);
      cards every 25 waves (Flint, Steel, Gilded, Starforged; surges, boons and fortress cards that
      break upgrade caps) instead of perks; heroes removed; eight champions from wave 50, drawn
      2.2x bigger; Multishot targets upgrade; crit chance from cards only; walls mend up to 10%/s
      and regrow under raiders without closing on them, Auto-buy Walls raises wall HP; research-only
      workshop, up to 10 labs, Lab speed and Lab discount, game speed in 0.5 steps to 10x; fewer
      coins; continue the last run; drag and pinch the battlefield; kill pops, lightning, rising
      walls and towers, dust trails, per-tower shot trails; a sunset menu that changes per tier.
      Plan and checklist: [`docs/PLAN_0.7.md`](docs/PLAN_0.7.md)
- [x] Settings: music, sound effects, time of day, reset progress
- [x] Tests (rules, research, saves, missions, number formatting) and a balance check that plays whole runs
- [ ] Store screenshots, adaptive Android icon layers
- [ ] More content (see "Not built yet" in the design doc)

## Run it

Install Godot 4.7 (`brew install --cask godot`), then open `godot/project.godot` in the editor
and press F5, or run it from a terminal:

```bash
godot --path godot
```

On desktop the mouse acts as a finger. Tap a stone plate around the Keep to build there, and
tap a built tower to upgrade or sell it.

## Test it

```bash
./test.sh            # everything (about 15 s; the balance tests play whole runs)
./test.sh battle     # only tests whose file or name contains "battle"
```

The script finds Godot at `/Applications/Godot.app` or on your `PATH`, or you can set `GODOT_BIN`.

Developer tools (run from `godot/`):

```bash
godot --headless --path . -s ../tools/balance.gd     # waves and coins per research setup (see docs/BALANCE.md)
godot --headless --path . -s ../tools/ladder.gd      # waves per workshop level
python3 ../tools/sweep.py --variant "" --variant "upgrades.SCALE_C=0.04" -- mid   # try changes side by side
godot --path . -s ../tools/flow_check.gd             # clicks through menu > battle > continue > summary > research
godot --path . --resolution 540x1170 -s ../tools/screenshot.gd -- battle /tmp/b.png wait=20 auto=1 speed=3 research=late
godot --path . --resolution 540x1170 -s ../tools/bench.gd       # frame time in a crowded wave-60 battle
```

## Phone builds

The export presets for Android and iOS are in `godot/export_presets.cfg` (bundle id
`com.verjlabs.flintkeep`). You need the Godot export templates. For Android you also need the
Android SDK and JDK 17; for iOS you need a Mac with Xcode.

```bash
cd godot
godot --headless --export-debug "Android" builds/android/Flintkeep.apk
godot --headless --export-debug "iOS" builds/ios/Flintkeep.ipa    # writes an Xcode project
```

## Art and fonts

- Sprites are SVG files in `godot/assets/art/`, written by `python3 tools/make_art.py` in a
  casual-cartoon style: cel-shaded colour bands, a thick dark outline around each silhouette, and
  a glossy highlight in the top-left. Edit
  the script and re-run it, or replace a file by hand: keep its canvas size and the point it
  stands on (`FOOT` in `godot/ui/art.gd`, which also sets how wide each sprite is on the
  battlefield). The game rasterises them at 3x with mipmaps, so they stay sharp at any zoom.
- Walls, the ground, glows and effects are drawn in code (`game/wall_drawer.gd`,
  `game/battle_view.gd`, `game/field_fx.gd`).
- Fonts are in `godot/assets/fonts/`: Lilita One for titles, buttons and numbers, Fredoka for
  everything else. Both are under the SIL Open Font License, and the licence files are next to them.
- Sounds and the music (menu, battle + drum layer, boss) are synthesised by
  `python3 tools/make_audio.py` into `godot/assets/audio/`
  (standard library only, nothing downloaded). The `Sound` autoload plays them; call `Sfx.play("coin")`.

## Layout

```
docs/GAME_DESIGN.md  what the game is and why; numbers live in code
godot/core/          rules: no nodes or drawing (Battle, research, profile, waves, AutoPlayer)
godot/game/          the battlefield view: ground, walls, sprites, shots, glow, particles
godot/ui/            screens, panels, fonts, the art loader, the Profile autoload
godot/assets/        SVG art, fonts, sounds
godot/tests/         tests (run by tools/run_tests.gd)
tools/               art and audio generators, test runner, balance report/ladder/sweep, benchmark, flow check, screenshots
```

Ground rules:

1. `core/` never touches nodes, scenes or timers. `Battle.step(dt)` advances the game, and the
   view only reads the state and the events it emits. The same code runs the game, the tests
   and the balance simulation.
2. Tuning numbers go in `core/defs.gd` or `core/research.gd`, not in UI code.
3. After changing balance, follow `docs/BALANCE.md`: run `./test.sh`, `tools/balance.gd` and `tools/ladder.gd`.
