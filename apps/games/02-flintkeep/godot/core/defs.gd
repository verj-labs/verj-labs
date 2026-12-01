class_name Defs
extends RefCounted
## Game data for a run: the fortress layout, weapons, enemies and the cash upgrades.
## Distances are in battlefield pixels (the field is drawn at half resolution, so 1 px = 2 layout
## units). Change numbers here to rebalance; tests/test_balance.gd shows the effect.

# --- Fortress layout -------------------------------------------------------------------------

## Radius of each ring. Index 0 is the Keep itself.
const RING_RADII := [0.0, 32.0, 54.0, 75.0, 96.0]
## Towers per ring (index 0 = the Keep). Rings 1 and 2 have four each: ring 1 is an X (the
## diagonals, so no tower hides behind the Keep) and ring 2 a plus (N, E, S, W).
const SLOT_COUNTS := [0, 4, 4, 6, 8]
## Towers stand on their ring's wall; the wall sections are the arcs between them.
const WALL_OFFSET := 0.0
const MAX_RING := 4
## Outposts: four foundations outside the walls (no wall of their own), opened by a card.
const OUTPOST_RING := 5
const OUTPOST_RADIUS := 116.0
const OUTPOST_COUNT := 4
const KEEP_RADIUS := 11.0

# --- Waves -----------------------------------------------------------------------------------

const WAVE_SECONDS := 24.0  ## A new wave starts every 24 s whether or not the last one is dead.
const SPAWN_SECONDS := 16.0  ## Each wave's enemies arrive over the first 16 s.
const BOSS_EVERY := 10
const SHAMAN_REACH := 26.0
const COIN_GROWTH := 0.008  ## Coins per kill grow linearly: +0.8% of base per wave.
## Enemy health, damage and cash follow Upgrades.enemy_scale / dps_scale / cash_scale.
const MAX_WAVE := 1000

# --- Tiers ("Level 1, 2, ..." on the menu) -----------------------------------------------------

const MAX_TIER := 10
const TIER_UNLOCK_WAVE := 100  ## Reaching this wave unlocks the next tier (25 was too easy: a fresh profile reaches ~30).


static func tier_enemy_mult(tier: int) -> float:
	return pow(2.2, tier - 1)


static func tier_coin_mult(tier: int) -> float:
	return 1.0 + 0.5 * (tier - 1)


# --- Weapons (built in ring slots with cash) ---------------------------------------------------

enum Target { GROUND, AIR, BOTH }
enum DamageType { PHYSICAL, MAGIC }

