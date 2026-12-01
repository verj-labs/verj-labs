class_name UpgradeCard
extends PanelContainer
## A compact upgrade card for the two-column grid: the name and "now → next" on the left, a
## square buy button on the right. Tapping anywhere but the button opens a sheet that explains
## what the upgrade does (`info`). Reads everything through callables, so refresh() re-asks.

var info := ""  ## what the thing does, for the info sheet ("" = no sheet)
var _name_fn: Callable
var _value_fn: Callable
var _label_fn: Callable
var _price_fn: Callable
var _wallet_fn: Callable
var _run: Callable
var _name: Label
var _value: Label
var _button: Button
var _press_at := Vector2.INF


static func make(name: Variant, value: Callable, label: Callable, price: Callable, wallet: Callable, run: Callable, kind: Kit.Btn = Kit.Btn.BUY, p_info: String = "") -> UpgradeCard:
	var c := UpgradeCard.new()
	c._name_fn = name if name is Callable else func() -> String: return str(name)
	c._value_fn = value
	c._label_fn = label
	c._price_fn = price
	c._wallet_fn = wallet
	c._run = run
	c.info = p_info
	c._build(kind)
	return c


func _build(kind: Kit.Btn) -> void:
	add_theme_stylebox_override("panel", Kit.card(12))
	size_flags_horizontal = Control.SIZE_EXPAND_FILL
	custom_minimum_size.y = 70
	mouse_filter = Control.MOUSE_FILTER_PASS
	var h := Kit.hbox(6)
	add_child(h)
	var v := Kit.vbox(0)
	v.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	v.alignment = BoxContainer.ALIGNMENT_CENTER
	v.mouse_filter = Control.MOUSE_FILTER_IGNORE
	h.add_child(v)
	_name = Kit.label("", 17, Pal.TEXT, Fonts.heading())
	_name.clip_text = true
	_name.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	v.add_child(_name)
	_value = Kit.label("", 14, Pal.TEXT_DIM, Fonts.semibold())
	_value.clip_text = true
	_value.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	v.add_child(_value)
	_button = Kit.button("", kind, 16, 58)
	_button.custom_minimum_size.x = 78
	Kit.tighten(_button, 3.0)
	_button.clip_text = true
	_button.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	_button.pressed.connect(_on_pressed)
	h.add_child(_button)
	refresh()


func _on_pressed() -> void:
	if _run.call():
		Input.vibrate_handheld(15)
		refresh()
	else:
		Sfx.play("denied")


## A tap on the card (not a drag of the list) opens the info sheet.
func _gui_input(event: InputEvent) -> void:
	if info == "":
		return
	# GUI controls get touches as emulated mouse events, so only the mouse event is handled
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		if event.pressed:
			_press_at = event.position
		elif _press_at != Vector2.INF and event.position.distance_to(_press_at) < 12.0:
			_press_at = Vector2.INF
			_open_info()


func _open_info() -> void:
	var screen := get_tree().root.get_child(get_tree().root.get_child_count() - 1) as Control
	if screen == null:
		return
	Sfx.play("click")
	var holder := [null]
	var body := Kit.vbox(12)
	body.add_child(Kit.heading(_name_fn.call(), 34, Pal.GOLD))
	body.add_child(Kit.para(info, 20, Pal.WHITE, Fonts.bold(), HORIZONTAL_ALIGNMENT_CENTER, true))
	body.add_child(Kit.para(_value_fn.call(), 22, Pal.GOLD, Fonts.heading(), HORIZONTAL_ALIGNMENT_CENTER, true))
	var row := Kit.hbox(10)
	var close := Kit.button("Close", Kit.Btn.SECONDARY, 24, 60)
	close.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	close.pressed.connect(func() -> void: holder[0].queue_free())
	row.add_child(close)
	var buy := Kit.button(_label_fn.call(), Kit.Btn.BUY, 24, 60)
	buy.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	var price: float = _price_fn.call()
	buy.disabled = price < 0.0 or float(_wallet_fn.call()) + 0.001 < price
	buy.pressed.connect(func() -> void:
		_on_pressed()
		holder[0].queue_free())
	row.add_child(buy)
	body.add_child(row)
	holder[0] = Kit.modal(screen, body, 440)


func refresh() -> void:
	_name.text = _name_fn.call()
	_value.text = _value_fn.call()
	_button.text = _label_fn.call()
	var price: float = _price_fn.call()
	_button.disabled = price < 0.0 or float(_wallet_fn.call()) + 0.001 < price
