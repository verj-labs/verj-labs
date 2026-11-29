# Quiverhold: decisions log

Product and design decisions, newest first, with the reasons. The numbers behind them are in
[`MARKET_RESEARCH.md`](MARKET_RESEARCH.md).

## 2026-11-29: 0.1, the first playable map in Godot

### Godot 4.7 with C# for the first playable, Unity stays the target

- The developer asked for a working game now. Unity's licence needs a sign-in with the
  developer's account, so it cannot run in the cloud environment where the game is built,
  tested and screenshotted; Godot runs there, including 3D on a software GPU. Undermound made
  the same call.
- The rules are plain C# with no engine types (`godot/core/`), so they can move to Unity's ECS
  later almost unchanged; only the view (`godot/game/`) is engine-specific. The hordes in 0.1
  peak around 200 at once, which Godot's MultiMesh draws easily; the 2,000-enemy target is what
  would justify ECS.

### The look is a placeholder until the art direction is set

- The creative style is not decided, so no effort goes into visuals yet. Every model is a plain
  placeholder made in code, and each has a named slot: a model file dropped into `godot/art/`
  under that name replaces it with no code changes (`godot/art/README.md`). The "stylised
  low-poly" look in the design doc is a candidate, not a decision.

### At dawn the Hollowed burn away

- Each night is a defined fight: day is for building, night for holding. It stops a few
  stragglers from walking into an undefended camp at noon and keeps the 8-day map at about 30
  minutes at normal speed. The final siege is won at dawn even with enemies left, as the
  design says ("survive until dawn").

### A build-order bot is the balance check

- A test plays the whole map with a fixed build order and must win on Normal. It is a floor,
  not a target: it wins narrowly (the Town Hall at about 1,000 of 1,400 and 29 buildings lost),
  so a player who reacts to alerts and builds depots and walls well does better, and Hard is a
  real step up. It also plays the scripted screenshot run.

### Simplifications for 0.1

- The Town Hall starts placed in the middle of the clearing (choosing the landing spot comes
  with more maps).
- Roads are laid at once and are free; walls and buildings are construction sites.
- Settlers eat straight from storage, so food is carried from farms to stores but not to houses.
- Repairs cost no materials: an idle carrier repairs a damaged building when no enemy is near.
- No fog of war yet, so no watchtower; enemies are announced by nest and direction instead.
- Felled forest does not regrow (no forester yet), so far forests and outposts matter later on.

### Starting balance (the code is the source of truth)

- A day is 4 minutes: 160 s of day and 80 s of night. Waves grow as 5 + 4d + 1.1d² budget
  points (×0.7 Easy, ×1.35 Hard); the final siege is 2.5 times a night plus the Blight Heart.
- Runners join on day 2, Brutes on day 4, Crows on day 5, Wallbreakers on day 6.
- Lumber camps make a log every 3 s, farms 2 food every 4 s: in testing the first versions
  starved for food and wood, settlers stopped growing and every tower was short of crew.

## 2026-11-28: 3D and Unity

### Full 3D, stylised low-poly

- Steam strategy players expect 3D, and the closest games (Thronefall, Cataclismo, Diplomacy is Not
  an Option) are stylised low-poly 3D. That look reads well from a strategy camera, stays cheap with
  thousands of units, and can be built from asset packs by one person.
- The studio is not committed to 2D or 3D in general: each game picks what suits it.

### Unity 6 with ECS, not Godot or Unreal

- The hardest technical problem is thousands of enemies and a live economy. Unity's ECS is built for
  it, and Diplomacy is Not an Option runs 25,000+ enemies on it.
- Unity's asset store has the most stylised 3D packs, which a solo 3D game depends on.
- Unreal is strongest at realistic visuals, which we do not need, and is heavy for one developer.
  Godot remains a good choice for smaller games.
- Cost: Unity Personal is free under US$200,000 in the last 12 months; budget for Pro if the game
  passes that.

### Longer timeline

- 3D and a new engine add time: Early Access estimated at 12 to 18 months instead of 9 to 15. The
  developer is taking the time to build it well.

## 2026-11-28: the starting decisions

### Genre: a base-building survival game with defence, not a tower defense

- The first idea was Satisfactory plus Command & Conquer as a tower defense. Tower defense has a
  below-average Steam hit rate (3.5% against 4.2%); colony sims and city builders sit at 2.5–3.3×
  the average. So defence is the feature and base building is the genre.
- Factory automation is filling fast (+170% releases in 2026), so we take production chains from it
  but not its scale or belts.

### The hook: ammunition is the economy

- Towers fire what the settlement makes, and carriers bring it to them. The big games in this space
  (They Are Billions, Diplomacy is Not an Option) have towers that fire forever.
- It makes a clip that explains itself: a supply line cut, towers falling silent.

### Platform: PC (Steam) first

- Building a settlement needs a mouse. PC grew 13% in 2025 while mobile was flat, and this genre's
  money is on Steam at $15–25. This is the opposite of Flintkeep (mobile) on purpose.

### No colonist needs, no unit control, no multiplayer

- Colonist AI with moods and needs is the largest scope trap for one developer, and our game is
  about defence. Settlers are a count; workers and carriers are assigned automatically.
- Steering units (Command & Conquer's armies) and multiplayer are where RTS cost lives, and RTS is
  commercially weak right now. We keep C&C's base building and leave its armies.

### Carriers instead of conveyor belts

- Carriers make supply visible and vulnerable: the horde can kill them, so supply can be lost. Belts
  would push us into the crowded factory genre.

### Maps of 60–120 minutes ending in a final siege

- A session with an end replays well and can be shipped by one person with hand-made maps. An
  endless sandbox needs far more content and procedural generation. Endless mode is a later
  addition.

### Medieval fantasy and the Blight

- Arrows, bolts and stone shot are ammunition anyone understands, and they fit wood-to-weapon
  chains. "The Blight" instead of zombies keeps us away from They Are Billions' look and gives a
  map that visibly gets worse.

### Tagging: not "Open World Survival Craft"

- "Open world" here means an open map with free building. Steam's Open World Survival Craft tag
  means a character exploring and crafting (Valheim); using it would bring the wrong players and bad
  reviews.

### Prototype before production

- Two to three weeks with one chain (wood → arrows), carriers, two towers and waves. It tests the
  fun (is it tense when the arrows run low?) and the two hardest systems (logistics and
  pathfinding) before most of the work.
