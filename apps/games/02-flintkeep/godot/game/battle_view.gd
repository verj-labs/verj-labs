class_name BattleView
extends Node2D
## Draws a Battle and runs it in real time, seen by a camera tilted about 50 degrees: the
## ground (and every circle on it) is squashed vertically into ellipses, while towers, walls and
## enemies stand upright, so the flat battlefield reads as a 3D scene.
## Battle works in flat field units (origin = the Keep); proj() turns those into the tilted
## view. Layers, back to front: ground, selection marks, everything standing (y-sorted Stand
## and EnemySprite nodes), the tutorial arrow, effects.
##
## Drawing is the expensive part on phones, so nothing is redrawn every frame unless it moves:
## the ground redraws when the fortress or a selection changes, each wall piece and tower when it
## changes, and enemies are sprites that only move.

signal event(data: Dictionary)
## A tap (press and release without dragging) at a point local to the field Control.
signal tapped(local_pos: Vector2)

const TILT := 0.6  ## How much the ground is squashed vertically (cos of the camera angle).
const MAX_STEP := 1.0 / 30.0
const TAP_RADIUS := 16.0
const SECTION_TAP := 11.0  ## How close (field units) to a wall line a tap must land.
const MARGIN := 26.0  ## Field units of open ground kept around the outermost wall.
const HEADROOM := 34.0  ## Room above the fortress for tall towers (screen field units).

var battle: Battle
var speed := 1.0
var paused := false
var selected_slot := -1
var selected_section := Vector2i(-1, -1)
var hint_slot := -1  ## The tutorial points a bouncing arrow at this slot.
var day_mode := "cycle"  ## time of day, see DayNight.MODES (the screen sets it from the profile)
var zoom := 3.0  ## pixels per field unit, including the player's pinch zoom
var field_size := Vector2(180, 200)  ## Visible area in (screen) field units.

var fx: FieldFx
var _ground: Node2D
var _shadows: Node2D  ## sun shadows of the Keep and towers (flat, squashed like the ground)
var _haze: Node2D  ## a coloured haze at the field's edges at dawn, dusk and night
var _look: Dictionary = DayNight.look(0.3)
var _phase := 0.3
var _shadow_key: Array = []
var _visible_rect := Rect2()
var _haze_tex: Texture2D
var _fireflies: Array = []  ## [field position, speed, phase] for night sparkles
var _marks: Node2D  ## pulsing selection marks on the ground (drawn only while something is selected)
var _things: Node2D  ## y-sorted: Stands and EnemySprites
var _top: Node2D  ## the tutorial arrow
var _ground_key: Array = []
var _wall_key: Array = []
var _wall_pieces: Array = []  ## [ring, segment, Stand]
var _slot_stands: Dictionary = {}  ## slot index -> Stand
var _slot_rings: Array = []  ## [rings_unlocked, outposts] the slot stands were made for
var _keep_stand: Stand
var _slot_anims: Dictionary = {}  ## slot index -> [start time, "built" | "upgraded"]
var _wall_rise: Dictionary = {}  ## ring * 100 + segment -> time it was built (it rises, see WallDrawer)
var _last_sections: Array = []  ## sections built last frame, to spot new ones
var _decor_stands: Array[Stand] = []
var _enemy_sprites: Dictionary = {}  ## enemy id -> EnemySprite
var _spare_sprites: Array[EnemySprite] = []
var _seen_frame := 0
var _time := 0.0
var _soft: Texture2D
var _rim: Texture2D  ## clear centre, whitish towards the edge (range circles)
var _vignette: Texture2D
var _grass: Texture2D
var _decor: Array = []  ## [field position, sprite name], scattered once per layout
var _shake := 0.0  ## screen shake strength, decays quickly
var _base_position := Vector2.ZERO  ## where the Keep is drawn, local to the field (with pan and zoom)

# --- Camera: the fortress is fitted into the uncovered band of the screen; the player can drag
# and pinch, and both spring back when they let go.
const BUILD_SECONDS := 0.6  ## a new tower glows gold and grows up from its foundation
const FIT_RATE := 12.0  ## 1/s: how fast the fit follows the panel opening or closing (~0.25 s)
const SPRING := 13.0  ## 1/s: critically damped spring for pan and zoom (~0.35 s to settle)
const MAX_USER_ZOOM := 2.5
const TAP_SLOP := 10.0  ## pixels a finger may move and still count as a tap
const MAX_PAN := 0.45  ## the view can be dragged at most this share of the screen away
var _area := Vector2.ZERO
var _fit_zoom := 0.0  ## eased towards the target fit
var _fit_center := Vector2.ZERO
var _target_zoom := 0.0
var _target_center := Vector2.ZERO
var _spawn_band := 0.0  ## tallest uncovered band seen: spawns stay put when the panel opens or closes
var _pan := Vector2.ZERO
var _pan_vel := Vector2.ZERO
var _user_zoom := 1.0
var _user_zoom_vel := 0.0
var _touches: Dictionary = {}  ## touch index -> position
var _press_pos := Vector2.ZERO
var _moved := false
var _pinch_dist := 0.0
var _pinch_zoom := 1.0
var _wheel_hold := 0.0  ## mouse-wheel zoom waits this long before springing back


static func proj(p: Vector2) -> Vector2:
	return Vector2(p.x, p.y * TILT)


func _ready() -> void:
	_soft = FieldFx.soft_disc()
	_rim = _make_rim()
	_vignette = _make_vignette()
	_grass = _make_grass()
	_ground = Node2D.new()
	_ground.texture_repeat = CanvasItem.TEXTURE_REPEAT_ENABLED
	_ground.texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	_ground.scale = Vector2(1.0, TILT)  # the ground is drawn flat and squashed by the camera tilt
	_ground.draw.connect(_draw_ground)
	add_child(_ground)
	_shadows = Node2D.new()
	_shadows.scale = Vector2(1.0, TILT)
	_shadows.draw.connect(_draw_shadows)
	add_child(_shadows)
	_haze_tex = _make_haze()
	_marks = Node2D.new()
	_marks.scale = Vector2(1.0, TILT)
	_marks.draw.connect(_draw_marks)
	add_child(_marks)
	_things = Node2D.new()
	_things.texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	_things.y_sort_enabled = true
	add_child(_things)
	_keep_stand = Stand.new(0.0, _draw_keep)
	_things.add_child(_keep_stand)
	_top = Node2D.new()
	_top.draw.connect(_draw_hint)
	add_child(_top)
	_haze = Node2D.new()
	_haze.draw.connect(_draw_haze)
	add_child(_haze)
	var rng := RandomNumberGenerator.new()
	rng.seed = 9
	for i in 26:
		_fireflies.append([Vector2(rng.randf_range(-1.0, 1.0), rng.randf_range(-1.0, 1.0)), rng.randf_range(0.2, 0.6), rng.randf() * TAU])
	fx = FieldFx.new()
	add_child(fx)


