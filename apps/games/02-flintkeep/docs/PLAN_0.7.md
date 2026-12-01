# Flintkeep 0.7 plan

The feedback pass from 2026-12-01: UI, cards, champions, economy, walls, animations and UX.
Each item says what changes and where. Balance numbers are checked with `tools/balance.gd`
and `./test.sh` before they are final.

## UI

- [x] **Edge to edge on phones.** The battlefield fills the whole screen. The cash/coins/speed/
      lab/pause row floats over the top of the field just below the Dynamic Island; the
      bottom dock (health + wave bars, tabs, panel) runs to the bottom edge, with only the
      home-bar inset inside it. No empty wood bands. (`ui/battle_screen.gd`)
- [x] **Tab icons** instead of words: sword, shield, wall, tower, coins, lightning, drawn in
      code (`ui/icons.gd`), so they stay crisp and need no import step.
- [x] **Collapsible panel.** Tapping the open tab slides the panel down; the bars and tabs stay.
      Tapping any tab opens it again.
- [x] **Health and wave bars sit right above the tabs** and move with the panel.
- [x] **Wave threat beside the wave bar:** enemy health and damage per second of a raider on
      this wave, so you can see what to upgrade.
- [x] **Buttons keep inside their outline.** The lip is drawn inside the button's rect
      (`ui/lip_box.gd`), no shadow spills past the ink border.
- [x] **Pause icon** drawn as two rounded bars, not the text "II".
- [x] **Day/night dial:** a small animated track with the sun/moon moving along it; tapping
      it opens the time-of-day picker.
- [x] **Fixed layouts:** the tier picker's info line always has two lines' room, so Defend
      never jumps (`ui/menu_screen.gd`).

## Cards (replacing perks)

- [x] `core/cards.gd`: cards with a rarity (Flint, Steel, Gilded, Starforged), offered every
      25 waves and after each champion. Three kinds:
  - **Surges** (temporary, counted in waves so game speed doesn't matter): 10x Keep damage
    for 5 waves, double fire rate, frozen field, double cash ...
  - **Boons** (the rest of the run): lifesteal, wall mending, crit beyond the cap, multishot
    beyond the cap, extra multishot targets, thorns, Keep shield ...
  - **Works** (structural): an outpost tower slot beyond the walls, the next ring opened for
    this run, a free tower level for every tower ...
- [x] Cards that can do nothing (a stat already at its card cap, a ring already open) are
      never offered. Unique cards are never offered twice.
- [x] Cards break caps: upgrade caps stay (e.g. multishot 80%), and only cards go past them.
- [x] Horizontal, drawn cards with rarity colours and a short "Picked for you in Ns" timer.

## Heroes and champions

- [x] Heroes removed (core, menu, Powers tab, view). Old saves just drop the hero.
- [x] Champions: a roster of 8, the first at wave 50 and a new one every 50 waves until all
      have arrived; then they take turns on every 50th wave. New ones reuse enemy art with a
      tint and a crown. Drawn about 2.2x bigger, with a name banner.
- [x] Beating a champion's wave for the first time pays gems (replaces the hero unlock).

## Towers and attack

- [x] **Multishot targets** is its own upgrade (Attack tab): 1 extra target, +1 per level, max 11.
- [x] **Critical chance** is no longer an upgrade (Attack tab or workshop). It comes from cards
      only. Critical damage stays.
- [x] Capped upgrades stay; cards break the caps.

## Economy, workshop and labs

- [x] Workshop: research only (no instant coin buys, no finishing with coins). Gems can still
      finish any lab.
- [x] Labs: start with 1, buy up to 10 with gems.
- [x] New research: **Lab speed** (research takes less time) and **Lab discount** (research costs
      fewer coins).
- [x] Game speed: 0.5 steps from 1x to 10x (18 levels); late levels take days (the 4x level
      about 5 days). Research time cap raised to 10 days.
- [x] Coins harder to earn: coin income no longer follows in-run cash inflation (Coin bounty
      and Coins per wave grow slower and are capped), and per-kill coins are smaller.
- [ ] Shrink the economy: same rules, smaller numbers. **Partly done:** coins are 4-6x smaller
      (per-kill coins, coin growth, tier coin bonus, capped coin upgrades). Cash and enemy health
      are unchanged: they grow exponentially by design, and flattening them changes the difficulty
      curve, so that needs its own balance pass.
- [x] Wall regeneration: 0.1% steps up to 10%/s, getting much more expensive near the top;
      a lab research raises its starting level.

## Walls

- [x] Auto-buy Walls also raises wall HP (+HP), cheapest first.
- [x] Broken sections keep regrowing while raiders stand in the gap (at half speed), but only
      stand (and block) again once the gap is clear.
- [x] Walls rise when built: a short wall, then medium, then full; regrowing rubble grows the
      same way with its health.

## Animations

- [x] Kills: a pop with sparks and a puff, bigger for bosses.
- [x] Powers: Arrow Rain shows arrows falling; Thunderstorm strikes every enemy with lightning
      from the sky; Freeze frosts the field; Golden Hour glints.
- [x] Moving enemies leave a small dust trail (flyers a wisp).
- [x] Building a tower: it glows gold and grows up from the foundation.
- [x] Thorns: small spikes flash at the attacker.
- [x] Pushback slides the enemy back instead of teleporting.
- [x] Each tower has its own shot trail; the Keep's is the strongest.

## UX

- [x] No tutorial.
- [x] Upgrade cards: info on the left (tap for a sheet that explains it), a square buy button
      on the right.
- [x] Powers: a switch per power (auto on/off), no cast button.
- [x] **Continue last game:** the run is saved every wave and when the app goes to the
      background; the menu offers Continue.
- [x] Drag the battlefield around (springs back to centre) and pinch/scroll to zoom.
- [x] Menu: an animated sunset scene; each tier changes the sky and the scene.

## Save compatibility

Save version 4. Old saves keep coins, gems, research and best waves; workshop levels are
kept; the hero is dropped; lab slots are kept.
