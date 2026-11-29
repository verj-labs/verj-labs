# Undermound: decisions log

Newest first, with the reasons.

## 2026-11-29: 0.4, the hook and the loop

### Every colony starts with its founding queen

- The old start (14 workers in a ready-made nest) skipped the most dramatic part of an ant
  colony's life. Black garden ant colonies are founded by one queen: after the wedding flight she
  lands, breaks off her wings, digs a small chamber, seals herself in and raises her first workers
  on her own body's reserves. That is the hook: one vulnerable queen, alone, with the camera
  following her down from the sky.
- It also closes the loop: the year ends with winged queens flying, the player follows one, and
  she lands in a new garden and starts exactly as the first queen did.
- Numbers: landing 6 s; she digs twice as fast as a worker; she seals in once 4 nursery cells are
  dug (or, if the player erased her chamber, makes one at the bottom of what she dug); 22 food of
  reserves; a first clutch of 8, all workers; she tends them like three nurses. The colony is born
  in about 3.5 minutes. The first rain waits 7 minutes and the spider 15.
- A marked founding chamber (a shaft, a small chamber and a sump) is ready when she lands: the
  player can dig it as it is or change it, so the first minute is about watching her, not a blank
  screen.

### Small colonies must be able to grow

- The balance tool's new founding profile showed every founded colony stalling or dying. Three
  causes, each traced:
  1. The laying reserve was a fifth of the store. Workers dig granaries early, so a colony of five
     ants with a 75-food granary kept 15 food back and never laid again. The reserve is now the
     smaller of a fifth of the store and 2 + a quarter food per ant.
  2. The first rain flooded the founding chamber; clay soaked the water up so slowly the nursery
     stayed flooded for a whole season, and the queen only tried the nursery cell nearest her. She
     now lays in any dry nursery cell, soil soaks water twice as fast, and the founding plan has a
     sump.
  3. Ten diggers kept walking to orders under water. Flooded dig fronts are now skipped (the paths
     are rebuilt every 2 s while there is water) and come back when they drain.
- The first brood of a colony under 10 ants is all workers (real first broods are small workers),
  and the starting food sources are closer to the entrance.
- Winged queens needed a store 40% full, so the bigger the granary the harder they were: a founded
  colony of 100 ants with a 357-food granary never raised one. Queen eggs now need only the food to
  pay for them (three times a worker egg) above the queen's reserve.
- Result over six gardens: every founded colony survives its first year and five of six fly winged
  queens (12 to 23), most entering winter with 200+ food. The good-nest and idle profiles are about
  as before.

### A field journal sets the next goal

- A colony sim can leave a new player not knowing what to do next. The journal lists 15 milestones
  in the order a colony usually reaches them (the colony is born, first forager home, a real nest,
  a granary, weathered the rain, fifty ants, a soldier, the spider driven off, a winged queen, the
  nuptial flight, ...). The first one not reached is always on screen with its progress. A chime
  plays when one is reached.
- The journal also shows how close this year is to earning each daughter trait, so a player can aim
  for the trait they want: the year's play feeds the lineage in a way the player can see.

### One storm and one windfall a year

- The middle of a year had long quiet stretches. A storm (late spring to mid summer, announced a
  minute ahead, 1.8 times the rain for 45 s) tests the drainage the player built; a windfall (a
  260-food picnic crumb at least 35 cells from the nest, in summer) rewards painting a trail.
  Both are planned at the start of each year from the colony's own random generator, so a saved
  game replays them the same way.

### The field-guide interface

- As chosen from the style atlas: stylised realism for the world, the naturalist field guide for
  the interface. Paper panels, ink text, a rust accent; IM Fell English (an 18th-century type) for
  headings, Instrument Sans for reading, Caveat for the handwritten field notes; a specimen plate of
  Lasius niger on the title screen. The fonts are SIL Open Font License, bundled with their licences.

### Short years

- A 72-minute year is long for a first test. "Short years" halves the seasons for new colonies
  (36 minutes). Biology runs at the same speed, so short-year colonies end up smaller; it is an
  option, not the default.

## 2026-11-29: 0.3, the beta