## cost: build price. dmg: damage per shot at level 1. rate: shots per second. range: px.
## splash: radius of area damage. chain: extra targets hit. pierce: share of armour ignored.
## focus: "near" shoots the enemy closest to the Keep, "strong" the one with the most health.
const WEAPONS := {
	"musket": {
		"name": "Musket Tower", "short": "Musket Tower", "cost": 25.0, "dmg": 5.0, "rate": 1.6, "range": 54.0,
		"target": Target.BOTH, "type": DamageType.PHYSICAL, "splash": 0.0, "chain": 0, "pierce": 0.0,
		"focus": "near", "about": "Hits ground and air. Cheap and steady.",
	},
	"cannon": {
		"name": "Cannon Battery", "short": "Cannon Battery", "cost": 60.0, "dmg": 16.0, "rate": 0.5, "range": 62.0,
		"target": Target.GROUND, "type": DamageType.PHYSICAL, "splash": 16.0, "chain": 0, "pierce": 0.0,
		"focus": "near", "about": "Ground only. Splash damage.",
	},
	"volley": {
		"name": "Volley Gun", "short": "Volley Gun", "cost": 50.0, "dmg": 4.5, "rate": 3.2, "range": 60.0,
		"target": Target.AIR, "type": DamageType.PHYSICAL, "splash": 0.0, "chain": 0, "pierce": 0.0,
		"focus": "near", "about": "Air only. Shreds flyers.",
	},
	"sniper": {
		"name": "Rifle Nest", "short": "Rifle Nest", "cost": 90.0, "dmg": 38.0, "rate": 0.35, "range": 120.0,
		"target": Target.BOTH, "type": DamageType.PHYSICAL, "splash": 0.0, "chain": 0, "pierce": 0.6,
		"focus": "strong", "about": "Long range. Picks off the biggest.",
	},
	"arcane": {
		"name": "Arcane Spire", "short": "Arcane Spire", "cost": 120.0, "dmg": 9.0, "rate": 1.0, "range": 64.0,
		"target": Target.BOTH, "type": DamageType.MAGIC, "splash": 0.0, "chain": 2, "pierce": 0.0,
		"focus": "near", "about": "Magic: ignores armour, chains.",
	},
}
const WEAPON_ORDER := ["musket", "cannon", "volley", "sniper", "arcane"]
const WEAPON_DMG_GROWTH := 1.10  ## Damage multiplier per tower level (compounds).
const WEAPON_RATE_GROWTH := 0.02  ## +2% fire rate per tower level.
const WEAPON_RANGE_GROWTH := 0.5  ## +0.5 range per tower level (capped below).
const WEAPON_RANGE_MAX := 20.0
## Tower add-ons: a tower can buy the Keep's attack effects for itself, and then uses the Keep's
## values from the Attack tab (crit chance and damage, multishot, bounce, pushback). Price: the
## weapon's build price x `cost`, x ADDON_GROWTH for every tower that already has that add-on,
## so the first few are affordable and kitting out a whole fortress is a long-term goal.
const ADDON_ORDER := ["crit", "multishot", "bounce", "push"]
const ADDONS := {
	"crit": {"name": "Critical hits", "about": "Uses the Keep's critical chance and damage", "cost": 4.0},
	"multishot": {"name": "Multishot", "about": "Uses the Keep's multishot: hits extra enemies", "cost": 8.0},
	"bounce": {"name": "Bounce", "about": "Uses the Keep's bounce: shots jump to the next enemy", "cost": 8.0},
	"push": {"name": "Pushback", "about": "Uses the Keep's pushback chance and distance", "cost": 5.0},
}
const ADDON_GROWTH := 1.35
const WALL_REBUILD_SHARE := 0.5  ## a broken section regrown by wall regeneration stands again at 50%
## Wall add-ons work the same way, per ring: a ring with Thorns hurts raiders hacking at it, and a
## ring with Absolute defense blocks a flat amount of each attacker's damage, using the Keep's
## values from the Defense tab. Price: the ring's +HP base price x `cost`, x ADDON_GROWTH for
## every ring that already has that add-on.
const WALL_ADDON_ORDER := ["thorns", "absolute"]
const WALL_ADDONS := {
	"thorns": {"name": "Thorns", "about": "Raiders hacking at this wall take the Keep's thorns", "cost": 6.0, "needs": "thorns"},
	"absolute": {"name": "Absolute defense", "about": "Blocks the Keep's absolute defense from each attacker", "cost": 5.0, "needs": ""},
}
const WEAPON_COST_GROWTH := 1.12  ## Upgrade price multiplier per level bought in the run.
const WEAPON_UPGRADE_BASE := 0.8  ## First upgrade costs 80% of the build price.
const SELL_REFUND := 0.5

# --- Enemies ----------------------------------------------------------------------------------