func setup(p_battle: Battle) -> void:
	battle = p_battle


## Fits the fortress into the band of `area` (pixels) between `top_cover` and `bottom_cover`
## (the HUD and the bottom panel float over the field there). The field itself still covers the
## whole area. Called by the screen every frame; changes of the band are eased in _process.
func layout(area: Vector2, top_cover: float = 0.0, bottom_cover: float = 0.0) -> void:
	if battle == null or area.x <= 0.0:
		return
	var band := maxf(area.y - top_cover - bottom_cover, 40.0)
	var outer := fortress_radius() + MARGIN
	_target_zoom = clampf(minf(area.x / (2.0 * outer), band / (2.0 * outer * TILT + HEADROOM)), 1.4, 4.5)
	_target_center = Vector2(area.x / 2.0, top_cover + band / 2.0 + HEADROOM * 0.35 * _target_zoom)
	_spawn_band = maxf(_spawn_band, band) if _area == area else band
	if _fit_zoom <= 0.0 or _area != area:
		_fit_zoom = _target_zoom  # first frame (or a new screen size): no easing
		_fit_center = _target_center
	_area = area
	_apply_camera()


## How far out the fortress reaches: the outermost open wall, or the Outposts beyond it.
func fortress_radius() -> float:
	var r := battle.wall_radius(battle.rings_unlocked)
	return maxf(r, Defs.OUTPOST_RADIUS) if battle.outposts else r


## Sets scale and position from the fit, the player's pan and zoom, and the shake.
func _apply_camera() -> void:
	zoom = _fit_zoom * _user_zoom
	scale = Vector2(zoom, zoom)
	_base_position = _fit_center + _pan
	position = _base_position + Vector2(randf_range(-1, 1), randf_range(-1, 1)) * _shake * zoom
	var visible := Rect2(-_base_position / zoom, _area / zoom)
	if visible != _visible_rect:
		_visible_rect = visible
		_haze.queue_redraw()
	fx.view_rect = _visible_rect
	# the ground, decor and spawn ring follow the fitted view, never the player's zoom or pan
	var size := _area / _target_zoom  # the target, not the eased value: decor scatters once per change
	if size != field_size or _decor.is_empty():
		field_size = size
		_scatter_decor()
	if battle != null:
		# raiders appear just outside the band the fortress was fitted into (as before the field
		# went full screen), using the tallest band so collapsing the panel never moves spawns
		var spawn_h := minf(_spawn_band, _area.y) / _target_zoom if _target_zoom > 0.0 else size.y
		battle.spawn_extents = Vector2(_area.x / _target_zoom / 2.0, spawn_h / 2.0 / TILT)


## Eases the fit towards the target and springs pan and zoom back home when nobody holds them.
func _update_camera(delta: float) -> void:
	if _area == Vector2.ZERO:
		return
	var f := 1.0 - exp(-FIT_RATE * delta)
	_fit_zoom = lerpf(_fit_zoom, _target_zoom, f)
	_fit_center = _fit_center.lerp(_target_center, f)
	_wheel_hold = maxf(_wheel_hold - delta, 0.0)
	if _touches.is_empty():
		# critically damped spring: x'' = -2w x' - w^2 x, no overshoot
		var acc := -2.0 * SPRING * _pan_vel - SPRING * SPRING * _pan
		_pan_vel += acc * delta
		_pan += _pan_vel * delta
		if _pan.length() < 0.2 and _pan_vel.length() < 1.0:
			_pan = Vector2.ZERO
			_pan_vel = Vector2.ZERO
		if _wheel_hold <= 0.0:
			var x := _user_zoom - 1.0
			var zacc := -2.0 * SPRING * _user_zoom_vel - SPRING * SPRING * x
			_user_zoom_vel += zacc * delta
			_user_zoom = maxf(1.0, _user_zoom + _user_zoom_vel * delta)
			if absf(_user_zoom - 1.0) < 0.002 and absf(_user_zoom_vel) < 0.01:
				_user_zoom = 1.0
				_user_zoom_vel = 0.0
	_apply_camera()


# --- Input: tap, drag, pinch and wheel ----------------------------------------------------------

## Every gui_input event of the field Control comes here. Touch events only (the project turns
## mouse clicks into touches), plus the mouse wheel; a tap is reported on release via `tapped`.
func field_input(event: InputEvent) -> void:
	if event is InputEventScreenTouch:
		var t := event as InputEventScreenTouch
		if t.pressed:
			_touches[t.index] = t.position
			if _touches.size() == 1:
				_press_pos = t.position
				_moved = false
				_pan_vel = Vector2.ZERO
			elif _touches.size() == 2:
				_moved = true  # a pinch is never a tap
				_pinch_dist = _two_finger_distance()
				_pinch_zoom = _user_zoom
		else:
			var was_tap := _touches.size() == 1 and _touches.has(t.index) and not _moved
			_touches.erase(t.index)
			if _touches.size() == 1:
				_pinch_dist = 0.0
			if was_tap:
				tapped.emit(t.position)
	elif event is InputEventScreenDrag:
		var d := event as InputEventScreenDrag
		if not _touches.has(d.index):
			return
		_touches[d.index] = d.position
		if _touches.size() >= 2:
			var dist := _two_finger_distance()
			if _pinch_dist > 1.0:
				_zoom_around(_two_finger_middle(), _pinch_zoom * dist / _pinch_dist)
			_pan += d.relative * 0.5  # both fingers move: follow their middle
		else:
			if not _moved and d.position.distance_to(_press_pos) > TAP_SLOP:
				_moved = true
			if _moved:
				_pan += d.relative
		_clamp_pan()
	elif event is InputEventMouseButton:
		var m := event as InputEventMouseButton
		if m.pressed and (m.button_index == MOUSE_BUTTON_WHEEL_UP or m.button_index == MOUSE_BUTTON_WHEEL_DOWN):
			var factor := 1.12 if m.button_index == MOUSE_BUTTON_WHEEL_UP else 1.0 / 1.12
			_zoom_around(m.position, _user_zoom * factor)
			_wheel_hold = 0.8
			_clamp_pan()