### Appetite follows the air, and the queen keeps a reserve

- A balance tool (`tools/balance.sh`) played four seeds of a year for an idle player and one who
  digs a sensible nest. Every colony filled its store by mid-autumn, then emptied it before winter:
  foraging stops below 5°C, but appetite stayed full until the first day of winter. 35–100 ants
  starved each winter, and late winter drained the rest as the air warmed but foraging stayed shut.
- Ants are cold-blooded, so appetite now falls with the air (full at 10°C, the winter rate at
  2°C) and stays at the winter rate all winter. Winter appetite is 10% (was 15%).
- The queen keeps a fifth of the store in hand before laying, and lays only while the air is
  10°C or more. Before, she laid whenever there was 1 food, so an idle colony could outgrow a
  75-food store and starve in spring. Now she stops as autumn cools, and the colony enters winter
  no bigger than its granary.
- Result: a decent nest gets through its first winter with **no starvation** in all four seeds
  (200+ food left); in year 2 the bigger colony needs a bigger granary, which is the choice the
  game should ask for. An idle player still struggles, and can lose in year 2. A test keeps this.

### Ants stop waiting for ever at the water's edge

- Tracing a colony that starved in early summer showed 66 ants "resting" beside seven food
  sources. Resting ants walk to the nursery; when it flooded they waited at the water's edge, and
  their rest timer only ran once they arrived, so they never left. The timer now always runs.
- The same trace found 44 diggers waiting at flooded tunnels all autumn and winter. Any ant held
  up by deep water for 5 seconds, carrying nothing, now gives up and picks another job.

### One save slot, saved everything

- The save holds every value that changes, including the random generator and every timer, so a
  loaded game is the same game, not an approximation. A test plays a saved and a loaded copy on
  for ten minutes and checks the two saves are byte for byte the same.
- One slot for the beta: Continue is the most common need, and it keeps the title simple.
  Written to a temporary file then renamed, so a crash while saving cannot ruin it. Autosave every
  season and on quit; F5/F9 for players who like to try things.

### The lineage: follow a daughter

- After a year (or when a colony is lost but its daughters flew) the player may follow one of up
  to three daughters into a new garden. Each carries one trait the year earned and up to two of
  her mother's. Traits are tied to how the colony lived (food gathered, cells dug, spiders driven
  off, losses, drowned brood), so play style shapes the family.
- Effects are modest (15–50%) so a long lineage is stronger without making weather and the
  spider stop mattering. Diggers first gave only 25% faster digging, which moved a test colony by
  3%: the walk to the dig front is the real cost, so Diggers also move 15% faster in tunnels.
- Following a daughter starts fresh, but the mother stays in the family tree, with her fate.
  The tree is a text list for the beta; a drawn map of the garden comes later.

### The tutorial is the first spring

- Eight steps, each checked against the colony (dig 12 cells, mark 12 store cells, a nursery about
  twice as deep as the first, a trail of 8 steps, the rain), with Next on the steps that only
  explain. Rain and the spider wait until the lesson that needs them. The step is saved, so a
  player who quits mid-tutorial resumes it. Skippable at any time.

### Music is composed by the game

- Like the sound, the music is made in code (plucked strings, pads, bells, bass, reverb) at start-up
  on a background thread: no files in the repository, and seasons can each have a key, tempo and
  instruments. Spring is bright and plucked, summer fuller, autumn minor, winter sparse bells.
  A low tension layer with a heartbeat fades in for floods, the spider and danger to the queen.
- The loops were checked numerically: the jump at each loop point is no bigger than a normal
  sample step. The first tension loop clicked because two drone tones did not complete whole
  cycles; their frequencies are now nudged so they do.

### The soil is drawn per pixel

- The cut face had per-cell colours blended across corners, so it looked like a blurred low-res
  image up close and from afar. A shader now samples a map of the soil layers through a noise warp
  (crisp, ragged edges at any zoom) and adds grain, crumbs, pebbles and a little lit relief.

### Builds include .NET; a flow check guards the shell

- Windows and Linux builds are self-contained (about 70 and 60 MB zipped) so players install
  nothing. The first export silently shipped without the game's code: Godot's C# export needs a
  solution file. `Undermound.sln` is now in the project, and the exported Linux build passes the
  flow check with no .NET installed.
