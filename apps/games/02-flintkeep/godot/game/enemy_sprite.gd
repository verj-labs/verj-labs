class_name EnemySprite
extends Node2D
## One raider on the field, made of sprites so that moving it costs nothing to draw: each frame
## the view only sets positions, the walking frame and the tint. The health bar redraws only when
## the health shown changes. Pooled by the view and reused for new enemies.
##
## Pushback moves an enemy back instantly in the simulation; the sprite instead slides back over
## a fraction of a second (`shown_dist` eases towards the real distance), so it reads as a shove,
## not a teleport. Champions are drawn CHAMPION_SCALE times bigger with a gold crown.

const AIR_DEPTH := 60.0  ## flyers sort as if this much nearer the camera (they are high up)
const BAR_STEPS := 40.0
const CHAMPION_SCALE := 2.2
const CHAMPION_MAX_WIDTH := 56.0  ## the Dragon is already huge: never wider than this (field units)
const SLIDE_RATE := 16.0  ## how fast a pushed sprite catches up with its real spot (1/s; ~0.2 s)
const SLIDE_MIN := 0.6  ## jumps smaller than this (field units) are not animated

var shadow := Sprite2D.new()
var body := Sprite2D.new()
var bar := Node2D.new()
var crown := Node2D.new()
var shown_dist := 0.0  ## the distance the sprite is drawn at (lags behind e.dist after a push)
var fresh := true  ## set by the view when the sprite is handed a new enemy: snap, don't slide
var foot := Vector2.ZERO  ## where the enemy stands, in view units (for dust trails)
var moving := false  ## marching (not attacking): kicks up dust
var flyer := false
var dust_timer := 0.0
var _bar_key := -1
var _bar_width := 0.0
var _bar_boss := false
var _bar_share := 1.0


func _init(soft: Texture2D) -> void:
	shadow.centered = false
	shadow.texture = soft
	body.centered = false
	add_child(shadow)
	add_child(body)
	add_child(bar)
	bar.draw.connect(_draw_bar)
	crown.visible = false
	crown.draw.connect(_draw_crown)
	add_child(crown)


## The sprite an enemy kind is drawn with (new champions reuse other raiders' art).
static func art_of(kind: String) -> String:
	return str(Defs.ENEMIES[kind].get("art", kind)) if Defs.ENEMIES.has(kind) else kind


static func is_champion(kind: String) -> bool:
	return kind in Defs.CHAMPIONS


## How wide (field units) enemy `kind` is drawn.
static func width_of(kind: String) -> float:
	var w: float = Art.WIDTH.get(art_of(kind), 10.0)
	return minf(w * CHAMPION_SCALE, CHAMPION_MAX_WIDTH) if is_champion(kind) else w