func _two_finger_distance() -> float:
	var pts: Array = _touches.values()
	return (pts[0] as Vector2).distance_to(pts[1]) if pts.size() >= 2 else 0.0


func _two_finger_middle() -> Vector2:
	var pts: Array = _touches.values()
	return ((pts[0] as Vector2) + (pts[1] as Vector2)) / 2.0 if pts.size() >= 2 else _press_pos


## Zooms to `target` (1 = fitted) keeping the field point under `pivot` where it is.
func _zoom_around(pivot: Vector2, target: float) -> void:
	var next := clampf(target, 1.0, MAX_USER_ZOOM)
	var ratio := next / _user_zoom
	var base := _fit_center + _pan
	_pan = pivot - (pivot - base) * ratio - _fit_center
	_user_zoom = next
	_user_zoom_vel = 0.0
	_apply_camera()


func _clamp_pan() -> void:
	var limit := _area * MAX_PAN * _user_zoom
	_pan = _pan.clamp(-limit, limit)


## Local (screen) point to flat field coordinates.
func to_field(local: Vector2) -> Vector2:
	var p := (local - _base_position) / zoom
	return Vector2(p.x, p.y / TILT)


func _process(delta: float) -> void:
	_time += delta
	_shake = maxf(_shake - delta * 6.0, 0.0)
	_update_camera(delta)
	if battle != null:
		if not paused:
			var left := delta * speed
			while left > 0.0:
				var dt := minf(left, MAX_STEP)
				battle.step(dt)
				left -= dt
		for e in battle.drain_events():
			_on_event(e)
	if battle != null:
		fx.frost = clampf(battle.freeze_left / 0.6, 0.0, 1.0)
		fx.gold = clampf(battle.gold_left / 0.6, 0.0, 1.0)
	fx.tick(0.0 if paused else delta)
	_update_day()
	_update_lights()
	_refresh_field(0.0 if paused else delta)


## Time of day: tints the ground and everything standing (effects stay untinted, so shots and
## lights glow brighter at night), tints the edge haze, and redraws shadows when the sun moves.
func _update_day() -> void:
	var now := Time.get_unix_time_from_system()
	var clock := Time.get_time_dict_from_system()
	var hour := float(clock["hour"]) + float(clock["minute"]) / 60.0
	_phase = DayNight.phase(day_mode, now, hour)
	_look = DayNight.look(_phase)
	var tint: Color = _look["tint"]
	if fx.frost > 0.0:  # Freeze: the meadow frosts over
		tint = tint * Color(1.0, 1.0, 1.0).lerp(Color(0.82, 0.93, 1.12), fx.frost)
	_ground.modulate = tint
	_things.modulate = tint
	_shadows.modulate = Color(1, 1, 1, 1)
	var haze: Color = _look["haze"]
	_haze.modulate = haze
	_haze.visible = haze.a > 0.01
	if battle == null:
		return
	var sun: Dictionary = _look["sun"]
	var dir: Vector2 = sun["dir"]
	var towers: Array = []
	for slot in battle.slots:
		if slot.tower != null and battle.slot_open(slot.index):
			towers.append(slot.index)
	var key := [snappedf(dir.angle(), 0.02), snappedf(sun["height"], 0.03), sun["strength"], towers]
	if key != _shadow_key:
		_shadow_key = key
		_shadows.queue_redraw()


## Long soft shadows on the ground, pointing away from the sun (short at noon, long at dawn and
## dusk, faint under the moon).
func _draw_shadows() -> void:
	if battle == null:
		return
	var sun: Dictionary = _look["sun"]
	var away: Vector2 = -(sun["dir"] as Vector2)
	var reach := 0.6 + 2.4 * (1.0 - float(sun["height"]))
	var color := Color(0.02, 0.12, 0.05, 0.34 * float(sun["strength"]))
	_shadow(Vector2.ZERO, 15.0, reach, away, color)
	for slot in battle.slots:
		if slot.tower != null and battle.slot_open(slot.index):
			_shadow(slot.pos, 7.0, reach, away, color)


func _shadow(at: Vector2, size: float, reach: float, away: Vector2, color: Color) -> void:
	var length := size * (1.0 + reach)
	_shadows.draw_set_transform(at + away * (length * 0.5 - size * 0.4), away.angle(), Vector2.ONE)
	_shadows.draw_texture_rect(_soft, Rect2(Vector2(-length / 2.0, -size * 0.55), Vector2(length, size * 1.1)), false, color)
	_shadows.draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)


func _draw_haze() -> void:
	_haze.draw_texture_rect(_haze_tex, _visible_rect, false)


## Where in the day loop the battlefield is (0..1), for the time-of-day dial.
func day_phase() -> float:
	return _phase


func night_amount() -> float:
	return _look["night"]


## How warm the light is (dawn and dusk), 0-1, for the sun icon.
func warmth() -> float:
	var tint: Color = _look["tint"]
	return clampf((tint.r - tint.b) * 2.5, 0.0, 1.0) if float(_look["night"]) < 0.5 else 0.0


## Redraws only what changed since the last frame (see the class comment).
func _refresh_field(delta: float) -> void:
	if battle == null:
		return
	var wall_key := WallDrawer.layout_key(battle)
	if wall_key != _wall_key:
		_wall_key = wall_key
		_spot_new_sections()
		for item in _wall_pieces:
			(item[2] as Stand).queue_free()
		_wall_pieces = WallDrawer.build(battle, _things)
	var ground_key := _make_ground_key()
	if ground_key != _ground_key:
		_ground_key = ground_key
		_ground.queue_redraw()
	if selected_slot >= 0 or selected_section.x >= 0:
		_marks.queue_redraw()
	elif _marks.visible:
		_marks.queue_redraw()  # once more, to clear the last mark
	_marks.visible = selected_slot >= 0 or selected_section.x >= 0
	_top.visible = hint_slot >= 0 and hint_slot != selected_slot
	if _top.visible:
		_top.queue_redraw()
	WallDrawer.refresh(battle, _wall_pieces, _wall_rise, _time)
	_refresh_slots()
	_keep_stand.refresh([battle.stat("thorns") > 0.0, battle.keep_fired < 0.08])
	_refresh_enemies(delta)