## hp, dps (damage per second to walls/Keep), speed (px/s), armour (share of physical damage
## blocked), ward (share of magic damage blocked), cash and coins per kill at wave 1.
## Sappers have no dps: they blow up against the first wall (or the Keep) for `burst` damage.
## Shamans heal raiders near them by `heal` of their max health per second.
const ENEMIES := {
	"footman": {"hp": 14.0, "dps": 3.0, "speed": 16.0, "armor": 0.0, "ward": 0.0, "air": false, "cash": 4.0, "coins": 0.4, "size": 4.0},
	"runner": {"hp": 8.0, "dps": 2.0, "speed": 32.0, "armor": 0.0, "ward": 0.0, "air": false, "cash": 2.0, "coins": 0.3, "size": 3.5},
	"brute": {"hp": 46.0, "dps": 8.0, "speed": 9.0, "armor": 0.35, "ward": 0.0, "air": false, "cash": 5.0, "coins": 0.9, "size": 6.0},
	"balloon": {"hp": 22.0, "dps": 3.5, "speed": 11.0, "armor": 0.0, "ward": 0.0, "air": true, "cash": 4.0, "coins": 0.8, "size": 6.0},
	"wyvern": {"hp": 18.0, "dps": 3.0, "speed": 18.0, "armor": 0.0, "ward": 0.5, "air": true, "cash": 4.0, "coins": 0.8, "size": 6.0},
	"sapper": {"hp": 16.0, "dps": 0.0, "speed": 20.0, "armor": 0.0, "ward": 0.0, "air": false, "cash": 3.0, "coins": 0.5, "size": 4.0, "burst": 45.0},
	"shaman": {"hp": 30.0, "dps": 2.0, "speed": 12.0, "armor": 0.0, "ward": 0.3, "air": false, "cash": 6.0, "coins": 1.2, "size": 4.5, "heal": 0.04},
	"juggernaut": {"hp": 200.0, "dps": 7.0, "speed": 6.0, "armor": 0.35, "ward": 0.2, "air": false, "cash": 60.0, "coins": 6.0, "size": 9.0},
	# Champions: a new one every 50 waves from wave 50 (see CHAMPIONS). "art" draws them with
	# another kind's sprite and "tint" recolours it, so new champions need no new art. They are
	# drawn CHAMPION_SCALE times bigger than their art, and `size` (their reach on the field)
	# is big to match.
	"warlord": {"hp": 450.0, "dps": 12.0, "speed": 9.0, "armor": 0.3, "ward": 0.2, "air": false, "cash": 150.0, "coins": 15.0, "size": 18.0, "aura": 0.3},
	"chieftain": {"hp": 700.0, "dps": 14.0, "speed": 7.0, "armor": 0.5, "ward": 0.0, "air": false, "cash": 180.0, "coins": 18.0, "size": 20.0, "wall_mult": 3.0, "art": "brute", "tint": "#b48cff"},
	"golem": {"hp": 1100.0, "dps": 10.0, "speed": 5.0, "armor": 0.5, "ward": 0.0, "air": false, "cash": 250.0, "coins": 22.0, "size": 22.0, "wall_mult": 6.0},
	"matriarch": {"hp": 600.0, "dps": 13.0, "speed": 14.0, "armor": 0.0, "ward": 0.6, "air": true, "cash": 220.0, "coins": 22.0, "size": 20.0, "art": "wyvern", "tint": "#5fe8c8"},
	"oracle": {"hp": 650.0, "dps": 8.0, "speed": 8.0, "armor": 0.1, "ward": 0.4, "air": false, "cash": 240.0, "coins": 24.0, "size": 18.0, "heal": 0.08, "art": "shaman", "tint": "#ff7ac0"},
	"khan": {"hp": 520.0, "dps": 11.0, "speed": 22.0, "armor": 0.2, "ward": 0.1, "air": false, "cash": 260.0, "coins": 26.0, "size": 18.0, "art": "runner", "tint": "#ffd84a"},
	"demolisher": {"hp": 900.0, "dps": 12.0, "speed": 10.0, "armor": 0.35, "ward": 0.0, "air": false, "cash": 280.0, "coins": 28.0, "size": 20.0, "wall_mult": 8.0, "art": "sapper", "tint": "#ff6a3d"},
	"dragon": {"hp": 750.0, "dps": 16.0, "speed": 12.0, "armor": 0.1, "ward": 0.5, "air": true, "cash": 300.0, "coins": 30.0, "size": 22.0, "standoff": 40.0},
}
## Speeds (field units a second): bosses and heavies are slow (6-12), raiders steady (16-20),
## sprinters very fast (32) so they slip past slow-firing towers.
##
## Who joins the raids, and when. A new kind arrives only on a wave ending in 5 (never with a
## boss on the 10s), one at a time, so each arrival is a planned moment with a banner, and all of
## tier 1's kinds have arrived by wave 45. Some kinds only raid from a higher tier, where they
## arrive on wave 5. `weight` is how often it is picked once it has arrived.
const ENEMY_ORDER := ["footman", "juggernaut", "runner", "brute", "balloon", "sapper", "wyvern", "shaman",
	"warlord", "chieftain", "golem", "matriarch", "oracle", "khan", "demolisher", "dragon"]
