class_name MenuScreen
extends Control
## Title screen: the Keep on its hill against a sunset, the tier picker, Continue, Defend and
## Upgrades. Every tier has its own sky (golden sunset, pink dusk, a red storm, twilight,
## aurora ...) and the scene blends into the new one when the tier changes, so a higher tier
## feels like a harder place before the first raider shows up.
##
## The scene is drawn in code on four full-screen layers, back to front: the sky and sun (only
## redrawn when the palette or layout changes), the moving sky (stars, aurora, clouds, birds,
## lightning), the land (hills and enemy camps, redrawn like the sky) and the moving front
## (campfires, the Keep, fireflies, snow or ash). Only the two moving layers redraw every frame.

signal play(tier: int)
signal research
signal resume  ## Continue the run saved in Profile.data.saved_run (main.gd starts it)

const BLEND_SECONDS := 0.5
const KEEP_SCALE := 6.4  ## px per field unit for the Keep and its towers
const TOWER_OFFSET := 150.0
## Where enemy camps stand on the middle hills (fractions of the width); tier N shows N - 1.
const CAMPS := [0.07, 0.93, 0.18, 0.82, 0.03, 0.97, 0.27, 0.73, 0.12]
const CLOUD_PUFFS := [Vector3(-30, 4, 18), Vector3(-10, -8, 23), Vector3(14, -4, 20), Vector3(33, 6, 15), Vector3(0, 8, 21)]

## One look per tier. Colours: sky top/mid/low, sun (or moon), its glow, clouds and their lit
## undersides, hills far/mid/near, the rim light along the hill tops, and `tint` for the Keep.
## Numbers 0..1 switch features on: moon, eclipse, stars, aurora, birds, fireflies, storm
## (lightning), snow, ash, shooting (stars). sun_x is a share of the width, sun_h how high the
## sun stands above the horizon (px), sun_r its radius.
const LOOKS := [
	{"name": "Golden sunset", "top": "#4b3a8f", "mid": "#f2785c", "low": "#ffd77a", "sun": "#fff1a8", "glow": "#ffcf5a",
		"cloud": "#e58aa3", "lit": "#ffe4a0", "far": "#b07a9e", "hill": "#6f8f5a", "near": "#4f9a45", "rim": "#ffe08a", "tint": "#fff4e6",
		"sun_x": 0.8, "sun_h": 92.0, "sun_r": 48.0, "birds": 1.0, "fireflies": 0.2},
	{"name": "Rose dusk", "top": "#35307a", "mid": "#e86aa0", "low": "#ffc1a8", "sun": "#ffe2c6", "glow": "#ff9ac0",
		"cloud": "#b67ab8", "lit": "#ffd0c8", "far": "#8e6aa8", "hill": "#5d7a6a", "near": "#3f8448", "rim": "#ffc6d8", "tint": "#ffe8ee",
		"sun_x": 0.26, "sun_h": 22.0, "sun_r": 42.0, "stars": 0.25, "birds": 0.6, "fireflies": 0.5},
	{"name": "Red storm", "top": "#24121e", "mid": "#8e2a34", "low": "#ff7a3a", "sun": "#ffb070", "glow": "#ff6a3a",
		"cloud": "#4a2a38", "lit": "#ff8a5a", "far": "#5a2a36", "hill": "#3e3a34", "near": "#3c5c36", "rim": "#ff8a4a", "tint": "#ffd8c4",
		"sun_x": 0.66, "sun_h": 16.0, "sun_r": 54.0, "birds": 0.35, "storm": 1.0, "ash": 0.3},
	{"name": "Twilight", "top": "#0f1a4e", "mid": "#3d56b0", "low": "#f4a46e", "sun": "#ffd9a0", "glow": "#ffb37a",
		"cloud": "#5a68b0", "lit": "#f6b08a", "far": "#3b4486", "hill": "#2f4a62", "near": "#2c6a4a", "rim": "#f4b07a", "tint": "#d8dcf4",
		"sun_x": 0.2, "sun_h": 4.0, "sun_r": 44.0, "stars": 0.7, "fireflies": 0.7, "shooting": 0.3},
	{"name": "Aurora", "top": "#050b26", "mid": "#102a52", "low": "#245a6a", "sun": "#eef6ff", "glow": "#bfe6ff",
		"cloud": "#1c3456", "lit": "#4a7aa0", "far": "#13284a", "hill": "#12303e", "near": "#1d4a3c", "rim": "#7fe0c8", "tint": "#a8c0dc",
		"sun_x": 0.83, "sun_h": 165.0, "sun_r": 30.0, "moon": 1.0, "stars": 1.0, "aurora": 1.0, "fireflies": 1.0},
	{"name": "Ember wastes", "top": "#22091a", "mid": "#6a1a26", "low": "#ff5a1a", "sun": "#ffcc70", "glow": "#ff6a1a",
		"cloud": "#3a1a22", "lit": "#ff6a2a", "far": "#4a1a20", "hill": "#36201e", "near": "#46402c", "rim": "#ff7a2a", "tint": "#ffc8a8",
		"sun_x": 0.24, "sun_h": 30.0, "sun_r": 58.0, "ash": 1.0, "storm": 0.3},
	{"name": "Frost dusk", "top": "#2a3570", "mid": "#8da8dc", "low": "#ffd2e0", "sun": "#fff4e8", "glow": "#ffd8ec",
		"cloud": "#c8d4f4", "lit": "#ffe4f0", "far": "#9aa8d8", "hill": "#7a8cb8", "near": "#a9bfd8", "rim": "#ffffff", "tint": "#eef2ff",
		"sun_x": 0.7, "sun_h": 34.0, "sun_r": 40.0, "stars": 0.3, "snow": 1.0},
	{"name": "Blood moon", "top": "#0e030a", "mid": "#3a0a18", "low": "#8a1a26", "sun": "#ff5a4a", "glow": "#ff3a3a",
		"cloud": "#2a0a14", "lit": "#a02a30", "far": "#2a0a14", "hill": "#22101a", "near": "#2e2c24", "rim": "#ff4a4a", "tint": "#d8a0a0",
		"sun_x": 0.17, "sun_h": 160.0, "sun_r": 40.0, "moon": 1.0, "stars": 0.5, "ash": 0.4, "storm": 0.5},
	{"name": "Eclipse", "top": "#04040e", "mid": "#1e143e", "low": "#e0782a", "sun": "#ffd070", "glow": "#ffb040",
		"cloud": "#141030", "lit": "#c06a30", "far": "#1a1230", "hill": "#18142a", "near": "#24322a", "rim": "#ffb04a", "tint": "#c8b8c8",
		"sun_x": 0.8, "sun_h": 170.0, "sun_r": 40.0, "eclipse": 1.0, "stars": 0.8, "shooting": 0.5},
	{"name": "Starfall", "top": "#020210", "mid": "#1a0f4a", "low": "#6a2fa0", "sun": "#f0e8ff", "glow": "#d0b0ff",
		"cloud": "#201850", "lit": "#8a5ad0", "far": "#1c1440", "hill": "#181232", "near": "#26284c", "rim": "#c08aff", "tint": "#c0b8e8",
		"sun_x": 0.17, "sun_h": 165.0, "sun_r": 34.0, "moon": 1.0, "stars": 1.0, "aurora": 0.6, "shooting": 1.0, "fireflies": 0.6},
]
const FEATURES := ["sun_x", "sun_h", "sun_r", "moon", "eclipse", "stars", "aurora", "birds", "fireflies", "storm", "snow", "ash", "shooting"]