## Sections that were not built last time the walls changed rise out of the ground (whether
## bought one at a time, a whole ring at once, or by auto-buy). The first look at a battle
## (a continued run) shows its walls standing.
func _spot_new_sections() -> void:
	var now: Array = []
	for ring in range(1, battle.walls.size()):
		now.append(battle.walls[ring].sections.duplicate())
	if not _last_sections.is_empty():
		for ring in range(1, battle.walls.size()):
			var before: Array = _last_sections[ring - 1]
			var after: Array = now[ring - 1]
			for seg in after.size():
				if after[seg] and (seg >= before.size() or not before[seg]):
					_wall_rise[ring * 100 + seg] = _time
	_last_sections = now


func _make_ground_key() -> Array:
	var affordable: Array = []
	for ring in range(1, battle.rings_unlocked + 1):
		affordable.append(battle.cash >= battle.section_cost(ring))
	var reach := battle.tower_range(battle.slots[selected_slot].tower) if selected_slot >= 0 and battle.slots[selected_slot].tower != null else 0.0
	return [battle.rings_unlocked, battle.outposts, _wall_key, affordable, battle.keep_range(), selected_slot, reach, field_size]


func _refresh_slots() -> void:
	var opened := [battle.rings_unlocked, battle.outposts]
	if _slot_rings != opened:
		_slot_rings = opened
		for stand in _slot_stands.values():
			(stand as Stand).queue_free()
		_slot_stands.clear()
		for slot in battle.slots:
			if battle.slot_open(slot.index):
				var stand := Stand.new(slot.pos.y * TILT + 2.5, Callable())
				stand.painter = _draw_slot.bind(slot)
				_things.add_child(stand)
				_slot_stands[slot.index] = stand
	var cheapest := _cheapest_build()
	for index in _slot_stands:
		var slot: Entities.Slot = battle.slots[index]
		var lit := slot.index == selected_slot or (slot.tower == null and battle.cash >= cheapest)
		var key: Array
		if slot.tower == null:
			key = [lit, _anim_step(index)]
		else:
			key = [lit, slot.tower.weapon, slot.tower.level, slot.tower.fired < 0.08, _anim_step(index)]
		(_slot_stands[index] as Stand).refresh(key)


## How far a slot's build (or upgrade) glow has got, in 1/24 steps; -1 when none is running.
## Part of the slot's redraw key, so the tower only redraws while it animates.
func _anim_step(index: int) -> int:
	if not _slot_anims.has(index):
		return -1
	var anim: Array = _slot_anims[index]
	var length := BUILD_SECONDS if anim[1] != "upgraded" else BUILD_SECONDS * 0.5
	var k: float = (_time - float(anim[0])) / length
	if k >= 1.0:
		_slot_anims.erase(index)
		return -1
	return int(k * 24.0)


const DUST_EVERY := 0.28  ## seconds between dust puffs behind a marching raider


func _refresh_enemies(delta: float) -> void:
	_seen_frame += 1
	var frozen := battle.freeze_left > 0.0
	var seen := {}
	for e in battle.enemies:
		var sprite: EnemySprite = _enemy_sprites.get(e.id)
		if sprite == null:
			sprite = _spare_sprites.pop_back() if not _spare_sprites.is_empty() else null
			if sprite == null:
				sprite = EnemySprite.new(_soft)
				_things.add_child(sprite)
			sprite.visible = true
			sprite.fresh = true
			sprite.dust_timer = randf() * DUST_EVERY
			_enemy_sprites[e.id] = sprite
		sprite.show_enemy(e, frozen, delta)
		seen[e.id] = true
		if sprite.moving and delta > 0.0 and not frozen:
			sprite.dust_timer -= delta * minf(speed, 3.0)
			if sprite.dust_timer <= 0.0:
				# a crowded field puffs less often each, so the trail budget is shared fairly
				sprite.dust_timer += DUST_EVERY * maxf(1.0, battle.enemies.size() / 25.0)
				# a little behind the feet (away from the Keep); flyers trail a wisp up high
				var behind := proj(Vector2.from_angle(e.angle)) * 2.0
				var at := sprite.foot + behind + (Vector2(0, -16.0) if e.air else Vector2(0, -0.3))
				fx.dust(at, e.air)
	if _enemy_sprites.size() != seen.size():
		for id in _enemy_sprites.keys():
			if not seen.has(id):
				var gone: EnemySprite = _enemy_sprites[id]
				gone.visible = false
				_spare_sprites.append(gone)
				_enemy_sprites.erase(id)


## The open build slot under a local point, or -1. Compares on screen, where towers stand.
func slot_at(local: Vector2) -> int:
	var screen := (local - _base_position) / zoom
	var best := -1
	var best_d := TAP_RADIUS
	for slot in battle.slots:
		if not battle.slot_open(slot.index):
			continue
		var d := (proj(slot.pos) + Vector2(0, -WallDrawer.HEIGHT - 3.0)).distance_to(screen)
		if d < best_d:
			best_d = d
			best = slot.index
	return best


## The wall section (ring, segment) under a local point, or (-1, -1).
func section_at(local: Vector2) -> Vector2i:
	var p := to_field(local)
	var r := p.length()
	for ring in range(1, battle.rings_unlocked + 1):
		if absf(r - battle.wall_radius(ring)) <= SECTION_TAP:
			return Vector2i(ring, Battle.wall_segment(ring, p.angle()))
	return Vector2i(-1, -1)


