class_name FieldFx
extends Node2D
## Short-lived effects on the battlefield: tracers that fade from the muzzle to the target,
## cannon balls and blasts, arcane lightning, sparks, smoke and floating "+$3" numbers; kill pops,
## falling arrows, lightning from the sky, thorn jabs and the dust raiders kick up. A child layer
## adds soft glow with additive blending.
##
## Late in a run there can be hundreds of shots a second, so effects are capped (the oldest go
## first) and all sparks, tracers and blasts are drawn as one mesh (see Geo), not one call each.
## Effects may start with a negative age: they wait that long before they show (a volley of
## arrows lands over a second, not all at once).

const MAX_PARTICLES := 300
const MAX_TRAILS := 160  ## dust behind walking raiders has its own budget, so it never starves kill sparks
const MAX_SHOTS := 90
const MAX_TEXTS := 24
const MAX_RINGS := 40
const MAX_ARROWS := 90
const MAX_BOLTS := 40
const MAX_JABS := 24
const TEXT_SIZE := 7
const SKY_HEIGHT := 120.0  ## how far above its target a lightning bolt starts (screen field units)

var shots: Array = []  ## {from, to, color, t, life, kind, seed}
var blasts: Array = []  ## {at, radius, t, life}
var particles: Array = []  ## {pos, vel, color, t, life, size, gravity}
var trails: Array = []  ## dust and wisps: same shape as particles
var texts: Array = []  ## {pos, text, color, t, life, size}
var rings: Array = []  ## expanding rings (kill pops): {at, radius, color, t, life, width}
var arrows: Array = []  ## Arrow Rain: {to, t, life, drift}
var bolts: Array = []  ## lightning from the sky: {to, t, life, seed}
var scorches: Array = []  ## dark marks where lightning struck: {at, t, life, size}
var jabs: Array = []  ## thorns poking an attacker: {at, t, life, seed}
var glows: Array = []  ## steady lights set every frame by the view: [pos, radius, color]
var glow_boost := 1.0  ## brighter shot glows at dawn, dusk and night (set by the view)
var view_rect := Rect2(-100, -100, 200, 200)  ## what the camera sees, in this layer's units (set by the view)
var frost := 0.0  ## 0-1 while Freeze holds the field: snowflakes drift down (set by the view)
var gold := 0.0  ## 0-1 during Golden Hour: glints sparkle over the field (set by the view)
var flash := 0.0  ## a white flash over the whole field (lightning), fades fast

var _glow_layer: Node2D
var _glow_tex: Texture2D
var _rng := RandomNumberGenerator.new()
var _time := 0.0
var _glint_timer := 0.0


func _ready() -> void:
	_glow_tex = soft_disc()
	_glow_layer = Node2D.new()
	var mat := CanvasItemMaterial.new()
	mat.blend_mode = CanvasItemMaterial.BLEND_MODE_ADD
	_glow_layer.material = mat
	_glow_layer.draw.connect(_draw_glow)
	add_child(_glow_layer)


func shot(from: Vector2, to: Vector2, kind: String) -> void:
	var life := 0.14
	match kind:
		"cannon": life = 0.24
		"keep": life = 0.22
		"sniper": life = 0.26
		"volley": life = 0.1
		"arcane", "chain": life = 0.18
	var color: Color = Pal.WEAPON_COLORS.get(kind, Pal.WEAPON_COLORS["arcane"])
	if shots.size() >= MAX_SHOTS:
		shots.pop_front()
	shots.append({"from": from, "to": to, "color": color, "t": 0.0, "life": life, "kind": kind, "seed": _rng.randi()})
	match kind:
		"musket", "sniper": smoke(from, 2)
		"cannon": smoke(from, 4)
		"volley": smoke(from, 1)


func blast(at: Vector2, radius: float) -> void:
	blasts.append({"at": at, "radius": radius, "t": 0.0, "life": 0.35})
	burst(at, Pal.ORANGE, 12, 45.0)
	smoke(at, 5)


func burst(at: Vector2, color: Color, count: int, speed: float) -> void:
	for i in count:
		if particles.size() >= MAX_PARTICLES:
			return
		var dir := Vector2.from_angle(_rng.randf() * TAU)
		particles.append({"pos": at, "vel": dir * _rng.randf_range(speed * 0.3, speed) + Vector2(0, -15),
			"color": color, "t": 0.0, "life": _rng.randf_range(0.25, 0.55), "size": _rng.randf_range(0.5, 1.0), "gravity": 90.0})