var _tier := 1
var _tier_label: Label
var _best_label: Label
var _coins_label: Label
var _lab_label: Label
var _missions_button: Button
var _gems_label: Label
var _time := 0.0
var _glow: Texture2D

# --- the scene ---
var _stage: Control  ## an empty slot in the layout where the Keep stands
var _back: Control  ## sky gradient and sun
var _sky_live: Control  ## stars, aurora, clouds, birds, lightning, shooting stars
var _land: Control  ## hills and enemy camps
var _front: Control  ## campfires, the Keep and towers, fireflies, snow and ash
var _look := {}  ## the palette being shown (blended)
var _from := {}
var _to := {}
var _blend := 1.0
var _camps := 0.0  ## enemy camps shown (blends with the tier)
var _foot := Vector2.ZERO  ## where the Keep stands, in scene pixels
var _horizon := 0.0
var _stars: Array[Vector4] = []  ## x share, y share, radius, phase
var _clouds: Array[Vector4] = []  ## x px, y share, scale, speed
var _birds: Array[Vector3] = []  ## x px, y share, speed
var _flies: Array[Vector4] = []  ## x share, y offset, phase, speed
var _flakes: Array[Vector3] = []  ## x px, y px, speed
var _ribbon := PackedVector2Array()  ## reused for aurora ribbons
var _flash := 0.0
var _bolt := PackedVector2Array()
var _next_bolt := 3.0
var _shooter := Vector4(0, 0, -1, 0)  ## x, y, age (< 0 = none), unused
var _next_shooter := 2.0
var _rng := RandomNumberGenerator.new()


func _init() -> void:
	set_anchors_preset(Control.PRESET_FULL_RECT)