- `tools/flow_check.sh` clicks through the real game across scene reloads (new colony, pause,
  save, title, continue, a year, a daughter, the tutorial, save and resume) with its own save
  files, so the menus and saving are tested, not just the simulation.

## 2026-11-28: 0.2, a full year

### A year of four 18-minute seasons

- A run needs a shape: build up in spring, flourish in summer, prepare in autumn, endure winter.
  18 minutes a season (72 in all) leaves time to build between events; the speed controls cover
  players who want it faster.
- The game opens in a mild spring (11°C): each season's typical temperature arrives a quarter of
  the way in, so the cold comes with the first days of winter, not halfway through autumn.

### Temperature with depth is the core tension

- Deep soil stays near 11°C; the top follows the air. A deep nursery is warm in winter, but deep
  is also where water collects. Making depth both safe and risky turns nest layout into the main
  decision.

### Ants get out of the water; workers carry brood and the queen

- In testing, the first spring rain drowned the starter colony because ants stood in pooled
  water and walked back into it. Real ants evacuate and rescue brood, so the sim does too: ants
  in deep water climb out, do not wade back in, and brood (and the queen) is moved to the
  driest nursery cell or, failing that, any dry tunnel.
- Floods still matter: brood that cannot be moved in time drowns, a sealed nest still kills the
  queen, and flooded chambers block digging until they drain.

### A sump in the starter nest; lighter rain

- The starter nest has a small pit under the nursery that catches the first rain; it teaches the
  idea of drainage by example. Rain was lowered from 1.2 to 0.7 per entrance per second.

### Winter appetite and starvation at 15%

- At full appetite an unmanaged colony starved within the first third of winter however well it
  had done; at 15% (dormant ants), a colony with a decent granary survives, and one without
  still shrinks hard. Starvation deaths slow in step, so famine is a pressure, not a wipe-out.

### Priorities are sliders, not per-ant control

- Three worker weights (dig, forage, nurse) and a soldier share for new brood. It keeps the
  "you are the colony" fantasy and scales to any colony size.

### The spider stays on the surface

- A predator that cannot enter the nest makes the entrance the front line and gives soldiers a
  clear job. Its body becomes food when killed, so fighting pays.

### Winged queens fly after a summer rain

- Real nuptial flights follow warm rain; it ties two systems together and gives the flight a
  moment the player can anticipate. Late in summer they fly anyway, so a dry summer does not
  lose them.

### Sound is synthesised for now

- Procedural sound in code keeps the build self-contained; recorded foley comes with 0.3.

## 2026-11-28: starting decisions

### Undermound is the next game to build

- It scored highest of the ten ideas in [`../../ideas/SIM_TYCOON_IDEAS.md`](../../ideas/SIM_TYCOON_IDEAS.md):
  colony sim has the best measured odds (13.7% hit rate), and the ant-game audience is proven.
- It is smaller than Quiverhold and uses the same hard tech (thousands of agents, flow fields),
  so it is the right game to learn that tech on.

### Godot 4.7 with C# first, Unity later

- The target engine is Unity, but Unity's licence needs a sign-in with the developer's Unity
  account, so it cannot run in the cloud environment where the first version is built and
  screenshotted. Godot runs there, including 3D on a software GPU.
- C#, not GDScript, because Unity uses C#: the simulation in `godot/core/` has no Godot types and
  can be moved to Unity almost unchanged. Only the 3D view in `godot/game/` is engine-specific.

### Stylised-realistic, not cartoon

- Real ant anatomy and behaviour with warm, toy-like lighting and no cartoon faces. It suits the
  ant-keeping audience (a large hobby community online) and makes the macro garden shots striking.

### 3D view of a 2D cross-section

- The game is played on one plane, like a real glass ant farm. That keeps digging, movement and
  water simple and readable, while the 3D view gives depth, lighting and the camera rise into the
  garden.

### You command the colony, not single ants

- Orders (dig here, this room is a nursery) instead of selecting ants. It is how real colonies
  work, and it scales to thousands of ants.
