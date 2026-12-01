class_name Switch
extends Control
## An on/off switch: a rounded track (green when on) with a knob that slides across.
## Emits `toggled(on)` when tapped; `on` can also be set from code.

signal toggled(on: bool)

var on := false:
	set(value):
		on = value
		queue_redraw()
var disabled := false:
	set(value):
		disabled = value
		queue_redraw()
var _knob := 0.0  ## 0 = off position, 1 = on (animated)


func _init() -> void:
	custom_minimum_size = Vector2(66, 38)
	mouse_filter = Control.MOUSE_FILTER_STOP
	size_flags_vertical = Control.SIZE_SHRINK_CENTER


func _process(delta: float) -> void:
	var target := 1.0 if on else 0.0
	if not is_equal_approx(_knob, target):
		_knob = move_toward(_knob, target, delta * 8.0)
		queue_redraw()


func _gui_input(event: InputEvent) -> void:
	if disabled:
		return
	var tap: bool = event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and event.pressed
	if tap:
		on = not on
		Sfx.play("click")
		Input.vibrate_handheld(10)
		toggled.emit(on)
		accept_event()


func _draw() -> void:
	var h := minf(size.y, 34.0)
	var r := Rect2(Vector2(0, (size.y - h) / 2.0), Vector2(size.x, h))
	var off_col := Color("#b9ab98")
	var on_col := Color("#5fd13f")
	var track := StyleBoxFlat.new()
	track.bg_color = (off_col.lerp(on_col, _knob)).darkened(0.25 if disabled else 0.0)
	track.border_color = Pal.INK
	track.set_border_width_all(3)
	track.set_corner_radius_all(int(h / 2.0))
	track.anti_aliasing = true
	draw_style_box(track, r)
	var kr := h / 2.0 - 5.0
	var x := lerpf(r.position.x + h / 2.0, r.end.x - h / 2.0, _knob)
	var c := Vector2(x, r.position.y + h / 2.0)
	draw_circle(c, kr + 2.5, Pal.INK, true, -1.0, true)
	draw_circle(c, kr, Pal.WHITE if not disabled else Color("#ddd4c6"), true, -1.0, true)