func _ready() -> void:
	_tier = Profile.data.unlocked_tier
	_glow = FieldFx.soft_disc()
	_rng.seed = 7
	_seed_scene()
	_to = _palette(_tier)
	_look = _to
	_camps = _tier - 1
	_back = _layer(_draw_back)
	_sky_live = _layer(_draw_sky_live)
	_land = _layer(_draw_land)
	_front = _layer(_draw_front)
	var margin := SafeMargin.new(24)
	add_child(margin)
	var col := Kit.vbox(14)
	margin.add_child(col)

	var top := Kit.hbox(8)
	var gear := Kit.button("Settings", Kit.Btn.SECONDARY, 20, 50)
	gear.pressed.connect(_open_settings)
	top.add_child(gear)
	var bestiary := Kit.button("Enemies", Kit.Btn.SECONDARY, 20, 50)
	bestiary.pressed.connect(_open_bestiary)
	top.add_child(bestiary)
	top.add_child(Kit.spacer(true))
	var gem_pill: Array = Kit.pill("gem", Pal.ARCANE)
	_gems_label = gem_pill[1]
	top.add_child(gem_pill[0])
	var pill: Array = Kit.pill("coin", Pal.GOLD)
	_coins_label = pill[1]
	top.add_child(pill[0])
	col.add_child(top)

	col.add_child(Kit.spacer())
	col.add_child(Kit.heading("Flintkeep", 84, Pal.GOLD))
	col.add_child(Kit.label("Hold the Keep. Build your castle.", 22, Pal.WHITE, Fonts.bold(), HORIZONTAL_ALIGNMENT_CENTER, true))
	_stage = Control.new()
	_stage.custom_minimum_size = Vector2(0, 290)
	_stage.mouse_filter = Control.MOUSE_FILTER_IGNORE
	col.add_child(_stage)

	var picker := Kit.hbox(10)
	var prev := Kit.button("<", Kit.Btn.SECONDARY, 30, 64)
	prev.custom_minimum_size.x = 72
	prev.pressed.connect(_change_tier.bind(-1))
	picker.add_child(prev)
	_tier_label = Kit.heading("", 38, Pal.WHITE)
	_tier_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	picker.add_child(_tier_label)
	var next := Kit.button(">", Kit.Btn.SECONDARY, 30, 64)
	next.custom_minimum_size.x = 72
	next.pressed.connect(_change_tier.bind(1))
	picker.add_child(next)
	col.add_child(picker)
	_best_label = Kit.label("", 19, Pal.WHITE, Fonts.bold(), HORIZONTAL_ALIGNMENT_CENTER, true)
	# Always two lines tall, so the buttons below never move when the tier changes.
	_best_label.custom_minimum_size.y = ceilf(Fonts.bold().get_height(19) * 2.0) + 4.0
	col.add_child(_best_label)

	var run := _saved_run()
	if not run.is_empty():
		var cont := Kit.button("Continue  ·  Tier %d  ·  Wave %d" % [int(run.get("tier", 1)), int(run.get("wave", 1))], Kit.Btn.PRIMARY, 30, 80)
		cont.pressed.connect(func() -> void: resume.emit())
		col.add_child(cont)
	var play_button := Kit.button("Defend!", Kit.Btn.BUY, 44 if run.is_empty() else 36, 92 if run.is_empty() else 78)
	play_button.pressed.connect(_on_defend)
	col.add_child(play_button)
	var row := Kit.hbox(12)
	var research_button := Kit.button("Upgrades", Kit.Btn.PRIMARY, 28, 74)
	research_button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	research_button.pressed.connect(func() -> void: research.emit())
	row.add_child(research_button)
	_missions_button = Kit.button("Missions", Kit.Btn.SECONDARY, 28, 74)
	_missions_button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_missions_button.pressed.connect(_open_missions)
	row.add_child(_missions_button)
	col.add_child(row)
	_lab_label = Kit.label("", 18, Pal.WHITE, Fonts.bold(), HORIZONTAL_ALIGNMENT_CENTER, true)
	col.add_child(_lab_label)
	col.add_child(Kit.spacer())
	Profile.changed.connect(_refresh)
	_refresh()
	if Profile.offline_pending >= 1.0:
		_show_offline.call_deferred()


func _exit_tree() -> void:
	if Profile.changed.is_connected(_refresh):
		Profile.changed.disconnect(_refresh)


## The run waiting to be continued ({} when there is none, or before saves knew about runs).
func _saved_run() -> Dictionary:
	var run: Variant = Profile.data.get("saved_run") if "saved_run" in Profile.data else null
	return run if run is Dictionary else {}


## Defend starts a new run; with a saved run waiting, ask first, since it would be lost.
func _on_defend() -> void:
	var run := _saved_run()
	if run.is_empty():
		play.emit(_tier)
		return
	var holder := [null]
	var body := Kit.vbox(14)
	body.add_child(Kit.heading("Abandon the saved run?", 34, Pal.WHITE))
	body.add_child(Kit.para("Tier %d, wave %d will be lost. Coins it earned are already yours." % [int(run.get("tier", 1)), int(run.get("wave", 1))],
		19, Pal.WHITE, Fonts.bold(), HORIZONTAL_ALIGNMENT_CENTER, true))
	var buttons := Kit.hbox(10)
	var cancel := Kit.button("Cancel", Kit.Btn.SECONDARY, 26, 66)
	cancel.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	cancel.pressed.connect(func() -> void: holder[0].queue_free())
	buttons.add_child(cancel)
	var abandon := Kit.button("Abandon", Kit.Btn.DANGER, 26, 66)
	abandon.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	abandon.pressed.connect(func() -> void:
		Profile.data.set("saved_run", {})
		Profile.save_game()
		holder[0].queue_free()
		play.emit(_tier))
	buttons.add_child(abandon)
	body.add_child(buttons)
	holder[0] = Kit.modal(self, body)


