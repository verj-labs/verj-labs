class_name Upgrades
extends RefCounted
## The cash upgrades bought during a run, by tab. Each has a price curve and an effect curve:
##   price(level) = base * growth^level
##   "mult": value = start * step^level          (compounds: damage, health ...)
##   "add":  value = start + step * level, capped (chances, flat bonuses ...)
## max is a level cap (0 = none). "unlock" (optional) is the price of the first level, which
## switches the feature on (thorns spikes the walls). "late" (optional) makes the last levels
## much dearer: the price is multiplied by exp(late * (level / max)^3), so the top of a long
## upgrade (wall regeneration to 10%) is a real goal. Values are read through Battle.stat(id).
## Capped upgrades stay capped: only cards (Cards) go past a cap. Critical chance is not an
## upgrade at all (see Battle.CRIT_BASE).
## Rule: every upgrade gets pricier faster than it gets stronger (and income upgrades much
## faster), so a run's power grows a little slower than the enemies and every run ends. How far
## it gets is set by research and the workshop, whose bonuses multiply (see docs/DECISIONS.md).

const TABS := ["Attack", "Defense", "Walls", "Towers", "Economy", "Powers"]

const LIST := {
	# --- Attack (the Keep's own shot; crits, multishot, bounce and pushback apply to every shot)
	"damage": {"tab": "Attack", "name": "Damage", "kind": "mult", "start": 10.0, "step": 1.1, "base": 6.0, "growth": 1.13, "max": 0},
	"rate": {"tab": "Attack", "name": "Fire rate", "kind": "add", "start": 1.2, "step": 0.04, "base": 10.0, "growth": 1.14, "max": 70},
	"range": {"tab": "Attack", "name": "Range", "kind": "add", "start": 58.0, "step": 1.5, "base": 12.0, "growth": 1.3, "max": 20},
	"crit_factor": {"tab": "Attack", "name": "Critical damage", "kind": "add", "start": 1.5, "step": 0.1, "base": 18.0, "growth": 1.12, "max": 0},
	"multishot": {"tab": "Attack", "name": "Multishot", "kind": "add", "start": 0.0, "step": 0.02, "base": 30.0, "growth": 1.13, "max": 40},
	"targets": {"tab": "Attack", "name": "Multishot targets", "kind": "add", "start": 1.0, "step": 1.0, "base": 60.0, "growth": 1.55, "max": 10},
	"bounce": {"tab": "Attack", "name": "Bounce", "kind": "add", "start": 0.0, "step": 0.02, "base": 30.0, "growth": 1.13, "max": 40},
	"push_chance": {"tab": "Attack", "name": "Pushback chance", "kind": "add", "start": 0.0, "step": 0.02, "base": 25.0, "growth": 1.13, "max": 40},
	"push_dist": {"tab": "Attack", "name": "Pushback distance", "kind": "add", "start": 2.0, "step": 0.75, "base": 25.0, "growth": 1.18, "max": 24},
	# --- Defense
	"health": {"tab": "Defense", "name": "Health", "kind": "mult", "start": 150.0, "step": 1.1, "base": 6.0, "growth": 1.13, "max": 0},
	"regen": {"tab": "Defense", "name": "Regeneration", "kind": "add", "start": 0.5, "step": 0.05, "base": 8.0, "growth": 1.13, "max": 70},
	"armor": {"tab": "Defense", "name": "Armour", "kind": "add", "start": 0.0, "step": 0.01, "base": 12.0, "growth": 1.1, "max": 75},
	"absolute": {"tab": "Defense", "name": "Absolute defense", "kind": "mult", "start": 1.0, "step": 1.1, "base": 20.0, "growth": 1.13, "max": 0},
	"thorns": {"tab": "Defense", "name": "Thorns", "kind": "add", "start": 0.0, "step": 0.02, "base": 25.0, "growth": 1.14, "max": 40, "unlock": 400.0},
	"lifesteal": {"tab": "Defense", "name": "Lifesteal", "kind": "add", "start": 0.0, "step": 0.001, "base": 30.0, "growth": 1.12, "max": 50},
	# --- Walls (sections are bought on the field; these improve every wall)
	"wall_regen": {"tab": "Walls", "name": "Wall regeneration", "kind": "add", "start": 0.001, "step": 0.001, "base": 20.0, "growth": 1.1, "max": 99, "late": 6.0},
	# --- Economy
	"bounty": {"tab": "Economy", "name": "Cash bounty", "kind": "mult", "start": 1.0, "step": 1.02, "base": 15.0, "growth": 1.16, "max": 0},
	"coin_bounty": {"tab": "Economy", "name": "Coin bounty", "kind": "add", "start": 1.0, "step": 0.04, "base": 25.0, "growth": 1.2, "max": 40},
	"wave_cash": {"tab": "Economy", "name": "Cash per wave", "kind": "mult", "start": 8.0, "step": 1.025, "base": 15.0, "growth": 1.16, "max": 0},
	"wave_coins": {"tab": "Economy", "name": "Coins per wave", "kind": "add", "start": 1.0, "step": 0.25, "base": 30.0, "growth": 1.2, "max": 40},
	"interest": {"tab": "Economy", "name": "Interest", "kind": "add", "start": 0.0, "step": 0.005, "base": 25.0, "growth": 1.2, "max": 10},
}


