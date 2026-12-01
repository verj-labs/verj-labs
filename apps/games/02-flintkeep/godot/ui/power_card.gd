class_name PowerCard
extends PanelContainer
## A power in the Powers tab: its name, what it does and when it is next ready, and a switch
## that lets it cast itself whenever it is ready (there is no manual cast button: the game is
## meant to keep playing itself). Locked powers say where to unlock them.

var battle: Battle
var id := ""
var _status: Label
var _switch: Switch


static func make(b: Battle, p_id: String) -> PowerCard:
	var c := PowerCard.new()
	c.battle = b
	c.id = p_id
	c._build()
	return c


func _build() -> void:
	add_theme_stylebox_override("panel", Kit.card(12))
	size_flags_horizontal = Control.SIZE_EXPAND_FILL
	custom_minimum_size.y = 70
	var p: Dictionary = Powers.LIST[id]
	var h := Kit.hbox(6)
	add_child(h)
	var v := Kit.vbox(0)
	v.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	v.alignment = BoxContainer.ALIGNMENT_CENTER
	h.add_child(v)
	var name := Kit.label(p["name"], 17, Pal.TEXT, Fonts.heading())
	name.clip_text = true
	v.add_child(name)
	var about := Kit.label(p["about"], 13, Pal.TEXT_DIM, Fonts.semibold())
	about.clip_text = true
	about.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	v.add_child(about)
	_status = Kit.label("", 13, Pal.TEXT, Fonts.bold())
	_status.clip_text = true
	v.add_child(_status)
	_switch = Switch.new()
	_switch.on = battle.power_auto[id]
	_switch.toggled.connect(func(on: bool) -> void: battle.power_auto[id] = on)
	h.add_child(_switch)
	refresh()


func refresh() -> void:
	var lvl := battle.power_level(id)
	_switch.disabled = lvl < 1
	if lvl < 1:
		_status.text = "Unlock it in the labs"
		_switch.on = false
		return
	_switch.on = battle.power_auto[id]
	var cd: float = battle.power_cd[id]
	var every := "every %ds" % int(Powers.cooldown(id, lvl))
	if not battle.power_auto[id]:
		_status.text = "Off  ·  " + every
	elif cd <= 0.0:
		_status.text = "Ready  ·  " + every
	else:
		_status.text = "In %ds  ·  %s" % [int(ceil(cd)), every]