func _process(delta: float) -> void:
	_time += delta
	_lab_label.text = _lab_text()
	_animate(delta)
	var keep_at := _stage.get_global_rect().position - get_global_rect().position
	var foot := keep_at + Vector2(_stage.size.x / 2.0, _stage.size.y - 34.0)
	var static_dirty := false
	if foot != _foot:
		_foot = foot
		_horizon = foot.y - 40.0
		static_dirty = true
	if _blend < 1.0:
		_blend = minf(_blend + delta / BLEND_SECONDS, 1.0)
		var t := ease(_blend, -2.0)  # ease in and out
		_look = _mix(_from, _to, t)
		_camps = lerpf(_camps, _tier - 1.0, t)
		if _blend >= 1.0:
			_look = _to
			_camps = _tier - 1.0
		static_dirty = true
	if static_dirty:
		_back.queue_redraw()
		_land.queue_redraw()
	_sky_live.queue_redraw()
	_front.queue_redraw()


func _show_offline() -> void:
	var body := Kit.vbox(14)
	body.add_child(Kit.heading("Welcome back!", 42, Pal.WHITE))
	body.add_child(Kit.label("While you were away, your garrison collected tolls.", 20, Pal.WHITE, Fonts.bold(), HORIZONTAL_ALIGNMENT_CENTER, true))
	var card := Kit.panel_container(Kit.card())
	var row := Kit.hbox(10)
	row.alignment = BoxContainer.ALIGNMENT_CENTER
	row.add_child(Kit.icon("coin", 44))
	row.add_child(Kit.label("+" + Num.fmt(Profile.offline_pending), 40, Color("#b7791f"), Fonts.heading()))
	card.add_child(row)
	body.add_child(card)
	var holder := [null]
	var collect := Kit.button("Collect", Kit.Btn.BUY, 30, 70)
	collect.pressed.connect(func() -> void:
		Profile.collect_offline()
		Sfx.play("coin", 0.0)
		holder[0].queue_free()
		_refresh())
	body.add_child(collect)
	holder[0] = Kit.modal(self, body)


func _open_missions() -> void:
	var holder := [null]
	holder[0] = Kit.modal(self, MissionsPanel.build(func() -> void:
		holder[0].queue_free()
		_refresh()), 480)


func _open_bestiary() -> void:
	var holder := [null]
	holder[0] = Kit.modal(self, BestiaryPanel.build(func() -> void: holder[0].queue_free()), 490)


func _open_settings() -> void:
	var holder := [null]
	holder[0] = Kit.modal(self, SettingsPanel.build(func() -> void:
		holder[0].queue_free()
		_tier = clampi(_tier, 1, Profile.data.unlocked_tier)
		_refresh()))


func _change_tier(step: int) -> void:
	_tier = clampi(_tier + step, 1, Profile.data.unlocked_tier)
	_refresh()


func _refresh() -> void:
	_coins_label.text = Num.fmt(Profile.data.coins)
	_gems_label.text = str(Profile.data.gems)
	Profile.data.refresh_missions(Missions.today())
	var ready := Profile.data.claimable()
	_missions_button.text = "Missions (%d)" % ready if ready > 0 else "Missions"
	Kit.style_button(_missions_button, Kit.Btn.BUY if ready > 0 else Kit.Btn.SECONDARY, 28)
	_tier_label.text = "Tier %d" % _tier
	var best := Profile.data.best(_tier)
	var line := "Best wave %d   ·   coins ×%.2f" % [best, Defs.tier_coin_mult(_tier)]
	if _tier == Profile.data.unlocked_tier and _tier < Defs.MAX_TIER:
		line += "\nReach wave %d to unlock tier %d" % [Defs.TIER_UNLOCK_WAVE, _tier + 1]
	else:
		line += "\n%s  ·  enemies ×%s health" % [LOOKS[clampi(_tier, 1, LOOKS.size()) - 1]["name"], Num.fmt(Defs.tier_enemy_mult(_tier))]
	_best_label.text = line
	_set_tier_look(_tier)


func _lab_text() -> String:
	var busy := 0
	var soonest := INF
	for i in Profile.data.labs.size():
		if Profile.data.labs[i]["id"] != "":
			busy += 1
			soonest = minf(soonest, Profile.data.seconds_left(i, Profile.now()))
	if busy == 0:
		return "Your labs are idle: start some research"
	return "%d of %d labs working  ·  next done in %s" % [busy, Profile.data.labs.size(), Num.duration(soonest).to_lower()]


