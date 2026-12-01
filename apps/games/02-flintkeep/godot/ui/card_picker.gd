class_name CardPicker
extends Control
## The card choice over the battle: three drawn cards side by side, each framed in its rarity's
## colour (Flint, Steel, Gilded, Starforged), with what it does and how long it lasts. Tap one
## to take it. A timer picks one at random if nobody chooses (the game keeps playing itself).

signal reroll

const CARD_SIZE := Vector2(156, 250)
const KIND_NAMES := {"surge": "Surge", "boon": "Boon", "work": "Fortress"}
const KIND_ICONS := {"surge": "speed", "boon": "defense", "work": "towers"}

var battle: Battle
var _timer: Label
var _cards: Array[Control] = []
var _age := 0.0


static func make(b: Battle) -> CardPicker:
	var p := CardPicker.new()
	p.battle = b
	p._build()
	return p


func _build() -> void:
	set_anchors_preset(Control.PRESET_FULL_RECT)
	var dim := Kit.color_rect(Color(0.05, 0.04, 0.1, 0.72))
	dim.set_anchors_preset(Control.PRESET_FULL_RECT)
	dim.mouse_filter = Control.MOUSE_FILTER_STOP
	add_child(dim)
	var center := CenterContainer.new()
	center.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(center)
	var col := Kit.vbox(14)
	center.add_child(col)
	col.add_child(Kit.heading("Choose a card", 40, Pal.GOLD))
	_timer = Kit.label("", 18, Pal.WHITE, Fonts.bold(), HORIZONTAL_ALIGNMENT_CENTER, true)
	col.add_child(_timer)
	var row := Kit.hbox(10)
	row.alignment = BoxContainer.ALIGNMENT_CENTER
	col.add_child(row)
	for i in battle.card_offer.size():
		var card := _card(battle.card_offer[i], i)
		row.add_child(card)
		_cards.append(card)
	var again := Kit.button("New cards: %d gems" % Cards.REROLL_GEMS, Kit.Btn.SECONDARY, 20, 54)
	again.disabled = Profile.data.gems < Cards.REROLL_GEMS
	again.pressed.connect(func() -> void: reroll.emit())
	col.add_child(again)


func _process(delta: float) -> void:
	_age += delta
	_timer.text = "Picked for you in %ds" % int(ceil(maxf(battle.card_time, 0.0)))
	# deal the cards in: each rises and fades in a moment after the last
	for i in _cards.size():
		var t := clampf((_age - i * 0.12) / 0.35, 0.0, 1.0)
		var ease_t := 1.0 - pow(1.0 - t, 3.0)
		_cards[i].modulate.a = t
		_cards[i].position.y = (1.0 - ease_t) * 60.0


func _card(id: String, index: int) -> Control:
	var c: Dictionary = Cards.LIST[id]
	var rarity: Dictionary = Cards.RARITIES[c["rarity"]]
	var holder := Control.new()  # lets the card slide while the row keeps its place
	holder.custom_minimum_size = CARD_SIZE
	var face := CardFace.new()
	face.rarity = c["rarity"]
	face.custom_minimum_size = CARD_SIZE
	face.size = CARD_SIZE
	holder.add_child(face)
	var v := Kit.vbox(4)
	v.position = Vector2(12, 12)
	v.size = CARD_SIZE - Vector2(24, 24)
	v.mouse_filter = Control.MOUSE_FILTER_IGNORE
	face.add_child(v)
	var tag := Kit.label(str(rarity["name"]).to_upper(), 13, Color(rarity["edge"]).darkened(0.2), Fonts.heading(), HORIZONTAL_ALIGNMENT_CENTER)
	v.add_child(tag)
	var emblem := Icons.make(KIND_ICONS[c["kind"]], 54)
	emblem.size_flags_horizontal = Control.SIZE_SHRINK_CENTER
	v.add_child(emblem)
	var name := Kit.para(c["name"], 21, Pal.TEXT, Fonts.heading(), HORIZONTAL_ALIGNMENT_CENTER)
	v.add_child(name)
	var kind: String = KIND_NAMES[c["kind"]]
	if c["kind"] == "surge":
		kind += " · %d waves" % int(c["waves"])
	elif c["kind"] == "boon":
		kind += " · this run"
	v.add_child(Kit.label(kind, 13, Pal.TEXT_DIM, Fonts.bold(), HORIZONTAL_ALIGNMENT_CENTER))
	var about := Kit.para(c["about"], 15, Pal.TEXT, Fonts.semibold(), HORIZONTAL_ALIGNMENT_CENTER)
	v.add_child(about)
	var taken := int(battle.cards_taken.get(id, 0))
	if taken > 0:
		v.add_child(Kit.label("Taken ×%d" % taken, 12, Pal.TEXT_DIM, Fonts.bold(), HORIZONTAL_ALIGNMENT_CENTER))
	face.gui_input.connect(func(event: InputEvent) -> void:
		if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and not event.pressed:
			Input.vibrate_handheld(20)
			Sfx.play("upgrade", 0.0)
			battle.choose_card(id))
	return holder


## The card itself: a cream face in a thick frame of its rarity's colour; rarer cards shimmer.
class CardFace:
	extends Control
	var rarity := "flint"
	var _t := 0.0

	func _init() -> void:
		mouse_filter = Control.MOUSE_FILTER_STOP

	func _process(delta: float) -> void:
		if rarity in ["gilded", "starforged"]:
			_t += delta
			queue_redraw()

	func _draw() -> void:
		var info: Dictionary = Cards.RARITIES[rarity]
		var edge := Color(info["edge"])
		var fill := Color(info["color"])
		var r := Rect2(Vector2.ZERO, size)
		var frame := StyleBoxFlat.new()
		frame.bg_color = fill
		frame.border_color = Pal.INK
		frame.set_border_width_all(4)
		frame.border_width_bottom = 9
		frame.set_corner_radius_all(16)
		frame.anti_aliasing = true
		draw_style_box(frame, r)
		var inner := StyleBoxFlat.new()
		inner.bg_color = Color("#fff6e4")
		inner.border_color = edge
		inner.set_border_width_all(3)
		inner.set_corner_radius_all(11)
		inner.anti_aliasing = true
		draw_style_box(inner, Rect2(Vector2(8, 8), size - Vector2(16, 21)))
		if rarity in ["gilded", "starforged"]:  # a band of light sweeping across
			var x := fposmod(_t * 120.0, size.x + 160.0) - 80.0
			var band := PackedVector2Array([Vector2(x, 10), Vector2(x + 26, 10), Vector2(x - 34, size.y - 14), Vector2(x - 60, size.y - 14)])
			var clipped := Geometry2D.intersect_polygons(band, PackedVector2Array([Vector2(10, 10), Vector2(size.x - 10, 10), Vector2(size.x - 10, size.y - 14), Vector2(10, size.y - 14)]))
			for poly in clipped:
				draw_colored_polygon(poly, Color(1, 1, 1, 0.35))
		if rarity == "starforged":
			for k in 6:
				var a := _t * 1.3 + k * TAU / 6.0
				var p := size / 2.0 + Vector2(cos(a) * size.x * 0.42, sin(a * 1.3) * size.y * 0.44)
				draw_circle(p, 2.5 + sin(_t * 4.0 + k) * 1.2, Color(1, 1, 1, 0.8))