func smoke(at: Vector2, count: int) -> void:
	for i in count:
		if particles.size() >= MAX_PARTICLES:
			return
		particles.append({"pos": at + Vector2(_rng.randf_range(-2, 2), _rng.randf_range(-2, 1)),
			"vel": Vector2(_rng.randf_range(-4, 4), _rng.randf_range(-14, -6)), "color": Color(0.82, 0.82, 0.86, 0.55),
			"t": 0.0, "life": _rng.randf_range(0.5, 0.9), "size": _rng.randf_range(1.2, 2.2), "gravity": 0.0})


## An enemy dies: a white ring snaps outward, sparks in its colour fly and a puff of dust rises.
## `big` (bosses and champions) is larger, with a second ring and more of everything.
func pop(at: Vector2, color: Color, big: bool, size: float = 1.0) -> void:
	var grow := (2.2 if big else 1.0) * size
	ring(at, 7.0 * grow, Color(1, 1, 1, 0.95), 0.28, 1.0)
	if big:
		ring(at, 13.0 * grow, Color(1.0, 0.8, 0.35, 0.9), 0.45, 1.4)
	burst(at, color, 16 if big else 6, 34.0 * minf(grow, 2.5))
	burst(at, Color(1, 1, 0.85), 6 if big else 2, 24.0)
	for i in (6 if big else 3):
		if particles.size() >= MAX_PARTICLES:
			return
		particles.append({"pos": at + Vector2(_rng.randf_range(-2, 2), _rng.randf_range(-1, 1)) * grow,
			"vel": Vector2(_rng.randf_range(-10, 10), _rng.randf_range(-10, -3)), "color": Color(0.95, 0.9, 0.8, 0.7),
			"t": 0.0, "life": _rng.randf_range(0.35, 0.6), "size": _rng.randf_range(1.6, 2.6) * minf(grow, 2.0), "gravity": 0.0})


func ring(at: Vector2, radius: float, color: Color, life: float, width: float) -> void:
	if rings.size() >= MAX_RINGS:
		rings.pop_front()
	rings.append({"at": at, "radius": radius, "color": color, "t": 0.0, "life": life, "width": width})


## Arrow Rain: arrows drop onto every target, and more scatter over the visible field, landing
## over about a second.
func arrow_rain(targets: Array) -> void:
	var spots: Array = targets.duplicate()
	for i in 26:
		spots.append(Vector2(_rng.randf_range(view_rect.position.x, view_rect.end.x), _rng.randf_range(view_rect.position.y + 20.0, view_rect.end.y)))
	for to: Vector2 in spots:
		if arrows.size() >= MAX_ARROWS:
			return
		arrows.append({"to": to + Vector2(_rng.randf_range(-2, 2), _rng.randf_range(-1, 1)), "t": -_rng.randf_range(0.0, 0.9), "life": 0.42, "drift": _rng.randf_range(10.0, 16.0)})


## A lightning bolt from the sky onto `to`, with a flash and a scorch mark where it lands.
## `delay` staggers a storm of them.
func lightning(to: Vector2, delay: float = 0.0) -> void:
	if bolts.size() >= MAX_BOLTS:
		bolts.pop_front()
	bolts.append({"to": to, "t": -delay, "life": 0.32, "seed": _rng.randi()})
	if scorches.size() < MAX_BOLTS:
		scorches.append({"at": to, "t": -delay, "life": 1.6, "size": _rng.randf_range(4.0, 6.0)})


## Iron spikes jab out at a raider hacking at a spiked wall or Keep.
func thorn_jab(at: Vector2) -> void:
	if jabs.size() >= MAX_JABS:
		jabs.pop_front()
	jabs.append({"at": at, "t": 0.0, "life": 0.28, "seed": _rng.randi()})


## A puff of dust behind a walking raider (or a pale wisp behind a flyer). Cheap on purpose:
## the view calls this a few times a second per raider.
func dust(at: Vector2, flyer: bool) -> void:
	if trails.size() >= MAX_TRAILS:
		return
	var c := Color(1, 1, 1, 0.32) if flyer else Color(0.86, 0.76, 0.58, 0.45)
	trails.append({"pos": at + Vector2(_rng.randf_range(-1, 1), 0), "vel": Vector2(_rng.randf_range(-3, 3), -3.0 if flyer else -4.0),
		"color": c, "t": 0.0, "life": 0.45 if flyer else 0.55, "size": 0.7 if flyer else 0.9, "gravity": 0.0})