# --- Palette ----------------------------------------------------------------------------------

## The look of `tier` as colours and numbers (missing features are 0).
static func _palette(tier: int) -> Dictionary:
	var src: Dictionary = LOOKS[clampi(tier, 1, LOOKS.size()) - 1]
	var out := {}
	for key in src:
		var v: Variant = src[key]
		if key == "name":
			continue
		out[key] = Color(v) if v is String else float(v)
	for key in FEATURES:
		if not out.has(key):
			out[key] = 0.0
	return out


static func _mix(a: Dictionary, b: Dictionary, t: float) -> Dictionary:
	var out := {}
	for key in b:
		var x: Variant = a.get(key, b[key])
		if b[key] is Color:
			out[key] = (x as Color).lerp(b[key], t)
		else:
			out[key] = lerpf(float(x), float(b[key]), t)
	return out


## Starts blending towards `tier`'s look (from wherever the blend is now).
func _set_tier_look(tier: int) -> void:
	var target := _palette(tier)
	if target == _to:
		return
	_from = _look
	_to = target
	_blend = 0.0


func _c(key: String) -> Color:
	return _look[key]


func _f(key: String) -> float:
	return _look[key]


# --- Scene setup and motion -------------------------------------------------------------------

func _layer(draw_fn: Callable) -> Control:
	var c := Control.new()
	c.set_anchors_preset(Control.PRESET_FULL_RECT)
	c.mouse_filter = Control.MOUSE_FILTER_IGNORE
	c.texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	c.draw.connect(draw_fn)
	add_child(c)
	return c


## Scatters the stars, clouds, birds, fireflies and flakes once; they only move afterwards.
func _seed_scene() -> void:
	for i in 80:
		_stars.append(Vector4(_rng.randf(), pow(_rng.randf(), 1.4), _rng.randf_range(0.8, 2.2), _rng.randf() * TAU))
	for i in 5:
		_clouds.append(Vector4(_rng.randf_range(0.0, 600.0), _rng.randf_range(0.3, 0.62), _rng.randf_range(0.6, 1.1), _rng.randf_range(5.0, 11.0)))
	for i in 4:
		_birds.append(Vector3(_rng.randf_range(0.0, 600.0), _rng.randf_range(0.35, 0.6), _rng.randf_range(16.0, 26.0)))
	for i in 26:
		_flies.append(Vector4(_rng.randf(), _rng.randf_range(-60.0, 160.0), _rng.randf() * TAU, _rng.randf_range(0.3, 0.8)))
	for i in 60:
		_flakes.append(Vector3(_rng.randf_range(0.0, 600.0), _rng.randf_range(0.0, 1200.0), _rng.randf_range(0.6, 1.4)))


func _animate(delta: float) -> void:
	var w := size.x
	for i in _clouds.size():
		var c := _clouds[i]
		c.x += c.w * delta
		if c.x > w + 90.0:
			c.x = -90.0
		_clouds[i] = c
	for i in _birds.size():
		var b := _birds[i]
		b.x += b.z * delta
		if b.x > w + 40.0:
			b.x = -40.0 - _rng.randf() * 200.0
		_birds[i] = b
	var falling := _f("snow") > 0.01
	var rising := _f("ash") > 0.01
	if falling or rising:
		for i in _flakes.size():
			var p := _flakes[i]
			if falling:
				p.y += 34.0 * p.z * delta
				p.x += sin(_time * 0.8 + i) * 10.0 * delta
			else:
				p.y -= 26.0 * p.z * delta
				p.x += sin(_time * 1.3 + i) * 8.0 * delta
			if p.y > size.y + 10.0:
				p.y = -10.0
			elif p.y < -10.0:
				p.y = size.y + 10.0
			_flakes[i] = p
	_flash = maxf(_flash - delta * 3.0, 0.0)
	if _f("storm") > 0.2:
		_next_bolt -= delta
		if _next_bolt <= 0.0:
			_next_bolt = _rng.randf_range(2.5, 6.0) / _f("storm")
			_strike()
	if _f("shooting") > 0.05:
		if _shooter.z >= 0.0:
			_shooter.z += delta
			if _shooter.z > 0.8:
				_shooter.z = -1.0
		else:
			_next_shooter -= delta
			if _next_shooter <= 0.0:
				_next_shooter = _rng.randf_range(1.5, 4.0) / _f("shooting")
				_shooter = Vector4(_rng.randf_range(0.1, 0.8) * w, _rng.randf_range(0.05, 0.35) * maxf(_horizon - 120.0, 60.0), 0.0, 0.0)


## A lightning bolt from the clouds to the far hills, away from the Keep.
func _strike() -> void:
	_flash = 1.0
	var side := -1.0 if _rng.randf() < 0.5 else 1.0
	var x := size.x * (0.5 + side * _rng.randf_range(0.22, 0.45))
	var y := _rng.randf_range(20.0, 60.0)
	_bolt.clear()
	_bolt.append(Vector2(x, y))
	var bottom := _horizon - 50.0
	while y < bottom:
		y = minf(y + _rng.randf_range(14.0, 26.0), bottom)
		x += _rng.randf_range(-12.0, 12.0)
		_bolt.append(Vector2(x, y))