## What each upgrade does, for the info sheet (tap a card's name).
const ABOUT := {
	"damage": "How hard the Keep's own bolt hits. Compounds: every level is worth more than the last.",
	"rate": "Keep shots per second.",
	"range": "How far the Keep can reach. Enemies inside it are shot before they reach the walls.",
	"crit_factor": "How much a critical hit multiplies damage. Every shot has a 5% critical chance; cards add more.",
	"multishot": "Chance that a shot also fires at other enemies in reach. Cards can take it past 80%.",
	"targets": "How many extra enemies a multishot hits. Cards add up to 3 more.",
	"bounce": "Chance that a shot jumps on to the next enemy (up to 3 times).",
	"push_chance": "Chance that a shot knocks a ground enemy back (bosses less).",
	"push_dist": "How far pushback throws an enemy.",
	"health": "The Keep's health. The run ends when it falls.",
	"regen": "Share of the Keep's health it heals every second.",
	"armor": "Share of every hit on the Keep that is blocked.",
	"absolute": "A flat amount of damage per second blocked before armour (rings with the add-on too).",
	"thorns": "Raiders hitting the Keep (or a wall with the add-on) take this share of their damage back.",
	"lifesteal": "The Keep heals this share of the damage its own shots deal.",
	"wall_regen": "Share of a wall section's health it mends every second. Broken sections regrow too.",
	"bounty": "Cash from every kill.",
	"coin_bounty": "Coins from every kill.",
	"wave_cash": "Cash paid at the start of every wave.",
	"wave_coins": "Coins paid at the start of every wave.",
	"interest": "At each wave, your unspent cash earns this share (up to a limit).",
}


static func ids_in(tab: String) -> Array[String]:
	var out: Array[String] = []
	for id in LIST:
		if LIST[id]["tab"] == tab:
			out.append(id)
	return out


static func value(id: String, level: int) -> float:
	var u: Dictionary = LIST[id]
	if u["kind"] == "mult":
		return u["start"] * pow(u["step"], level)
	return u["start"] + u["step"] * level


## Price of the next level. `bought` is the levels bought this run (research-given levels do
## not raise prices); `level` is the current level counting those, for the "late" climb.
static func price(id: String, bought: int, level: int = -1) -> float:
	var u: Dictionary = LIST[id]
	if level < 0:
		level = bought
	if level == 0 and u.has("unlock"):
		return u["unlock"]  # the first level unlocks the feature and costs much more
	var p: float = u["base"] * pow(u["growth"], bought)
	if u.has("late") and int(u["max"]) > 0:
		p *= exp(float(u["late"]) * pow(float(level) / float(u["max"]), 3.0))
	return p


static func maxed(id: String, level: int) -> bool:
	var cap: int = LIST[id]["max"]
	return cap > 0 and level >= cap


## How a value reads on a card.
static func show(id: String, v: float) -> String:
	match id:
		"rate": return "%.2f/s" % v
		"range", "push_dist": return "%.1f" % v
		"crit_factor": return "×%.2f" % v
		"multishot", "bounce", "push_chance", "armor", "lifesteal", "interest": return Num.pct(v)
		"targets": return "+%d" % int(v)
		"thorns": return Num.pct(v) + " back"
		"regen": return Num.pct(v / 100.0) + "/s"
		"wall_regen": return ("%.1f%%" % (v * 100.0)) + "/s"
		"bounty", "coin_bounty": return "×%.2f" % v
		"wave_coins": return "%.2f coins" % v
		"absolute": return Num.fmt(v) + "/s"
		"wave_cash": return Num.cash(v)
	return Num.fmt(v)


# --- Enemy scaling ------------------------------------------------------------------------------
## Health multiplier at a wave: steeper for the first waves, then about +3.6% a wave, so the
## numbers reach ~1e17 at wave 1,000 (fine for floats; the HUD prints them with suffixes).
## The late growth has to beat what a run can buy by a clear margin (about 2% a wave): then each
## doubling of power brought in from the workshop and labs is worth a steady ~35 waves, instead
## of a cliff where surviving wave 25 means surviving wave 800. `siege` (research) slows it.

const SCALE_A := 1.0
const SCALE_B := 20.0
const SCALE_C := 0.035


static func enemy_scale(wave: int, siege: float = 0.0) -> float:
	var w := float(maxi(wave - 1, 0))
	return exp(SCALE_A * log(1.0 + w / SCALE_B) + SCALE_C * (1.0 - siege) * w)


## Cash per kill grows much slower than health, so a run's power falls behind steadily.
static func cash_scale(wave: int, siege: float = 0.0) -> float:
	return pow(enemy_scale(wave, siege), 0.45)


## Enemy damage grows slower still: your defences are about outlasting them, not one-shots.
static func dps_scale(wave: int, siege: float = 0.0) -> float:
	return pow(enemy_scale(wave, siege), 0.97)