## Places and dresses the sprite for enemy `e` (frozen: tinted blue). `delta` drives the slide.
func show_enemy(e: Entities.Enemy, frozen: bool, delta: float = 0.0) -> void:
	if fresh or e.dist <= shown_dist + SLIDE_MIN:
		shown_dist = e.dist  # marching in (or a tiny nudge): follow exactly
		fresh = false
	else:
		shown_dist = lerpf(shown_dist, e.dist, 1.0 - exp(-SLIDE_RATE * delta))  # pushed back: slide
	var art := art_of(e.kind)
	var name := art
	if art == "wyvern" or art == "dragon":  # wings up, wings down
		name = art + "_b" if int(e.age * (6.0 if art == "wyvern" else 3.5)) % 2 == 1 else art
	elif not e.air and e.attacking == -1 and Art.WALKERS.has(art) and int(e.age * 6.0) % 2 == 1:
		name = art + "_b"  # second walking frame
	var champion := is_champion(e.kind)
	var width := width_of(e.kind)
	var grow := width / maxf(float(Art.WIDTH.get(art, 10.0)), 0.1)
	var p := BattleView.proj(Vector2.from_angle(e.angle) * shown_dist)
	var depth := AIR_DEPTH if e.air else 0.5
	position = p + Vector2(0.0, depth)
	var base := Vector2(0.0, -depth)  # children draw back at the enemy's real spot
	var lift := 0.0
	if e.air:
		lift = (16.0 + sin(e.age * 3.0) * 1.5) * (1.0 + (grow - 1.0) * 0.4)
		_place(shadow, Rect2(base + Vector2(-4, -1.2) * grow, Vector2(8, 2.6) * grow))
		shadow.modulate = Color(0.05, 0.25, 0.1, 0.45)
	else:
		_place(shadow, Rect2(base + Vector2(-3.5, -1.0) * grow, Vector2(7, 2.2) * grow))
		shadow.modulate = Color(0.05, 0.25, 0.1, 0.35)
		if e.attacking == -1:
			lift = absf(sin(e.age * (9.0 if not champion else 5.0))) * 0.7 * sqrt(grow)
	var tex := Art.tex(name)
	var r := Art.rect(name, base + Vector2(0, 0.5 - lift), width)
	if e.attacking >= 0:
		r.position += Vector2.from_angle(e.angle + PI) * (0.6 * sqrt(grow) if int(e.age * 8.0) % 2 == 0 else 0.0)
	body.texture = tex
	_place(body, r)
	body.flip_h = p.x > 0.0  # face the Keep
	var tint := Color.WHITE
	var def: Dictionary = Defs.ENEMIES.get(e.kind, {})
	if def.has("tint"):
		tint = Color(str(def["tint"]))
	if e.hit_flash > 0.0:
		body.modulate = Color(2.2, 2.2, 2.2)
	elif frozen:
		body.modulate = tint * Color(0.7, 0.9, 1.4)
	else:
		body.modulate = tint
	crown.visible = champion
	if champion:
		var crown_size := clampf(grow * 0.6, 1.0, 1.8)
		crown.scale = Vector2(crown_size, crown_size)
		crown.position = Vector2(base.x, r.position.y - 4.5 * crown_size)
	foot = p
	moving = e.attacking == -1
	flyer = e.air
	if e.hp < e.max_hp:
		var w := maxf(r.size.x * 0.8, 6.0)
		bar.visible = true
		bar.position = Vector2(base.x - w / 2.0, r.position.y - 2.0)
		var share := clampf(e.hp / e.max_hp, 0.0, 1.0)
		var key := int(share * BAR_STEPS)
		if key != _bar_key or w != _bar_width or e.boss != _bar_boss:
			_bar_key = key
			_bar_width = w
			_bar_boss = e.boss
			_bar_share = share
			bar.queue_redraw()
	else:
		bar.visible = false


static func _place(sprite: Sprite2D, rect: Rect2) -> void:
	var size := sprite.texture.get_size()
	sprite.scale = rect.size / size
	sprite.position = rect.position


func _draw_bar() -> void:
	var h := 1.1 if not _bar_boss else 1.6
	var bar_rect := Rect2(Vector2.ZERO, Vector2(_bar_width, h))
	bar.draw_rect(bar_rect.grow(0.4), Pal.INK)
	bar.draw_rect(Rect2(Vector2.ZERO, Vector2(_bar_width * _bar_share, h)), Pal.RED if not _bar_boss else Pal.ORANGE)


## A small gold crown floating over a champion (drawn once; it only moves).
func _draw_crown() -> void:
	var pts := PackedVector2Array([Vector2(-3.2, 0), Vector2(-3.2, -2.6), Vector2(-1.6, -1.2), Vector2(0, -3.4),
		Vector2(1.6, -1.2), Vector2(3.2, -2.6), Vector2(3.2, 0)])
	var outline := pts.duplicate()
	outline.append(pts[0])
	crown.draw_colored_polygon(pts, Pal.GOLD)
	crown.draw_polyline(outline, Pal.INK, 0.5, true)
	crown.draw_circle(Vector2(0, -3.4), 0.6, Color("#ff5a6a"), true, -1.0, true)
	crown.draw_line(Vector2(-2.6, -0.6), Vector2(2.6, -0.6), Color(1, 1, 1, 0.6), 0.4, true)