# --- Drawing ------------------------------------------------------------------------------------

## Sky gradient and the sun, moon or eclipse (behind everything, so the hills hide its foot).
func _draw_back() -> void:
	var w := size.x
	var h := size.y
	var mid_y := _horizon * 0.55
	_back.draw_polygon(PackedVector2Array([Vector2(0, 0), Vector2(w, 0), Vector2(w, mid_y), Vector2(0, mid_y)]),
		PackedColorArray([_c("top"), _c("top"), _c("mid"), _c("mid")]))
	_back.draw_polygon(PackedVector2Array([Vector2(0, mid_y), Vector2(w, mid_y), Vector2(w, _horizon), Vector2(0, _horizon)]),
		PackedColorArray([_c("mid"), _c("mid"), _c("low"), _c("low")]))
	_back.draw_rect(Rect2(0, _horizon, w, h - _horizon), _c("low"))
	var at := Vector2(w * _f("sun_x"), _horizon - _f("sun_h"))
	var r := _f("sun_r")
	var glow := _c("glow")
	_back.draw_texture_rect(_glow, Rect2(at - Vector2.ONE * r * 4.5, Vector2.ONE * r * 9.0), false, Color(glow, 0.5))
	_back.draw_texture_rect(_glow, Rect2(at - Vector2.ONE * r * 2.2, Vector2.ONE * r * 4.4), false, Color(glow, 0.7))
	_back.draw_circle(at, r * 1.12, Color(_c("sun"), 0.35), true, -1.0, true)
	_back.draw_circle(at, r, _c("sun"), true, -1.0, true)
	var moon := _f("moon")
	if moon > 0.01:  # craters, fading in with the moon
		var crater := Color(_c("sun").darkened(0.18), moon * 0.8)
		_back.draw_circle(at + Vector2(-r * 0.3, -r * 0.2), r * 0.22, crater, true, -1.0, true)
		_back.draw_circle(at + Vector2(r * 0.35, r * 0.1), r * 0.16, crater, true, -1.0, true)
		_back.draw_circle(at + Vector2(-r * 0.05, r * 0.45), r * 0.12, crater, true, -1.0, true)
	var eclipse := _f("eclipse")
	if eclipse > 0.01:  # the moon slides over the sun, leaving a burning ring
		_back.draw_circle(at + Vector2(r * 0.06, -r * 0.04) * (1.0 - eclipse) * 8.0, r * 0.9, Color(_c("top").darkened(0.4), eclipse), true, -1.0, true)


## What moves in the sky: stars, aurora, a shooting star, clouds, birds and lightning.
func _draw_sky_live() -> void:
	var w := size.x
	var sky_h := maxf(_horizon - 110.0, 60.0)
	var stars := _f("stars")
	if stars > 0.01:
		for s in _stars:
			var twinkle := 0.55 + 0.45 * sin(_time * 1.7 + s.w)
			_sky_live.draw_circle(Vector2(s.x * w, s.y * sky_h), s.z, Color(1, 1, 0.95, stars * twinkle), true, -1.0, true)
	var aurora := _f("aurora")
	if aurora > 0.01:
		_draw_aurora(aurora, w, sky_h)
	if _shooter.z >= 0.0:
		var head := Vector2(_shooter.x, _shooter.y) + Vector2(220.0, 90.0) * _shooter.z
		var fade := 1.0 - _shooter.z / 0.8
		_sky_live.draw_line(head - Vector2(70.0, 28.0), head, Color(1, 1, 1, 0.15 * fade), 4.0, true)
		_sky_live.draw_line(head - Vector2(36.0, 14.0), head, Color(1, 1, 1, 0.8 * fade), 2.0, true)
	if _flash > 0.0:
		_sky_live.draw_rect(Rect2(0, 0, w, _horizon), Color(1, 0.95, 0.9, 0.22 * _flash))
		if _bolt.size() > 1:
			_sky_live.draw_polyline(_bolt, Color(1, 0.9, 0.7, 0.35 * _flash), 7.0, true)
			_sky_live.draw_polyline(_bolt, Color(1, 1, 1, _flash), 2.5, true)
	for c in _clouds:
		_draw_cloud(Vector2(c.x, c.y * sky_h + 20.0), c.z)
	var birds := _f("birds")
	if birds > 0.01:
		for b in _birds:
			var at := Vector2(b.x, b.y * sky_h + sin(_time * 1.3 + b.z) * 6.0)
			var flap := sin(_time * 9.0 + b.z) * 4.0
			var ink := Color(Pal.INK, 0.8 * birds)
			_sky_live.draw_line(at, at + Vector2(-11.0, -5.0 - flap), ink, 3.0, true)
			_sky_live.draw_line(at, at + Vector2(11.0, -5.0 - flap), ink, 3.0, true)