func float_text(at: Vector2, text: String, color: Color, life: float = 0.9, size: int = TEXT_SIZE) -> void:
	if texts.size() >= MAX_TEXTS:
		texts.pop_front()
	texts.append({"pos": at, "text": text, "color": color, "t": 0.0, "life": life, "size": size})


func tick(delta: float) -> void:
	_time += delta
	_age(shots, delta)
	_age(blasts, delta)
	_age(texts, delta)
	_age(rings, delta)
	_age(arrows, delta)
	_age(bolts, delta)
	_age(scorches, delta)
	_age(jabs, delta)
	for list in [particles, trails]:
		for p in list:
			p["vel"].y += p["gravity"] * delta
			p["pos"] += p["vel"] * delta
	_age(particles, delta)
	_age(trails, delta)
	flash = maxf(flash - delta * 5.0, 0.0)
	if gold > 0.0 and delta > 0.0:
		_glint_timer -= delta
		if _glint_timer <= 0.0:
			_glint_timer = 0.08
			var at := Vector2(_rng.randf_range(view_rect.position.x, view_rect.end.x), _rng.randf_range(view_rect.position.y, view_rect.end.y))
			if particles.size() < MAX_PARTICLES:
				particles.append({"pos": at, "vel": Vector2(0, -6), "color": Color(1.0, 0.88, 0.35, 0.9 * gold),
					"t": 0.0, "life": 0.7, "size": 0.9, "gravity": 0.0, "glint": true})
	queue_redraw()
	_glow_layer.queue_redraw()


## Advances every effect in `list` and drops the finished ones, in place (no new arrays).
static func _age(list: Array, delta: float) -> void:
	var keep := 0
	for item in list:
		item["t"] += delta
		if item["t"] < item["life"]:
			list[keep] = item
			keep += 1
	list.resize(keep)


func _draw() -> void:
	var g := Geo.new()
	for s in scorches:  # first, so everything else lands on top of the burn
		if s["t"] < 0.0:
			continue
		var k: float = s["t"] / s["life"]
		var a := 0.45 * (1.0 - k)
		g.disc(s["at"], s["size"], Color(0.12, 0.08, 0.05, a), 10)
		g.disc(s["at"], s["size"] * 0.45, Color(0.05, 0.03, 0.02, a), 8)
	for p in trails:
		var c: Color = p["color"]
		var k: float = p["t"] / p["life"]
		c.a *= 1.0 - k
		g.disc(p["pos"], p["size"] * (1.0 + k * 1.2), c, 5)
	for p in particles:
		var c: Color = p["color"]
		var k: float = p["t"] / p["life"]
		c.a *= 1.0 - k
		if p.has("glint"):
			_star(g, p["pos"], 1.6 * sin(k * PI), c)
			continue
		var grow: float = 1.0 + (k * 1.5 if p["gravity"] == 0.0 else 0.0)
		g.disc(p["pos"], p["size"] * grow, c, 6)
	for b in blasts:
		var k: float = b["t"] / b["life"]
		var radius: float = b["radius"] * (0.3 + 0.7 * k)
		g.disc(b["at"], radius, Color(1, 0.6, 0.25, 0.25 * (1.0 - k)), 20)
		_ring(g, b["at"], radius, 0.8, Color(1, 0.8, 0.45, 1.0 - k))
	for r in rings:
		var k: float = r["t"] / r["life"]
		var c: Color = r["color"]
		c.a *= 1.0 - k
		_ring(g, r["at"], r["radius"] * (0.25 + 0.75 * sqrt(k)), r["width"] * (1.0 - 0.6 * k), c)
	for j in jabs:
		_draw_jab(g, j)
	for s in shots:
		_draw_shot(g, s)
	for a in arrows:
		_draw_arrow(g, a)
	for b in bolts:
		_draw_bolt(g, b)
	if frost > 0.0:
		_draw_snow(g)
	if flash > 0.0:
		g.rect(view_rect, Color(1, 1, 1, 0.22 * flash))
	g.submit(self)
	var font := Fonts.field()
	for t in texts:
		var k: float = t["t"] / t["life"]
		var pos: Vector2 = t["pos"] + Vector2(0, -12 * k)
		var c: Color = t["color"]
		c.a = 1.0 - maxf(k - 0.6, 0.0) / 0.4
		var fs: int = t["size"]
		var w := font.get_string_size(t["text"], HORIZONTAL_ALIGNMENT_LEFT, -1, fs).x
		var at := pos - Vector2(w / 2.0, 0)
		draw_string_outline(font, at, t["text"], HORIZONTAL_ALIGNMENT_LEFT, -1, fs, 2, Color(0, 0, 0, 0.7 * c.a))
		draw_string(font, at, t["text"], HORIZONTAL_ALIGNMENT_LEFT, -1, fs, c)