func _on_event(e: Dictionary) -> void:
	match e["type"]:
		"shot":
			fx.shot(_muzzle(e), proj(e["to"]) + Vector2(0, -3), e["weapon"])
			Sfx.play(e["weapon"], 0.08)
		"chain":
			fx.shot(proj(e["from"]) + Vector2(0, -3), proj(e["to"]) + Vector2(0, -3), "chain")
		"blast":
			fx.blast(proj(e["at"]), e["radius"])
			_shake = maxf(_shake, 0.8)
		"thorns":
			fx.thorn_jab(proj(e["pos"]) + Vector2(0, -1))
		"lightning":
			var at := proj(e["at"])
			fx.lightning(at, randf() * 0.35)
			fx.flash = 1.0
			_shake = maxf(_shake, 1.2)
		"outposts":
			Sfx.play("build", 0.0)
			for slot in battle.slots:
				if slot.ring == Defs.OUTPOST_RING and battle.slot_open(slot.index):
					var at := proj(slot.pos)
					fx.smoke(at, 6)
					fx.burst(at + Vector2(0, -4), Color("#e8d6a8"), 10, 24.0)
					fx.ring(at, 14.0, Color(1.0, 0.85, 0.35, 0.9), 0.6, 1.2)
					_slot_anims[slot.index] = [_time, "reveal"]
			fx.float_text(Vector2(0, -60), "Outposts!", Pal.GOLD, 2.2, 9)
			_shake = maxf(_shake, 1.0)
		"ring_opened":
			var ring: int = e.get("ring", battle.rings_unlocked)
			if ring >= 1 and ring <= Defs.MAX_RING:
				Sfx.play("upgrade", 0.0)
				var r := battle.wall_radius(ring)
				fx.ring(Vector2.ZERO, r * 1.1, Color(1.0, 0.9, 0.5, 0.9), 0.8, 1.6)
				for slot in battle.slots:
					if slot.ring == ring:
						fx.smoke(proj(slot.pos), 3)
						_slot_anims[slot.index] = [_time, "reveal"]
				fx.float_text(proj(Vector2(0, -r)) + Vector2(0, -12), "Ring %d opened!" % ring, Pal.GOLD, 2.2, 8)
		"phoenix":
			# the Keep rises again: fire bursts out of it and rings of flame roll outward
			var keep := Art.rect("keep", Vector2.ZERO)
			var heart := keep.position + keep.size * Vector2(0.5, 0.45)
			fx.ring(Vector2.ZERO, 30.0, Color(1.0, 0.55, 0.15, 0.95), 0.6, 2.0)
			fx.ring(Vector2.ZERO, 55.0, Color(1.0, 0.8, 0.3, 0.85), 0.9, 1.6)
			fx.burst(heart, Color("#ff7a1a"), 30, 60.0)
			fx.burst(heart, Color("#ffd23f"), 20, 45.0)
			fx.blast(Vector2.ZERO, 26.0)
			fx.float_text(heart + Vector2(0, -16), "The Keep rises!", Pal.ORANGE, 2.4, 9)
			fx.flash = 0.8
			_shake = 3.0
		"card_chosen":
			var keep := Art.rect("keep", Vector2.ZERO)
			var top := keep.position + keep.size * Vector2(0.5, 0.15)
			fx.burst(top, Pal.GOLD, 16, 36.0)
			fx.ring(top, 14.0, Color(1.0, 0.85, 0.35, 0.9), 0.5, 1.0)
		"push":
			var sprite: EnemySprite = _enemy_sprites.get(e.get("id", -1))
			if sprite != null:
				fx.smoke(sprite.foot, 2)
		"breath":
			var keep := Art.rect("keep", Vector2.ZERO)
			fx.shot(proj(e["from"]) + Vector2(0, -16), keep.position + keep.size * Vector2(0.5, 0.45), "breath")
			fx.burst(keep.position + keep.size * Vector2(0.5, 0.45), Color("#ff8a2a"), 4, 20.0)
		"crit":
			if randf() < 0.35:  # not every crit, or the field fills with numbers
				fx.float_text(proj(e["pos"]) + Vector2(randf_range(-3, 3), -12), Num.fmt(e["amount"]) + "!", Pal.ORANGE, 0.7, 6)
		"power":
			_power_fx(e["id"])
		"kill":
			Sfx.play("coin" if e["boss"] else "kill", 0.1)
			var at := proj(e["pos"])
			var kind: String = e.get("kind", "")
			var known := Defs.ENEMIES.has(kind)
			var champion := EnemySprite.is_champion(kind)
			var art := EnemySprite.art_of(kind)
			var height := Art.height(art) * EnemySprite.width_of(kind) / maxf(float(Art.WIDTH.get(art, 10.0)), 0.1) if known else 8.0
			var lift := 16.0 if known and Defs.ENEMIES[kind]["air"] else 0.0
			var center := at + Vector2(0, -lift - height * 0.4)
			fx.pop(center, Pal.RED if not e["boss"] else Pal.ORANGE, e["boss"], 1.6 if champion else 1.0)
			fx.float_text(at + Vector2(0, -10 - lift), "+" + Num.cash(e["cash"]), Pal.CASH)
			if e["boss"]:
				fx.float_text(at + Vector2(0, -20 - lift), "+%s coins" % Num.fmt(e["coins"]), Pal.GOLD, 1.8, 9)
				_shake = 3.0 if champion else 2.0
		"wall_broken":
			Sfx.play("wall_break")
			var at := proj(Vector2.from_angle(Battle.section_angle(e["ring"], e["segment"])) * battle.wall_radius(e["ring"]))
			fx.burst(at + Vector2(0, -3), Color("#cfc8e6"), 12, 25.0)
			fx.smoke(at, 5)
		"wall_built":
			if e.has("segment"):
				var at := proj(Vector2.from_angle(Battle.section_angle(e["ring"], e["segment"])) * battle.wall_radius(e["ring"]))
				fx.burst(at + Vector2(0, -4), Color("#ffffff"), 10, 22.0)
				Sfx.play("build", 0.0)
		"fortified":
			Sfx.play("upgrade", 0.0)
			fx.float_text(proj(Vector2(0, -battle.wall_radius(e["ring"]))) + Vector2(0, -12), "Ring %d fortified!" % e["ring"], Pal.GOLD, 2.2, 8)
		"built", "upgraded":
			Sfx.play("build" if e["type"] == "built" else "upgrade", 0.0)
			var slot: Entities.Slot = battle.slots[e["slot"]]
			fx.burst(proj(slot.pos) + Vector2(0, -WallDrawer.HEIGHT - 8.0), Pal.GOLD, 12 if e["type"] == "built" else 6, 28.0)
			if e["type"] == "built":
				fx.ring(proj(slot.pos) + Vector2(0, -WallDrawer.HEIGHT), 12.0, Color(1.0, 0.85, 0.35, 0.9), 0.5, 1.0)
			# a build always plays in full; an upgrade never cuts a build short
			if e["type"] == "built" or not _slot_anims.has(e["slot"]):
				_slot_anims[e["slot"]] = [_time, e["type"]]
	event.emit(e)


func _power_fx(id: String) -> void:
	_shake = 1.5
	match id:
		"rain":
			var targets: Array = []
			for e in battle.enemies:
				targets.append(proj(e.pos()))
			fx.arrow_rain(targets)
		"freeze":
			for e in battle.enemies:
				fx.burst(proj(e.pos()) + Vector2(0, -3), Pal.CYAN, 4, 15.0)
			fx.ring(Vector2.ZERO, 120.0, Color(0.8, 0.95, 1.0, 0.8), 0.6, 2.0)
		"thunder":
			fx.flash = 1.0
		"gold":
			fx.burst(Vector2(0, -30), Pal.GOLD, 30, 50.0)
			fx.ring(Vector2(0, -20), 90.0, Color(1.0, 0.85, 0.35, 0.8), 0.7, 2.0)


