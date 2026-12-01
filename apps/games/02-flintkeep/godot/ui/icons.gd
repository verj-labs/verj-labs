class_name Icons
extends Control
## Small UI icons drawn in code (tabs, pause, info, speed): crisp at any size, outlined in ink
## like the rest of the art, and with no import step. Use Icons.make("attack", 30).
##
## Names: attack, defense, walls, towers, economy, powers, pause, info, speed, close.

var icon := ""
var color := Pal.WHITE
var outline := Pal.INK


static func make(p_icon: String, size: float = 28.0, p_color: Color = Pal.WHITE) -> Icons:
	var i := Icons.new()
	i.icon = p_icon
	i.color = p_color
	i.custom_minimum_size = Vector2(size, size)
	i.mouse_filter = Control.MOUSE_FILTER_IGNORE
	return i


func set_icon(p_icon: String, p_color: Color = color) -> void:
	icon = p_icon
	color = p_color
	queue_redraw()


func _draw() -> void:
	var s := minf(size.x, size.y)
	var o := (size - Vector2(s, s)) / 2.0
	draw_set_transform(o, 0.0, Vector2(s / 100.0, s / 100.0))  # every icon is drawn on a 100x100 grid
	match icon:
		"attack": _sword()
		"defense": _shield()
		"walls": _wall()
		"towers": _tower()
		"economy": _coins()
		"powers": _bolt()
		"pause": _pause()
		"info": _info()
		"speed": _speed()
		"close": _close()


func _shape(points: PackedVector2Array, fill: Color, width: float = 9.0) -> void:
	var closed := points.duplicate()
	closed.append(points[0])
	draw_polyline(closed, outline, width * 2.0, true)
	draw_colored_polygon(points, fill)


func _round_rect(r: Rect2, radius: float, fill: Color, width: float = 9.0) -> void:
	var box := StyleBoxFlat.new()
	box.bg_color = fill
	box.border_color = outline
	box.set_border_width_all(int(width))
	box.set_corner_radius_all(int(radius))
	box.corner_detail = 6
	box.anti_aliasing = true
	draw_style_box(box, r.grow(width * 0.5))


func _sword() -> void:
	var blade := PackedVector2Array([Vector2(78, 10), Vector2(90, 10), Vector2(90, 22), Vector2(40, 72), Vector2(28, 60)])
	_shape(blade, color.lerp(Color("#dfe8ff"), 0.4))
	_shape(PackedVector2Array([Vector2(20, 54), Vector2(46, 80), Vector2(40, 86), Vector2(14, 60)]), Color("#ffc22e"), 7.0)
	_shape(PackedVector2Array([Vector2(26, 72), Vector2(32, 78), Vector2(16, 94), Vector2(10, 88)]), Color("#b8602a"), 7.0)


func _shield() -> void:
	var p := PackedVector2Array([Vector2(50, 8), Vector2(86, 20), Vector2(82, 58), Vector2(50, 92), Vector2(18, 58), Vector2(14, 20)])
	_shape(p, Color("#4aa3ff"))
	var inner := PackedVector2Array([Vector2(50, 24), Vector2(70, 31), Vector2(67, 56), Vector2(50, 74)])
	draw_colored_polygon(inner, Color(1, 1, 1, 0.45))


func _wall() -> void:
	_round_rect(Rect2(10, 30, 80, 58), 6, Color("#cfc8e6"))
	for i in 3:  # battlements
		_round_rect(Rect2(12 + i * 30, 14, 16, 18), 3, Color("#cfc8e6"), 7.0)
	for y in [48.0, 68.0]:
		draw_line(Vector2(14, y), Vector2(86, y), outline, 5.0, true)
	for x in [34.0, 66.0]:
		draw_line(Vector2(x, 34), Vector2(x, 48), outline, 5.0, true)
		draw_line(Vector2(x - 16, 48), Vector2(x - 16, 68), outline, 5.0, true)


func _tower() -> void:
	_round_rect(Rect2(28, 34, 44, 56), 6, Color("#cfc8e6"))
	_shape(PackedVector2Array([Vector2(50, 6), Vector2(80, 36), Vector2(20, 36)]), Color("#f2463c"))
	_round_rect(Rect2(43, 60, 14, 22), 6, Color("#4a2a16"), 6.0)


func _coins() -> void:
	for i in 3:
		var y := 72.0 - i * 18.0
		_round_rect(Rect2(14, y, 60, 18), 9, Color("#ffc22e"), 7.0)
	draw_circle(Vector2(70, 36), 24, outline)
	draw_circle(Vector2(70, 36), 18, Color("#ffd84a"))
	draw_circle(Vector2(70, 36), 9, Color("#e0a020"))


func _bolt() -> void:
	var p := PackedVector2Array([Vector2(58, 6), Vector2(22, 56), Vector2(46, 56), Vector2(38, 94), Vector2(78, 40), Vector2(54, 40), Vector2(66, 6)])
	_shape(p, Color("#ffd84a"))


func _pause() -> void:
	_round_rect(Rect2(24, 18, 18, 64), 7, color)
	_round_rect(Rect2(58, 18, 18, 64), 7, color)


func _info() -> void:
	draw_circle(Vector2(50, 50), 44, outline)
	draw_circle(Vector2(50, 50), 37, Color("#4aa3ff"))
	draw_circle(Vector2(50, 30), 8, Pal.WHITE)
	draw_line(Vector2(50, 46), Vector2(50, 74), Pal.WHITE, 14.0, true)


func _speed() -> void:
	for dx in [0.0, 30.0]:
		_shape(PackedVector2Array([Vector2(18 + dx, 20), Vector2(52 + dx, 50), Vector2(18 + dx, 80)]), color, 7.0)


func _close() -> void:
	draw_line(Vector2(22, 22), Vector2(78, 78), outline, 26.0, true)
	draw_line(Vector2(78, 22), Vector2(22, 78), outline, 26.0, true)
	draw_line(Vector2(22, 22), Vector2(78, 78), color, 12.0, true)
	draw_line(Vector2(78, 22), Vector2(22, 78), color, 12.0, true)