## Champions, in the order they arrive: the boss of waves 50, 100, 150 ... 400, so every run
## has a new threat ahead well before the late game. After arriving they come back in turn as the
## boss of every 50th wave. Surviving a champion's wave for the first time pays CHAMPION_GEMS.
const CHAMPIONS := ["warlord", "chieftain", "golem", "matriarch", "oracle", "khan", "demolisher", "dragon"]
const CHAMPION_FIRST := 50
const CHAMPION_RETURN := 50
const CHAMPION_GEMS := 25
const CHAMPION_SCALE := 2.2  ## champions are drawn this much bigger than their art
const AURA_REACH := 30.0  ## the Warlord's banner reaches raiders this close
const ENEMY_ROSTER := {
	"footman": {"name": "Raider", "about": "A goblin with an axe. Hacks at walls, then the Keep.", "wave": 1, "tier": 1, "weight": 1.0},
	"juggernaut": {"name": "Juggernaut", "about": "The boss: slow, armoured and huge. Every 10th wave.", "wave": BOSS_EVERY, "tier": 1, "weight": 0.0},
	"runner": {"name": "Sprinter", "about": "Very fast and fragile. Slips past slow towers.", "wave": 15, "tier": 1, "weight": 0.5},
	"brute": {"name": "Armoured brute", "about": "Slow, tough, and armour shrugs off part of every hit.", "wave": 25, "tier": 1, "weight": 0.35},
	"balloon": {"name": "War balloon", "about": "Flies over the walls. Only some towers can reach it.", "wave": 35, "tier": 1, "weight": 0.3},
	"sapper": {"name": "Sapper", "about": "Runs at a wall and blows it up (and himself).", "wave": 45, "tier": 1, "weight": 0.2},
	"wyvern": {"name": "Wyvern", "about": "A fast flyer, warded against magic.", "wave": 5, "tier": 2, "weight": 0.2},
	"shaman": {"name": "Shaman", "about": "Heals the raiders around him. Shoot him first.", "wave": 5, "tier": 3, "weight": 0.12},
	"warlord": {"name": "Goblin Warlord", "about": "Champion. His war banner makes raiders near him faster and tougher.", "wave": 50, "tier": 1, "weight": 0.0},
	"chieftain": {"name": "Ogre Chieftain", "about": "Champion. Thick-skinned, and hits walls three times as hard.", "wave": 100, "tier": 1, "weight": 0.0},
	"golem": {"name": "Siege Golem", "about": "Champion. Walking masonry that smashes walls six times as hard.", "wave": 150, "tier": 1, "weight": 0.0},
	"matriarch": {"name": "Wyvern Matriarch", "about": "Champion. Flies over every wall, warded against magic.", "wave": 200, "tier": 1, "weight": 0.0},
	"oracle": {"name": "Blood Oracle", "about": "Champion. Heals every raider around her, fast. Kill her first.", "wave": 250, "tier": 1, "weight": 0.0},
	"khan": {"name": "Storm Khan", "about": "Champion. As fast as a sprinter, and much harder to stop.", "wave": 300, "tier": 1, "weight": 0.0},
	"demolisher": {"name": "Demolisher", "about": "Champion. A walking powder keg that wrecks walls eight times as hard.", "wave": 350, "tier": 1, "weight": 0.0},
	"dragon": {"name": "Dragon", "about": "Champion. Flies, and breathes fire at the Keep from out of reach.", "wave": 400, "tier": 1, "weight": 0.0},
}


## The sprite an enemy is drawn with (champions may borrow another kind's art).
static func art_of(kind: String) -> String:
	return str(ENEMIES[kind].get("art", kind))


## The colour an enemy's sprite is tinted (white = as drawn).
static func tint_of(kind: String) -> Color:
	return Color(str(ENEMIES[kind]["tint"])) if ENEMIES[kind].has("tint") else Color.WHITE


## The wave `kind` first raids in `tier`, or -1 if it never raids there.
static func enemy_arrives(kind: String, tier: int) -> int:
	var r: Dictionary = ENEMY_ROSTER[kind]
	return int(r["wave"]) if tier >= int(r["tier"]) else -1


static func wave_size(wave: int) -> int:
	return mini(6 + int(wave * 0.7), 70)


# --- The Keep ----------------------------------------------------------------------------------

## regen is a share of max health per second (0.005 = 0.5%/s).
## Most the Keep can heal, in % of max health per second (upgrades, workshop and cards together).
## Regeneration is a share of health, and health already grows, so the share must stay bounded.
const KEEP_REGEN_MAX := 8.0
const KEEP := {"hp": 100.0, "regen": 0.005, "dmg": 6.0, "rate": 1.2, "range": 58.0}

## The Keep's cash upgrades now live in core/upgrades.gd (five tabs).
const INTEREST_CAP_PER_WAVE := 15.0  ## Interest pays at most this times the wave's cash scale.


# --- Walls -------------------------------------------------------------------------------------

const WALL_BUILD_BASE := 30.0  ## A whole ring 1 wall; one section costs a share of this.
const WALL_SECTION_SHARE := 0.3  ## Ring 1 has 4 sections: each costs 30% (a full ring 120%).
const FORTIFIED_HP := 1.5  ## A ring with every section built has 50% tougher walls ...
const FORTIFIED_DAMAGE := 0.15  ## ... and its towers deal 15% more damage.
const WALL_RING_GROWTH := 1.8  ## Each ring further out costs this much more.
const WALL_HP := 60.0  ## Per segment, ring 1, level 1.
const WALL_HP_RING_GROWTH := 1.25
const WALL_HP_GROWTH := 1.10  ## Per reinforce level (compounds).
const WALL_REINFORCE_GROWTH := 1.13


static func upgrade_cost(def: Dictionary, level: int, discount: float = 0.0) -> float:
	return def["base"] * pow(def["growth"], level) * (1.0 - discount)


static func ring_angle_offset(ring: int) -> float:
	## Ring 1 is an X (towers on the diagonals), ring 2 a plus (towers on the compass points);
	## rings 3 and 4 are turned half a slot so their towers fill the gaps of the ring inside.
	var count: int = SLOT_COUNTS[ring]
	if ring == 2:
		return -PI / 2.0
	return -PI / 2.0 + PI / count
