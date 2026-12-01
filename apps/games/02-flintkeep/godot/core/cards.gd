class_name Cards
extends RefCounted
## Cards: every OFFER_EVERY waves the player picks one of three, which shapes the rest of the run.
## If they do not choose within OFFER_SECONDS (the phone is on the table) one is picked for them.
##
## Three kinds:
##   "surge" lasts `waves` waves (counted in waves, so game speed does not shorten it);
##   "boon"  lasts the rest of the run;
##   "work"  changes the fortress itself once (a ring opened, outposts, free levels).
## Rarity sets how often a card turns up: Flint is common, Starforged very rare. Cards are the
## only way past an upgrade's cap (multishot past 80%, crit chance at all), so they stay worth
## picking deep into a run.
##
## stat/op/value: what the card changes, read by Battle.mod_mult(stat) / mod_add(stat).
## cap: for "add" boons, the most the card total may reach (the card is not offered past it).
## unique: offered at most once a run.

const OFFER_EVERY := 25
const OFFER_SECONDS := 20.0
const REROLL_GEMS := 10

const RARITY_ORDER := ["flint", "steel", "gilded", "starforged"]
const RARITIES := {
	"flint": {"name": "Flint", "weight": 60.0, "color": "#c9b79c", "edge": "#7a6650"},
	"steel": {"name": "Steel", "weight": 28.0, "color": "#8ec3ff", "edge": "#3a6fb8"},
	"gilded": {"name": "Gilded", "weight": 10.0, "color": "#ffcf4a", "edge": "#c7861a"},
	"starforged": {"name": "Starforged", "weight": 2.5, "color": "#d58bff", "edge": "#7b2fc4"},
}
## Later offers lean rarer: each wave adds this much weight to the rarer rarities.
const LUCK_PER_WAVE := {"steel": 0.02, "gilded": 0.012, "starforged": 0.004}