static func _ring(g: Geo, at: Vector2, radius: float, width: float, c: Color) -> void:
	var steps := 24
	for k in steps:
		var a0 := TAU * k / steps
		var a1 := TAU * (k + 1) / steps
		g.line(at + Vector2.from_angle(a0) * radius, at + Vector2.from_angle(a1) * radius, width, c)


## A four-pointed sparkle (Golden Hour glints).
static func _star(g: Geo, at: Vector2, size: float, c: Color) -> void:
	if size <= 0.05:
		return
	g.line(at + Vector2(-size, 0), at + Vector2(size, 0), size * 0.35, c)
	g.line(at + Vector2(0, -size * 1.4), at + Vector2(0, size * 1.4), size * 0.35, c)


## A stroke whose colour is strongest at `from` and fades out towards `to`.
static func _fade_line(g: Geo, from: Vector2, to: Vector2, head: Color, tail: Color, width: float) -> void:
	var dir := (to - from).normalized()
	if dir == Vector2.ZERO:
		return
	var side := Vector2(-dir.y, dir.x) * width * 0.5
	g.quad(from + side, to + side, to - side, from - side, head, tail, tail, head)


## Each weapon leaves its own trail, so a glance tells which tower is firing:
## musket a yellow tracer, volley a pair of quick pale darts, cannon a ball trailing smoke,
## rifle a long white streak that lingers, arcane violet lightning; the Keep's firebolt is the
## biggest and brightest of all.
func _draw_shot(g: Geo, s: Dictionary) -> void:
	var k: float = s["t"] / s["life"]
	var from: Vector2 = s["from"]
	var to: Vector2 = s["to"]
	var c: Color = s["color"]
	match s["kind"]:
		"cannon":
			var p := from.lerp(to, k) + Vector2(0, -sin(k * PI) * 12.0)
			for i in range(1, 4):  # a short smoky tail along the arc
				var kk := maxf(k - 0.06 * i, 0.0)
				var q := from.lerp(to, kk) + Vector2(0, -sin(kk * PI) * 12.0)
				g.disc(q, 1.3 - 0.25 * i, Color(0.55, 0.52, 0.5, 0.45 - 0.12 * i), 6)
			g.disc(p, 1.4, Color("#1a1a22"), 8)
			g.disc(p - Vector2(0.4, 0.4), 0.5, Color(1, 1, 1, 0.35), 6)
		"arcane", "chain":
			_draw_zigzag(g, from, to, c, s["seed"], 1.0 - k)
			if s["kind"] == "arcane":
				g.disc(to, 1.6 * (1.0 - k), Color(0.9, 0.7, 1.0, 0.8 * (1.0 - k)), 8)
		"sniper":
			c.a = 1.0 - k
			_fade_line(g, to, from, c, Color(c.r, c.g, c.b, 0.0), 1.1)
			_fade_line(g, to, from, Color(0.75, 0.9, 1.0, c.a * 0.5), Color(0.75, 0.9, 1.0, 0.0), 2.4)
			g.disc(to, 1.8 * (1.0 - k), Color(1, 1, 1, c.a), 8)
		"volley":
			# two small darts side by side, quick and pale
			var head := from.lerp(to, minf(k * 1.5, 1.0))
			var tail := from.lerp(to, maxf(k * 1.5 - 0.3, 0.0))
			var side := (to - from).orthogonal().normalized() * 0.9
			c.a = 1.0 - maxf(k - 0.6, 0.0) * 2.5
			for off in [side, -side]:
				_fade_line(g, head + off, tail + off, c, Color(c.r, c.g, c.b, 0.0), 0.55)
		"keep":
			# a firebolt: a hot white-yellow core inside a wide orange trail, the strongest shot
			var head := from.lerp(to, minf(k * 1.5, 1.0))
			var tail := from.lerp(to, maxf(k * 1.5 - 0.6, 0.0))
			_fade_line(g, head, tail, Color(1.0, 0.45, 0.05, 0.55), Color(1.0, 0.3, 0.05, 0.0), 3.4)
			_fade_line(g, head, tail, Color(1.0, 0.75, 0.2, 0.95), Color(1.0, 0.45, 0.05, 0.0), 1.8)
			g.disc(head, 2.0, Color(1.0, 0.55, 0.1, 0.9), 10)
			g.disc(head, 1.0, Color(1.0, 0.98, 0.8), 8)
		"breath":
			var head := from.lerp(to, minf(k * 1.6, 1.0))
			c.a = 1.0 - k
			_fade_line(g, head, from, c, Color(c.r, c.g, c.b, 0.0), 2.6)
			g.disc(head, 1.8, Color(1.0, 0.8, 0.3, c.a), 8)
		_:
			# a bright head flies to the target, trailing a fading line back to the muzzle
			var head := from.lerp(to, minf(k * 1.8, 1.0))
			c.a = 1.0 - maxf(k - 0.5, 0.0) * 2.0
			_fade_line(g, head, from, c, Color(c.r, c.g, c.b, 0.0), 0.9)
			g.disc(head, 0.8, Color(1, 1, 0.9, c.a), 6)