## Where a shot leaves: near the top of the tower (or the Keep's crystal).
func _muzzle(e: Dictionary) -> Vector2:
	if e["weapon"] == "keep":
		var r := Art.rect("keep", Vector2.ZERO)
		return r.position + r.size * Vector2(0.5, 0.12)
	return proj(e["from"]) + Vector2(0, -WallDrawer.HEIGHT - Art.height(e["weapon"]) * 0.62)


func _update_lights() -> void:
	fx.glows.clear()
	if battle == null:
		return
	var pulse := 0.8 + 0.2 * sin(_time * 3.0)
	var glow: float = _look["glow"]
	var night: float = _look["night"]
	fx.glow_boost = glow
	var keep := Art.rect("keep", Vector2.ZERO)
	fx.glows.append([keep.position + keep.size * Vector2(0.5, 0.12), 14.0 * pulse * sqrt(glow), Color(1.0, 0.75, 0.3, minf(0.45 * glow, 0.9))])
	if night > 0.05:
		# lamplight: a warm pool around the Keep, lit windows and door, a lantern on every tower
		fx.glows.append([Vector2(0, -6), 38.0, Color(1.0, 0.7, 0.35, 0.22 * night)])
		for spot in [Vector2(0.33, 0.55), Vector2(0.67, 0.55), Vector2(0.5, 0.84)]:
			fx.glows.append([keep.position + keep.size * spot, 5.0, Color(1.0, 0.78, 0.35, 0.8 * night)])
	for slot in battle.slots:
		if slot.tower == null or not battle.slot_open(slot.index):
			continue
		var name := tower_sprite(slot.tower)
		var r := Art.rect(name, proj(slot.pos) + Vector2(0, 1.5 - WallDrawer.HEIGHT))
		if slot.tower.weapon == "arcane":
			fx.glows.append([r.position + r.size * Vector2(0.5, 0.19), 9.0 * pulse * sqrt(glow), Color(0.78, 0.6, 1.0, minf(0.55 * glow, 0.9))])
		if night > 0.05:
			fx.glows.append([r.position + r.size * Vector2(0.5, 0.55), 6.0, Color(1.0, 0.75, 0.35, 0.65 * night)])
			fx.glows.append([proj(slot.pos), 14.0, Color(1.0, 0.7, 0.35, 0.14 * night)])
	var tint: Color = _look["tint"]
	var golden := clampf((tint.r - tint.b) * 3.0, 0.0, 1.0) * (1.0 - night)
	if golden > 0.02:  # golden hour: warm light washing in from the sun's side
		var towards: Vector2 = proj(_look["sun"]["dir"])
		var w := _visible_rect.size.x
		fx.glows.append([_visible_rect.get_center() + towards * w * 0.4, w * 0.85, Color(1.0, 0.5, 0.22, 0.7 * golden)])
	if night > 0.3:  # fireflies drifting over the meadow
		var half := _visible_rect.size / 2.0
		var centre := _visible_rect.get_center()
		for f in _fireflies:
			var base: Vector2 = f[0]
			var t: float = _time * f[1] + f[2]
			var p := centre + Vector2(base.x * half.x + sin(t * 1.3) * 10.0, base.y * half.y + cos(t) * 8.0)
			var blink := maxf(sin(t * 4.0), 0.0)
			fx.glows.append([p, 2.2, Color(0.85, 1.0, 0.45, 0.9 * blink * (night - 0.3) / 0.7)])


# --- Ground (drawn flat; the layer is squashed by TILT) ----------------------------------------------

func _draw_ground() -> void:
	if battle == null:
		return
	# wide enough that dragging the view (up to MAX_PAN) never shows the edge of the meadow
	var half := Vector2(field_size.x * (0.5 + MAX_PAN) + 4.0, field_size.y * (0.5 + MAX_PAN) / TILT + 20.0)
	var area := Rect2(-half, half * 2.0)
	var tile := 26.0 / GRASS_TILE
	_ground.draw_set_transform(Vector2.ZERO, 0.0, Vector2(tile, tile))
	_ground.draw_texture_rect(_grass, Rect2(area.position / tile, area.size / tile), true)
	_ground.draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)
	# the courtyard: warm sand, strongest at the Keep and fading out past the outer wall
	var yard := battle.wall_radius(battle.rings_unlocked) + 20.0
	_ground.draw_texture_rect(_soft, Rect2(Vector2(-yard, -yard), Vector2(yard, yard) * 2.0), false, Color(Pal.SAND, 1.0))
	_ground.draw_texture_rect(_soft, Rect2(Vector2(-yard, -yard) * 0.7, Vector2(yard, yard) * 1.4), false, Color(Pal.SAND, 0.85))
	if battle.outposts:  # each outpost stands on its own patch of trodden sand out in the meadow
		for slot in battle.slots:
			if slot.ring == Defs.OUTPOST_RING and battle.slot_open(slot.index):
				_ground.draw_texture_rect(_soft, Rect2(slot.pos - Vector2(22, 22), Vector2(44, 44)), false, Color(Pal.SAND, 0.95))
	for ring in range(1, Defs.MAX_RING + 1):
		var r: float = Defs.RING_RADII[ring]
		if ring <= battle.rings_unlocked:
			_ground.draw_arc(Vector2.ZERO, r, 0, TAU, 128, Color(Pal.PATH, 0.9), 9.0, true)
			_draw_wall_plan(ring)
		else:
			_ground.draw_arc(Vector2.ZERO, r, 0, TAU, 128, Color(1, 1, 1, 0.12), 0.8, true)
	_draw_keep_range()
	_draw_range()
	_ground.draw_texture_rect(_vignette, area, false)


## The Keep's reach is always shown: a solid whitish edge with a subtle gradient that is clear
## in the middle and brightens towards the edge.
func _draw_keep_range() -> void:
	_draw_reach(Vector2.ZERO, battle.keep_range(), 0.8)


func _draw_reach(at: Vector2, reach: float, strength: float) -> void:
	_ground.draw_texture_rect(_rim, Rect2(at - Vector2(reach, reach), Vector2(reach, reach) * 2.0), false, Color(1, 1, 1, strength))
	_ground.draw_arc(at, reach, 0, TAU, 128, Color(1, 1, 1, 0.7 * strength + 0.25), 1.5, true)