const LIST := {
	# --- Surges: a few waves of something huge
	"fury": {"name": "Battle Fury", "rarity": "flint", "kind": "surge", "waves": 5,
		"stat": "keep_damage", "op": "mult", "value": 2.0, "about": "Keep damage ×2 for 5 waves"},
	"quickdraw": {"name": "Quickdraw", "rarity": "steel", "kind": "surge", "waves": 5,
		"stat": "fire_rate", "op": "mult", "value": 1.5, "about": "Keep and towers fire 50% faster for 5 waves"},
	"hoarfrost": {"name": "Hoarfrost", "rarity": "steel", "kind": "surge", "waves": 4,
		"stat": "enemy_speed", "op": "mult", "value": 0.6, "about": "Enemies move 40% slower for 4 waves"},
	"gold_rush": {"name": "Gold Rush", "rarity": "steel", "kind": "surge", "waves": 5,
		"stat": "cash", "op": "mult", "value": 2.0, "about": "Double cash for 5 waves"},
	"titan": {"name": "Titan's Wrath", "rarity": "gilded", "kind": "surge", "waves": 5,
		"stat": "all_damage", "op": "mult", "value": 10.0, "about": "Everything deals ×10 damage for 5 waves"},
	"bulwark": {"name": "Bulwark", "rarity": "gilded", "kind": "surge", "waves": 5,
		"stat": "guard", "op": "mult", "value": 0.25, "about": "Keep and walls take 75% less damage for 5 waves"},
	"eclipse": {"name": "Eclipse", "rarity": "starforged", "kind": "surge", "waves": 10,
		"stat": "all_damage", "op": "mult", "value": 25.0, "about": "×25 damage for 10 waves"},
	# --- Boons: the rest of the run
	"sharpened": {"name": "Sharpened Bolts", "rarity": "flint", "kind": "boon",
		"stat": "keep_damage", "op": "mult", "value": 1.3, "about": "Keep damage ×1.3"},
	"gunsmiths": {"name": "Gunsmiths", "rarity": "flint", "kind": "boon",
		"stat": "tower_damage", "op": "mult", "value": 1.3, "about": "Tower damage ×1.3"},
	"stoneheart": {"name": "Stoneheart", "rarity": "flint", "kind": "boon",
		"stat": "health", "op": "mult", "value": 1.3, "about": "Keep health ×1.3, fully healed"},
	"masons": {"name": "Master Masons", "rarity": "flint", "kind": "boon",
		"stat": "wall_hp", "op": "mult", "value": 1.3, "about": "Wall HP ×1.3, walls repaired"},
	"leech": {"name": "Leech Arrows", "rarity": "flint", "kind": "boon",
		"stat": "lifesteal", "op": "add", "value": 0.01, "cap": 0.1, "about": "+1% lifesteal"},
	"mortar": {"name": "Quick Mortar", "rarity": "flint", "kind": "boon",
		"stat": "wall_regen", "op": "add", "value": 0.005, "cap": 0.05, "about": "Walls mend +0.5% a second"},
	"keen": {"name": "Keen Eye", "rarity": "flint", "kind": "boon",
		"stat": "crit", "op": "add", "value": 0.04, "cap": 0.6, "about": "+4% critical chance"},
	"split": {"name": "Split Shot", "rarity": "flint", "kind": "boon",
		"stat": "multishot", "op": "add", "value": 0.04, "cap": 0.15, "about": "+4% multishot, past its cap"},
	"ricochet": {"name": "Ricochet", "rarity": "flint", "kind": "boon",
		"stat": "bounce", "op": "add", "value": 0.04, "cap": 0.15, "about": "+4% bounce, past its cap"},
	"gale": {"name": "Gale", "rarity": "flint", "kind": "boon",
		"stat": "push", "op": "add", "value": 0.04, "cap": 0.15, "about": "+4% pushback, past its cap"},
	"blood_pact": {"name": "Blood Pact", "rarity": "steel", "kind": "boon",
		"stat": "lifesteal", "op": "add", "value": 0.02, "cap": 0.1, "about": "+2% lifesteal"},
	"living_stone": {"name": "Living Stone", "rarity": "steel", "kind": "boon",
		"stat": "wall_regen", "op": "add", "value": 0.015, "cap": 0.05, "about": "Walls mend +1.5% a second"},
	"precision": {"name": "Deadly Precision", "rarity": "steel", "kind": "boon",
		"stat": "crit", "op": "add", "value": 0.1, "cap": 0.6, "about": "+10% critical chance"},
	"fan": {"name": "Fan of Bolts", "rarity": "steel", "kind": "boon",
		"stat": "targets", "op": "add", "value": 1.0, "cap": 3.0, "about": "Multishot hits 1 more enemy, past its cap"},
	"bramble": {"name": "Bramble", "rarity": "steel", "kind": "boon",
		"stat": "thorns", "op": "add", "value": 0.1, "cap": 0.5, "about": "+10% thorns on the Keep"},
	"tithe": {"name": "Tithe", "rarity": "steel", "kind": "boon",
		"stat": "cash", "op": "mult", "value": 1.25, "about": "Cash ×1.25"},
	"scholar": {"name": "Scholar", "rarity": "steel", "kind": "boon",
		"stat": "coins", "op": "mult", "value": 1.2, "about": "Coins ×1.2"},
	"aegis": {"name": "Aegis", "rarity": "gilded", "kind": "boon",
		"stat": "armor", "op": "add", "value": 0.1, "cap": 0.15, "about": "+10% Keep armour, past its cap"},
	"second_wind": {"name": "Second Wind", "rarity": "gilded", "kind": "boon",
		"stat": "regen", "op": "mult", "value": 2.0, "about": "Keep regeneration ×2"},
	"overdrive": {"name": "Overdrive", "rarity": "gilded", "kind": "boon",
		"stat": "fire_rate", "op": "mult", "value": 1.25, "about": "Keep and towers fire 25% faster"},
	"phoenix": {"name": "Phoenix Keep", "rarity": "starforged", "kind": "boon", "unique": true,
		"stat": "", "about": "Once this run, the Keep rises again at half health"},
	# --- Works: the fortress itself
	"engineers": {"name": "Royal Engineers", "rarity": "steel", "kind": "work",
		"stat": "", "about": "Every tower gains 2 levels"},
	"free_walls": {"name": "Stone Levy", "rarity": "flint", "kind": "work",
		"stat": "", "about": "Builds every missing wall section for free"},
	"outposts": {"name": "Outposts", "rarity": "gilded", "kind": "work", "unique": true,
		"stat": "", "about": "4 tower foundations outside the walls"},
	"new_ring": {"name": "Expansion", "rarity": "gilded", "kind": "work",
		"stat": "", "about": "Opens the next ring for this run"},
}