## A falling arrow: drops at a slant, then sticks and puffs where it lands.
func _draw_arrow(g: Geo, a: Dictionary) -> void:
	var t: float = a["t"]
	if t < 0.0:
		return
	var k := t / float(a["life"])
	var to: Vector2 = a["to"]
	var start := to + Vector2(-a["drift"], -70.0)
	var fall := minf(k / 0.6, 1.0)
	var head := start.lerp(to, fall)
	var dir := (to - start).normalized()
	if fall < 1.0:
		_fade_line(g, head, head - dir * 9.0, Color(0.95, 0.9, 0.75, 0.95), Color(0.95, 0.9, 0.75, 0.0), 0.6)
		g.disc(head, 0.5, Color(0.3, 0.3, 0.35), 4)
	else:
		var stuck := 1.0 - (k - 0.6) / 0.4
		g.line(to, to - dir * 3.0, 0.5, Color(0.45, 0.3, 0.18, stuck))
		g.line(to - dir * 3.0, to - dir * 3.8, 0.9, Color(0.95, 0.95, 0.95, stuck))
		g.disc(to + Vector2(0, 0.4), 1.6 * (1.0 - stuck) + 0.4, Color(0.86, 0.76, 0.58, 0.5 * stuck), 6)


## Lightning from the sky: a jagged white-violet bolt that flickers, then fades.
func _draw_bolt(g: Geo, b: Dictionary) -> void:
	var t: float = b["t"]
	if t < 0.0:
		return
	var k := t / float(b["life"])
	var to: Vector2 = b["to"]
	var rng := RandomNumberGenerator.new()
	rng.seed = int(b["seed"]) + int(k * 4.0)  # re-jags a few times while it lives: a flicker
	var top := to + Vector2(rng.randf_range(-18, 18), -SKY_HEIGHT)
	var alpha := 1.0 - k * k
	var prev := top
	var steps := 9
	for i in range(1, steps + 1):
		var p := top.lerp(to, float(i) / steps)
		if i < steps:
			p.x += rng.randf_range(-5.0, 5.0)
		g.line(prev, p, 2.6, Color(0.7, 0.6, 1.0, 0.45 * alpha))
		g.line(prev, p, 1.0, Color(1, 1, 1, alpha))
		if i == 4 and rng.randf() < 0.7:  # a forked branch
			var fork := p + Vector2(rng.randf_range(-12, 12), rng.randf_range(8, 18))
			g.line(p, fork, 0.6, Color(0.9, 0.85, 1.0, 0.7 * alpha))
		prev = p
	g.disc(to, 3.5 * (1.0 - k) + 1.0, Color(1, 1, 1, 0.8 * alpha), 10)


## Three iron spikes jab up around the attacker and pull back.
func _draw_jab(g: Geo, j: Dictionary) -> void:
	var k: float = j["t"] / j["life"]
	var reach := sin(k * PI) * 3.2
	if reach <= 0.05:
		return
	var rng := RandomNumberGenerator.new()
	rng.seed = j["seed"]
	var at: Vector2 = j["at"]
	for i in 3:
		var base := at + Vector2(rng.randf_range(-3.0, 3.0), rng.randf_range(0.0, 1.5))
		var dir := Vector2(rng.randf_range(-0.5, 0.5), -1.0).normalized()
		WallDrawer.spike(g, base, dir, reach)
	if k < 0.35:
		g.disc(at + Vector2(0, -2), 1.0, Color(1.0, 0.4, 0.3, 0.8 * (1.0 - k / 0.35)), 6)


