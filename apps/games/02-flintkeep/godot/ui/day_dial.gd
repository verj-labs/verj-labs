class_name DayDial
extends Button
## A small time-of-day slider in the battle's corner: a track showing the whole day's sky
## (dawn, day, dusk, night) with the sun or moon gliding along it to where the day is now.
## Tapping it opens the time-of-day picker.

const SAMPLES := 24

var phase := 0.0:  ## 0..1 around the day loop (see DayNight.phase)
	set(value):
		if absf(value - phase) > 0.001:
			phase = value
			_art.queue_redraw()
var night := 0.0
var _art := Control.new()
var _colors := PackedColorArray()


func _init() -> void:
	flat = true
	focus_mode = Control.FOCUS_NONE
	custom_minimum_size = Vector2(96, 30)
	tooltip_text = "Time of day"
	_art.set_anchors_preset(Control.PRESET_FULL_RECT)
	_art.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_art.draw.connect(_draw_art)
	add_child(_art)
	for i in SAMPLES + 1:
		var look: Dictionary = DayNight.look(float(i) / SAMPLES)
		var sky: Color = look.get("tint", Color.WHITE)
		_colors.append(sky.darkened(0.1))


func _draw_art() -> void:
	var r := Rect2(Vector2(0, 4), Vector2(size.x, size.y - 8))
	var radius := r.size.y / 2.0
	var frame := StyleBoxFlat.new()
	frame.bg_color = Pal.INK
	frame.set_corner_radius_all(int(radius) + 2)
	frame.anti_aliasing = true
	_art.draw_style_box(frame, r.grow(2.5))
	# the day's colours as thin slices across the track
	var inner := r.grow(-1.0)
	var w := inner.size.x / SAMPLES
	for i in SAMPLES:
		var a := inner.position + Vector2(w * i, 0)
		_art.draw_rect(Rect2(a, Vector2(w + 0.6, inner.size.y)), _colors[i].lerp(_colors[i + 1], 0.5))
	# rounded ends: paint the corners back with the frame
	var cap := StyleBoxFlat.new()
	cap.draw_center = false
	cap.border_color = Pal.INK
	cap.set_border_width_all(3)
	cap.set_corner_radius_all(int(radius) + 2)
	cap.anti_aliasing = true
	_art.draw_style_box(cap, r.grow(1.0))
	# the sun or moon at the current time
	var x := inner.position.x + inner.size.x * phase
	var c := Vector2(clampf(x, radius + 2.0, size.x - radius - 2.0), size.y / 2.0)
	_art.draw_circle(c, radius + 3.0, Pal.INK, true, -1.0, true)
	if night > 0.5:
		_art.draw_circle(c, radius, Color("#f4f1ff"), true, -1.0, true)
		_art.draw_circle(c + Vector2(radius * 0.45, -radius * 0.35), radius * 0.85, _colors[int(phase * SAMPLES)], true, -1.0, true)
	else:
		_art.draw_circle(c, radius, Color("#ffd23f"), true, -1.0, true)
		_art.draw_circle(c + Vector2(-radius * 0.3, -radius * 0.3), radius * 0.35, Color(1, 1, 1, 0.6), true, -1.0, true)