func _draw_aurora(amount: float, w: float, sky_h: float) -> void:
	var count := int(w / 20.0) + 2
	if _ribbon.size() != count:
		_ribbon.resize(count)
	var colors := [Color("#6af5c0"), Color("#7ab8ff"), Color("#c08aff")]
	for k in 3:
		var base := sky_h * (0.1 + 0.11 * k)
		for i in count:
			var x := i * 20.0
			_ribbon[i] = Vector2(x, base + 20.0 * sin(0.011 * x + _time * 0.5 + k * 1.7) + 9.0 * sin(0.03 * x - _time * 0.35 + k))
		var c: Color = colors[k]
		_sky_live.draw_polyline(_ribbon, Color(c, 0.06 * amount), 46.0, true)
		_sky_live.draw_polyline(_ribbon, Color(c, 0.12 * amount), 20.0, true)
		_sky_live.draw_polyline(_ribbon, Color(c, 0.22 * amount), 4.0, true)


## A puffy cloud, its underside lit by the low sun.
func _draw_cloud(at: Vector2, s: float) -> void:
	var lit := _c("lit")
	var body := _c("cloud")
	for p in CLOUD_PUFFS:
		_sky_live.draw_circle(at + Vector2(p.x, p.y + 4.0) * s, p.z * s, Color(lit, 0.9), true, -1.0, true)
	for p in CLOUD_PUFFS:
		_sky_live.draw_circle(at + Vector2(p.x, p.y - 1.5) * s, p.z * s * 0.95, Color(body, 0.95), true, -1.0, true)


static func _far_y(x: float, horizon: float) -> float:
	return horizon - 66.0 + 20.0 * sin(0.011 * x + 1.3) + 10.0 * sin(0.029 * x + 0.4)


static func _mid_y(x: float, horizon: float) -> float:
	return horizon - 16.0 + 14.0 * sin(0.016 * x + 2.1) + 7.0 * sin(0.041 * x)


## The Keep's hill: a broad mound with its top right under the Keep.
func _near_y(x: float) -> float:
	var dx := (x - _foot.x) / maxf(size.x * 0.55, 1.0)
	return _foot.y + 4.0 + 110.0 * dx * dx + 5.0 * sin(0.03 * x)


## Three ranges of hills (far ones fading into the haze) and the enemy camps on the middle one.
func _draw_land() -> void:
	var w := size.x
	var h := size.y
	var low := _c("low")
	var far := PackedVector2Array()
	var mid := PackedVector2Array()
	var near := PackedVector2Array()
	var x := 0.0
	while x <= w + 12.0:
		far.append(Vector2(x, _far_y(x, _horizon)))
		mid.append(Vector2(x, _mid_y(x, _horizon)))
		near.append(Vector2(x, _near_y(x)))
		x += 12.0
	_fill_hill(far, _c("far").lerp(low, 0.25), _c("far").lerp(low, 0.45), h)
	_land.draw_polyline(far, Color(_c("rim"), 0.25), 2.0, true)
	_fill_hill(mid, _c("hill"), _c("hill").darkened(0.3), h)
	_land.draw_polyline(_shifted(mid, 2.5), Color(_c("rim"), 0.45), 3.0, true)
	_land.draw_polyline(mid, Color(Pal.INK, 0.5), 2.0, true)
	for i in mini(ceili(_camps), CAMPS.size()):
		var share := clampf(_camps - i, 0.0, 1.0)
		var cx: float = CAMPS[i] * w
		_draw_tent(Vector2(cx, _mid_y(cx, _horizon) + 3.0), share, i)
	_fill_hill(near, _c("near"), _c("near").darkened(0.55), h)
	_land.draw_polyline(_shifted(near, 3.0), Color(_c("rim"), 0.75), 4.0, true)
	_land.draw_polyline(near, Pal.INK, 3.0, true)
	# the sandy courtyard the Keep stands on
	_land.draw_texture_rect(_glow, Rect2(_foot - Vector2(190, 30), Vector2(380, 64)), false, Color(Pal.SAND.lerp(_c("tint"), 0.4), 0.85))


func _fill_hill(top: PackedVector2Array, color: Color, bottom_color: Color, h: float) -> void:
	var points := top.duplicate()
	var colors := PackedColorArray()
	colors.resize(points.size())
	colors.fill(color)
	points.append(Vector2(top[top.size() - 1].x, h))
	points.append(Vector2(top[0].x, h))
	colors.append(bottom_color)
	colors.append(bottom_color)
	_land.draw_polygon(points, colors)


static func _shifted(line: PackedVector2Array, dy: float) -> PackedVector2Array:
	var out := line.duplicate()
	for i in out.size():
		out[i].y += dy
	return out