## Unbuilt wall sections show as dashed foundations; the selected one glows.
func _draw_wall_plan(ring: int) -> void:
	var wall: Entities.Wall = battle.walls[ring]
	var r := battle.wall_radius(ring)
	var count: int = Defs.SLOT_COUNTS[ring]
	var step := TAU / count
	var affordable := battle.cash >= battle.section_cost(ring)
	for seg in count:
		var a0 := Defs.ring_angle_offset(ring) + step * seg
		if wall.sections[seg]:
			continue
		var dashes := maxi(int(step * r / 4.0), 3)
		var c := Color(1, 1, 1, 0.75 if affordable else 0.4)
		for k in dashes:
			if k % 2 == 1:
				continue
			var d0 := a0 + 0.08 + (step - 0.16) * k / dashes
			var d1 := a0 + 0.08 + (step - 0.16) * (k + 1) / dashes
			_ground.draw_arc(Vector2.ZERO, r, d0, d1, 4, c, 1.6, true)


func _draw_range() -> void:
	if selected_slot < 0:
		return
	var slot: Entities.Slot = battle.slots[selected_slot]
	if slot.tower != null:
		_draw_reach(slot.pos, battle.tower_range(slot.tower), 0.9)


## The pulsing marks under a selected slot or wall section (flat, squashed like the ground).
func _draw_marks() -> void:
	if battle == null:
		return
	if selected_slot >= 0:
		var slot: Entities.Slot = battle.slots[selected_slot]
		var pulse := 0.7 + 0.3 * sin(_time * 5.0)
		_marks.draw_texture_rect(_soft, Rect2(slot.pos - Vector2(14, 14), Vector2(28, 28)), false, Color(1.0, 0.95, 0.5, 0.8 * pulse))
	if selected_section.x >= 1 and selected_section.x <= battle.rings_unlocked:
		var ring := selected_section.x
		var step: float = TAU / Defs.SLOT_COUNTS[ring]
		var a0: float = Defs.ring_angle_offset(ring) + step * selected_section.y
		var pulse := 0.6 + 0.4 * sin(_time * 6.0)
		_marks.draw_arc(Vector2.ZERO, battle.wall_radius(ring), a0 + 0.06, a0 + step - 0.06, 32, Color(1.0, 0.95, 0.5, 0.75 * pulse), 9.0, true)


# --- Everything standing (Stands under the y-sorted layer) -----------------------------------------

func _scatter_decor() -> void:
	_decor.clear()
	var rng := RandomNumberGenerator.new()
	rng.seed = 23
	var keep_clear := battle.wall_radius(battle.rings_unlocked) + 12.0
	var outposts: Array = []
	for slot in battle.slots:
		if slot.ring == Defs.OUTPOST_RING:
			outposts.append(slot.pos)
	var hx := field_size.x / 2.0
	var hy := field_size.y / 2.0 / TILT
	var names := ["decor_bush", "decor_bush", "decor_tuft", "decor_tuft", "decor_tuft", "decor_flowers", "decor_rock", "decor_mushroom"]
	for i in 70:
		var p := Vector2(rng.randf_range(-hx, hx), rng.randf_range(-hy, hy))
		if p.length() < keep_clear:
			continue
		if outposts.any(func(o: Vector2) -> bool: return o.distance_to(p) < 16.0):
			continue  # keep the outposts' foundations clear even before they open
		_decor.append([p, names[rng.randi() % names.size()]])
	for stand in _decor_stands:
		stand.queue_free()
	_decor_stands.clear()
	for d in _decor:
		var stand := Stand.new((d[0] as Vector2).y * TILT, _draw_decor.bind(d[0], d[1]))
		_things.add_child(stand)
		_decor_stands.append(stand)


func _draw_decor(ci: CanvasItem, p: Vector2, name: String) -> void:
	ci.draw_texture_rect(Art.tex(name), Art.rect(name, proj(p)), false)


func _draw_hint() -> void:
	if battle == null or hint_slot < 0 or hint_slot == selected_slot:
		return
	var tip: Vector2 = proj(battle.slots[hint_slot].pos) + Vector2(0, -WallDrawer.HEIGHT - 6.0 - absf(sin(_time * 4.0)) * 4.0)
	var arrow := PackedVector2Array([tip, tip + Vector2(-4, -5), tip + Vector2(-1.6, -5), tip + Vector2(-1.6, -10),
		tip + Vector2(1.6, -10), tip + Vector2(1.6, -5), tip + Vector2(4, -5)])
	var outline := arrow.duplicate()
	outline.append(tip)
	_top.draw_colored_polygon(arrow, Pal.GOLD)
	_top.draw_polyline(outline, Pal.INK, 0.7, true)


func _cheapest_build() -> float:
	var best := INF
	for weapon in Defs.WEAPON_ORDER:
		if battle.weapon_unlocked(weapon):
			best = minf(best, battle.build_cost(weapon))
	return best


func _draw_keep(ci: CanvasItem) -> void:
	if battle == null:
		return
	if battle.stat("thorns") > 0.0:  # a ring of iron spikes around the Keep's foot
		var g := Geo.new()
		for k in 14:
			var a := PI * (k + 0.5) / 14.0
			var out := Vector2.from_angle(a)
			WallDrawer.spike(g, proj(out * 13.0) + Vector2(0, -1.0), (proj(out) + Vector2(0, -0.3)).normalized(), 3.0)
		g.submit(ci)
	var r := Art.rect("keep", Vector2.ZERO)
	if battle.keep_fired < 0.08:
		r.position.y += 0.5
	ci.draw_texture_rect(Art.tex("keep"), r, false)