## Snowflakes drifting over the visible field while Freeze holds.
func _draw_snow(g: Geo) -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = 77
	var r := view_rect
	for i in 60:
		var x0 := rng.randf()
		var speed := rng.randf_range(8.0, 16.0)
		var y := fposmod(rng.randf() * r.size.y + _time * speed, r.size.y)
		var x := fposmod(x0 * r.size.x + sin(_time * 1.3 + i) * 4.0, r.size.x)
		g.disc(r.position + Vector2(x, y), rng.randf_range(0.4, 0.8), Color(0.92, 0.97, 1.0, 0.8 * frost), 5)
	g.rect(r, Color(0.55, 0.8, 1.0, 0.1 * frost))


static func _draw_zigzag(g: Geo, from: Vector2, to: Vector2, c: Color, seed_value: int, alpha: float) -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = seed_value
	var normal := (to - from).orthogonal().normalized()
	var prev := from
	var steps := 6
	for i in range(1, steps + 1):
		var p := from.lerp(to, float(i) / steps)
		if i < steps:
			p += normal * rng.randf_range(-3.0, 3.0)
		var a := alpha * (1.0 - 0.6 * float(i) / steps)
		g.line(prev, p, 1.0, Color(c.r, c.g, c.b, a))
		g.line(prev, p, 0.4, Color(1, 1, 1, a * 0.7))
		prev = p


func _draw_glow() -> void:
	for g in glows:
		_glow(g[0], g[1], g[2])
	var boost := sqrt(glow_boost)  # shots light up the field more after dark
	for s in shots:
		var k: float = s["t"] / s["life"]
		var c: Color = s["color"]
		c.a = minf(0.6 * (1.0 - k) * glow_boost, 1.0)
		match s["kind"]:
			"cannon":
				_glow(s["from"], 12.0 * boost, Color(1, 0.6, 0.2, minf(0.55 * (1.0 - k) * glow_boost, 1.0)))
			"keep":
				var head: Vector2 = s["from"].lerp(s["to"], minf(k * 1.5, 1.0))
				_glow(s["from"], 10.0 * boost, c)
				_glow(head, 12.0 * boost, Color(1.0, 0.6, 0.15, minf(0.8 * (1.0 - k) * glow_boost, 1.0)))
			_:
				_glow(s["from"], 7.0 * boost, c)
				_glow(s["to"], 5.0 * boost, c)
		if s["kind"] in ["arcane", "chain", "sniper", "keep"]:
			_glow(s["from"].lerp(s["to"], 0.35), 10.0 * boost, Color(c.r, c.g, c.b, c.a * 0.45))
	for b in blasts:
		var k: float = b["t"] / b["life"]
		_glow(b["at"], b["radius"] * 1.8 * boost, Color(1.0, 0.55, 0.15, minf(0.85 * (1.0 - k) * glow_boost, 1.0)))
	for b in bolts:
		if b["t"] < 0.0:
			continue
		var k: float = b["t"] / b["life"]
		_glow(b["to"], 16.0 * boost, Color(0.75, 0.7, 1.0, minf(0.9 * (1.0 - k) * glow_boost, 1.0)))


func _glow(at: Vector2, radius: float, color: Color) -> void:
	_glow_layer.draw_texture_rect(_glow_tex, Rect2(at - Vector2(radius, radius), Vector2(radius, radius) * 2.0), false, color)


## A soft white disc that fades to nothing at its edge (glows, range fill, courtyard).
static func soft_disc(inner: float = 0.0, mid_alpha: float = 0.35) -> Texture2D:
	var g := Gradient.new()
	g.set_color(0, Color(1, 1, 1, 1))
	g.set_color(1, Color(1, 1, 1, 0))
	g.add_point(clampf(inner + 0.35, 0.05, 0.95), Color(1, 1, 1, mid_alpha))
	var tex := GradientTexture2D.new()
	tex.gradient = g
	tex.fill = GradientTexture2D.FILL_RADIAL
	tex.fill_from = Vector2(0.5, 0.5)
	tex.fill_to = Vector2(1.0, 0.5)
	tex.width = 128
	tex.height = 128
	return tex
