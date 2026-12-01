class_name LipBox
extends StyleBox
## The chunky button look, drawn entirely inside the button's rect: an ink-outlined "lip" (the
## darker underside) fills the whole rect and the face sits on top of it, `lip` pixels shorter.
## The old look drew the lip as a hard shadow below the button, which spilled colour past the
## ink outline; this one never paints outside the rect.

var _under := StyleBoxFlat.new()
var _face := StyleBoxFlat.new()
var _lip := 0


static func make(fill: Color, lip_color: Color, lip_px: int, radius: int, outline: int, edge: Color) -> LipBox:
	var s := LipBox.new()
	s._lip = lip_px
	for b: StyleBoxFlat in [s._under, s._face]:
		b.border_color = edge
		b.set_border_width_all(outline)
		b.set_corner_radius_all(radius)
		b.corner_detail = 8
		b.anti_aliasing = true
	s._under.bg_color = lip_color
	s._face.bg_color = fill
	return s


func _draw(to_canvas_item: RID, rect: Rect2) -> void:
	if _lip > 0:
		_under.draw(to_canvas_item, rect)
	_face.draw(to_canvas_item, Rect2(rect.position, Vector2(rect.size.x, maxf(rect.size.y - _lip, 1.0))))