## Every slot is a stone pedestal as tall as the walls; its tower stands on top.
func _draw_slot(ci: CanvasItem, slot: Entities.Slot) -> void:
	var at := proj(slot.pos)
	var plate := Art.rect("slot", at)
	var top := at + Vector2(0, -WallDrawer.HEIGHT)
	var lit: bool = (ci as Stand).key[0]
	if slot.tower == null and (ci as Stand).key.size() > 1 and int((ci as Stand).key[1]) >= 0:
		# a foundation being revealed (Outposts): it rises out of the ground, glowing gold
		var k: float = int((ci as Stand).key[1]) / 24.0
		var bottom := plate.end.y
		plate.size.y *= clampf(1.0 - pow(1.0 - k, 3.0), 0.05, 1.0)
		plate.position.y = bottom - plate.size.y
		ci.draw_texture_rect(Art.tex("slot"), plate, false, Color(1.8, 1.5, 0.7).lerp(Color.WHITE, k))
		return
	ci.draw_texture_rect(Art.tex("slot"), plate, false, Color(1.12, 1.07, 0.92) if lit else Color.WHITE)
	if slot.tower == null:
		if lit and slot.index != selected_slot:  # an empty plate you can afford to build on
			ci.draw_set_transform(top - Vector2(0, ci.position.y), 0.0, Vector2(1.0, TILT))
			ci.draw_arc(Vector2.ZERO, 9.0, 0, TAU, 40, Color(1.0, 1.0, 0.7, 0.55), 1.0, true)
			ci.draw_set_transform(Vector2(0, -ci.position.y))
		return
	var name := tower_sprite(slot.tower)
	var r := Art.rect(name, top + Vector2(0, 1.5))
	if slot.tower.fired < 0.08:
		r.position.y += 0.6
	var key: Array = (ci as Stand).key
	var step: int = key[4] if key.size() > 4 else -1
	var tint := Color.WHITE
	if step >= 0:
		var anim: Array = _slot_anims.get(slot.index, [0.0, "built"])
		var k := step / 24.0
		if anim[1] == "built":
			# grows up out of the foundation with a little overshoot, glowing gold, then cools
			var t := minf(k / 0.7, 1.0)
			var grow := clampf(1.0 - pow(1.0 - t, 3.0) + sin(t * PI) * 0.08, 0.05, 1.1)
			var bottom := r.end.y
			r.size.y *= grow
			r.position.y = bottom - r.size.y
			tint = Color(2.0, 1.6, 0.6).lerp(Color.WHITE, clampf((k - 0.4) / 0.6, 0.0, 1.0))
		else:
			tint = Color(1.7, 1.45, 0.75).lerp(Color.WHITE, k)  # an upgrade: a quick gold flash
		ci.draw_texture_rect(_soft, Rect2(top + Vector2(-12, -18), Vector2(24, 22)), false, Color(1.0, 0.85, 0.35, 0.5 * (1.0 - k)))
	ci.draw_texture_rect(Art.tex(name), r, false, tint)
	if step < 0 or step > 12:
		_draw_badge(ci, top + Vector2(8, 1), str(slot.tower.level))


## Towers look grander as they level: a new detail at level 5 and again at level 10.
static func tower_sprite(tower: Entities.Tower) -> String:
	if tower.level >= 10:
		return tower.weapon + "_3"
	if tower.level >= 5:
		return tower.weapon + "_2"
	return tower.weapon


func _draw_badge(ci: CanvasItem, at: Vector2, text: String) -> void:
	var font := Fonts.field()
	var fs := 5
	var w := font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, fs).x
	var box := Rect2(at - Vector2(w / 2.0 + 1.6, 3.2), Vector2(w + 3.2, 5.0))
	ci.draw_style_box(_badge_box(), box)
	ci.draw_string(font, Vector2(at.x - w / 2.0, at.y + 0.9), text, HORIZONTAL_ALIGNMENT_LEFT, -1, fs, Pal.INK)


var _badge: StyleBoxFlat


func _badge_box() -> StyleBoxFlat:
	if _badge == null:
		_badge = StyleBoxFlat.new()
		_badge.bg_color = Pal.GOLD
		_badge.border_color = Pal.INK
		_badge.set_border_width_all(0)
		_badge.set_corner_radius_all(3)
		_badge.anti_aliasing = true
	return _badge


# --- Textures ---------------------------------------------------------------------------------

static func _make_vignette() -> Texture2D:
	var g := Gradient.new()
	g.set_color(0, Color(0, 0, 0, 0))
	g.set_color(1, Color(0.05, 0.2, 0.1, 0.4))
	g.add_point(0.6, Color(0, 0, 0, 0.0))
	var tex := GradientTexture2D.new()
	tex.gradient = g
	tex.fill = GradientTexture2D.FILL_RADIAL
	tex.fill_from = Vector2(0.5, 0.5)
	tex.fill_to = Vector2(1.05, 0.5)
	tex.width = 128
	tex.height = 128
	return tex


## The edge haze: clear in the middle, white towards the corners (tinted by the time of day).
static func _make_haze() -> Texture2D:
	var g := Gradient.new()
	g.set_color(0, Color(1, 1, 1, 0))
	g.set_color(1, Color(1, 1, 1, 1))
	g.add_point(0.45, Color(1, 1, 1, 0))
	var tex := GradientTexture2D.new()
	tex.gradient = g
	tex.fill = GradientTexture2D.FILL_RADIAL
	tex.fill_from = Vector2(0.5, 0.5)
	tex.fill_to = Vector2(1.1, 0.5)
	tex.width = 128
	tex.height = 128
	return tex


## A range circle's fill: transparent in the middle, a faint white haze growing to the edge.
static func _make_rim() -> Texture2D:
	var g := Gradient.new()
	g.set_color(0, Color(1, 1, 1, 0.0))
	g.set_color(1, Color(1, 1, 1, 0.0))
	g.add_point(0.55, Color(1, 1, 1, 0.0))
	g.add_point(0.985, Color(1, 1, 1, 0.32))
	var tex := GradientTexture2D.new()
	tex.gradient = g
	tex.fill = GradientTexture2D.FILL_RADIAL
	tex.fill_from = Vector2(0.5, 0.5)
	tex.fill_to = Vector2(1.0, 0.5)
	tex.width = 256
	tex.height = 256
	return tex


const GRASS_TILE := 64


## A meadow tile: soft checker diamonds (which the tilt turns into isometric tiles) with a
## little speckle so the grass is not flat.
static func _make_grass() -> Texture2D:
	var img := Image.create(GRASS_TILE, GRASS_TILE, false, Image.FORMAT_RGBA8)
	var half := GRASS_TILE / 2.0
	var rng := RandomNumberGenerator.new()
	rng.seed = 5
	for y in GRASS_TILE:
		for x in GRASS_TILE:
			var d := absf(x + 0.5 - half) + absf(y + 0.5 - half)
			var c := Pal.GRASS_LIGHT if d < half * 0.92 else Pal.GRASS
			if absf(d - half * 0.92) < 1.2:
				c = c.lerp(Pal.GRASS_DARK, 0.2)
			var n := rng.randf()
			if n < 0.06:
				c = c.lightened(0.07)
			elif n < 0.12:
				c = c.darkened(0.05)
			img.set_pixel(x, y, c)
	img.generate_mipmaps()
	return ImageTexture.create_from_image(img)