## A goblin war tent with a red pennant: the enemy is camped on your horizon.
func _draw_tent(at: Vector2, share: float, i: int) -> void:
	var s := (0.7 + 0.3 * share) * 1.4
	var canvas := Color("#a8432e") if i % 2 == 0 else Color("#7a4a2a")
	var tent := PackedVector2Array([at + Vector2(-11, 0) * s, at + Vector2(0, -15) * s, at + Vector2(11, 0) * s])
	_land.draw_colored_polygon(tent, Color(canvas.lerp(_c("far"), 0.25), share))
	_land.draw_polyline(PackedVector2Array([tent[0], tent[1], tent[2], tent[0]]), Color(Pal.INK, share), 2.0, true)
	_land.draw_line(at + Vector2(0, -15) * s, at + Vector2(0, -25) * s, Color(Pal.INK, share), 2.0, true)
	_land.draw_colored_polygon(PackedVector2Array([at + Vector2(0, -25) * s, at + Vector2(8, -22) * s, at + Vector2(0, -19) * s]), Color(Pal.RED, share))


## The moving front: campfires at the camps, the Keep and its towers, fireflies, snow or ash.
func _draw_front() -> void:
	var w := size.x
	for i in mini(ceili(_camps), CAMPS.size()):
		var share := clampf(_camps - i, 0.0, 1.0)
		var cx: float = CAMPS[i] * w + (14.0 if CAMPS[i] < 0.5 else -14.0)
		var at := Vector2(cx, _mid_y(cx, _horizon) + 4.0)
		var flicker := 0.75 + 0.25 * sin(_time * 11.0 + i * 2.3) * sin(_time * 7.0 + i)
		_front.draw_texture_rect(_glow, Rect2(at - Vector2(16, 18), Vector2(32, 32)), false, Color(1.0, 0.6, 0.2, 0.55 * share * flicker))
		_front.draw_colored_polygon(PackedVector2Array([at + Vector2(-3, 0), at + Vector2(0, -7.0 * flicker), at + Vector2(3, 0)]), Color(1.0, 0.85, 0.3, share))
	_draw_keep()
	var flies := _f("fireflies")
	if flies > 0.01:
		for f in _flies:
			var at := Vector2(f.x * w + sin(_time * f.w + f.z) * 18.0, _horizon + f.y + cos(_time * f.w * 1.3 + f.z) * 10.0)
			var a := flies * (0.4 + 0.6 * maxf(sin(_time * 2.5 + f.z), 0.0))
			_front.draw_texture_rect(_glow, Rect2(at - Vector2(7, 7), Vector2(14, 14)), false, Color(1.0, 0.92, 0.45, a))
			_front.draw_circle(at, 1.6, Color(1.0, 1.0, 0.8, a), true, -1.0, true)
	var snow := _f("snow")
	var ash := _f("ash")
	if snow > 0.01:
		for p in _flakes:
			_front.draw_circle(Vector2(p.x, p.y), 1.2 + p.z, Color(1, 1, 1, 0.85 * snow), true, -1.0, true)
	elif ash > 0.01:
		for p in _flakes:
			var a := ash * (0.5 + 0.5 * sin(_time * 3.0 + p.x))
			_front.draw_circle(Vector2(p.x, p.y), 1.0 + p.z * 0.8, Color(1.0, 0.55 + 0.2 * p.z, 0.2, a), true, -1.0, true)


func _draw_keep() -> void:
	var c := _foot
	var pulse := 0.85 + 0.15 * sin(_time * 2.0)
	var tint := _c("tint")
	_front.draw_texture_rect(_glow, Rect2(c - Vector2(130, 18), Vector2(260, 40)), false, Color(0, 0, 0, 0.3))
	for side in [-1.0, 1.0]:
		var name := "musket" if side < 0.0 else "cannon"
		var r := Art.rect(name, Vector2.ZERO)
		var at := c + Vector2(side * TOWER_OFFSET, 10.0)
		_front.draw_texture_rect(_glow, Rect2(at - Vector2(50, 10), Vector2(100, 22)), false, Color(0, 0, 0, 0.25))
		_front.draw_texture_rect(Art.tex(name), Rect2(at + r.position * KEEP_SCALE * 0.85, r.size * KEEP_SCALE * 0.85), false, tint)
	var keep := Art.rect("keep", Vector2.ZERO)
	_front.draw_texture_rect(Art.tex("keep"), Rect2(c + keep.position * KEEP_SCALE, keep.size * KEEP_SCALE), false, tint)
	var crystal := c + (keep.position + keep.size * Vector2(0.5, 0.12)) * KEEP_SCALE
	# the crystal glows brighter the darker the sky
	var dark := clampf(1.0 - _c("mid").get_luminance() * 1.6, 0.0, 1.0)
	_front.draw_texture_rect(_glow, Rect2(crystal - Vector2(60, 60), Vector2(120, 120)), false, Color(0.5, 0.95, 1.0, (0.4 + 0.3 * dark) * pulse))