static func rarity_of(id: String) -> String:
	return LIST[id]["rarity"]


## Three different cards that can do something in `b`, rarity rolled per card. A champion wave
## rolls with extra luck. Returns fewer than three only if almost nothing is left to offer.
static func pick_three(b: Battle, rng: RandomNumberGenerator, bonus_luck: float = 0.0) -> Array[String]:
	var out: Array[String] = []
	var tries := 0
	while out.size() < 3 and tries < 40:
		tries += 1
		var rarity := _roll_rarity(b.wave, rng, bonus_luck)
		var id := _pick_of(b, rng, rarity, out)
		if id != "":
			out.append(id)
	return out


static func _roll_rarity(wave: int, rng: RandomNumberGenerator, bonus_luck: float) -> String:
	var weights := {}
	var total := 0.0
	for r in RARITY_ORDER:
		var w: float = RARITIES[r]["weight"] + float(LUCK_PER_WAVE.get(r, 0.0)) * wave
		if r != "flint":
			w *= 1.0 + bonus_luck
		weights[r] = w
		total += w
	var roll := rng.randf() * total
	for r in RARITY_ORDER:
		roll -= weights[r]
		if roll <= 0.0:
			return r
	return "flint"


## A random eligible card of `rarity` (falling back to commoner rarities), not in `skip`.
static func _pick_of(b: Battle, rng: RandomNumberGenerator, rarity: String, skip: Array[String]) -> String:
	var at := RARITY_ORDER.find(rarity)
	while at >= 0:
		var pool: Array[String] = []
		for id in LIST:
			if LIST[id]["rarity"] == RARITY_ORDER[at] and not skip.has(id) and can_offer(b, id):
				pool.append(id)
		if not pool.is_empty():
			return pool[rng.randi() % pool.size()]
		at -= 1
	return ""


## False when the card would do nothing (or could not be taken again).
static func can_offer(b: Battle, id: String) -> bool:
	var c: Dictionary = LIST[id]
	if c.get("unique", false) and b.cards_taken.has(id):
		return false
	if c["kind"] == "surge" and b.surges.has(id):
		return false  # already running
	if c.has("cap") and b.mod_add(c["stat"]) + c["value"] > float(c["cap"]) + 0.0001:
		return false
	match id:
		"keen", "precision":
			return b.crit_chance() < Battle.CRIT_MAX
		"split":
			return b.multishot_chance() < Battle.CARD_CHANCE_MAX
		"ricochet":
			return b.bounce_chance() < Battle.CARD_CHANCE_MAX
		"gale":
			return b.push_chance() < Battle.CARD_CHANCE_MAX
		"mortar", "living_stone":
			return b.wall_regen() < Battle.WALL_REGEN_MAX
		"masons", "free_walls":
			if id == "free_walls":
				return b.missing_sections() > 0
			return b.walls[1].built
		"engineers":
			return b.tower_count() > 0
		"new_ring":
			return b.rings_unlocked < Defs.MAX_RING
		"bramble":
			return true
	return true
