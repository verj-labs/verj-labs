class_name BattlePanel
extends VBoxContainer
## The bottom of the battle screen: six icon tabs (Attack, Defense, Walls, Towers, Economy,
## Powers) over a body of upgrade cards in a two-column grid, each tab with an Auto-buy switch;
## or, after tapping the battlefield, the sheet of a tower, an empty foundation or a wall section.
## Tapping the open tab folds the body away so the whole battlefield shows; the tabs stay.
## The screen animates the fold (see `open` and BODY_HEIGHT).

signal close_slot
signal open_changed(open: bool)

const BODY_HEIGHT := 290.0
const TAB_ICONS := {"Attack": "attack", "Defense": "defense", "Walls": "walls", "Towers": "towers", "Economy": "economy", "Powers": "powers"}

var battle: Battle
var open := true
var _tab := "Attack"
var _slot := -1
var _section := Vector2i(-1, -1)  ## (ring, segment) of a selected wall section
var _slot_built := false
var _tab_buttons := {}
var _tabs_row: HBoxContainer
var body: Control  ## folds away; the screen sets its height
var _header: HBoxContainer
var _header_label: Label
var _list: VBoxContainer
var _scroll: TouchScroll
var _refreshers: Array = []  ## cards and rows with a refresh() method
var _auto_switch: Switch
var _auto_label: Label
var _refresh_timer := 0.0


func _init(p_battle: Battle) -> void:
	battle = p_battle
	add_theme_constant_override("separation", 8)
	_tabs_row = Kit.hbox(6)
	add_child(_tabs_row)
	for t in Upgrades.TABS:
		var b := Kit.icon_button(TAB_ICONS[t], Kit.Btn.TAB, 52, 30)
		b.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		b.tooltip_text = t
		b.pressed.connect(_tab_pressed.bind(t))
		_tabs_row.add_child(b)
		_tab_buttons[t] = b
	body = Kit.vbox(8)
	body.clip_contents = true
	body.custom_minimum_size.y = BODY_HEIGHT
	add_child(body)
	_header = Kit.hbox(8)
	_header_label = Kit.heading("", 24, Pal.WHITE, HORIZONTAL_ALIGNMENT_LEFT)
	_header_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_header_label.clip_text = true
	_header.add_child(_header_label)
	var close := Kit.button("Done", Kit.Btn.SECONDARY, 20, 46)
	close.custom_minimum_size.x = 88
	close.pressed.connect(func() -> void: close_slot.emit())
	_header.add_child(close)
	body.add_child(_header)
	_scroll = TouchScroll.new()
	_scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	body.add_child(_scroll)
	_list = Kit.vbox(8)
	_list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_scroll.add_child(_list)
	_rebuild()


## The name of the tab showing (for tools and tests).
func tab() -> String:
	return _tab


func show_slot(index: int) -> void:
	_slot = index
	_section = Vector2i(-1, -1)
	if index >= 0:
		set_open(true)
	_rebuild()


func show_section(ring: int, seg: int) -> void:
	_slot = -1
	_section = Vector2i(ring, seg)
	set_open(true)
	_rebuild()


func set_open(value: bool) -> void:
	if value == open:
		return
	open = value
	open_changed.emit(open)
	_paint_tabs()


## A tab tap: the open tab folds the panel away (or back out); another tab opens on it.
func _tab_pressed(t: String) -> void:
	var focused := _slot >= 0 or _section.x > 0
	if t == _tab and not focused:
		set_open(not open)
		return
	_set_tab(t)
	set_open(true)


func _set_tab(t: String) -> void:
	_tab = t
	_slot = -1
	_section = Vector2i(-1, -1)
	close_slot.emit()
	_rebuild()


func _process(delta: float) -> void:
	_refresh_timer -= delta
	if _refresh_timer <= 0.0 and open:
		_refresh_timer = 0.15
		refresh()


func refresh() -> void:
	if _slot >= 0 and (battle.slots[_slot].tower != null) != _slot_built:
		_rebuild()  # the slot changed under us (built or sold elsewhere)
		return
	for r in _refreshers:
		if is_instance_valid(r):
			r.refresh()


func _paint_tabs() -> void:
	var focused := _slot >= 0 or _section.x > 0
	for t in Upgrades.TABS:
		var on: bool = t == _tab and open and not focused
		Kit.style_button(_tab_buttons[t], Kit.Btn.TAB_ON if on else Kit.Btn.TAB, 15)
		Kit.tighten(_tab_buttons[t], 0.0)


func _rebuild() -> void:
	for c in _list.get_children():
		c.queue_free()
	_refreshers.clear()
	_auto_switch = null
	var focused := _slot >= 0 or _section.x > 0
	_header.visible = focused
	_paint_tabs()
	_slot_built = _slot >= 0 and battle.slots[_slot].tower != null
	if _slot >= 0:
		_header_label.text = BattleRows.slot_title(battle, _slot)
		_add_rows(BattleRows.slot_rows(battle, _slot, _rebuild))
	elif _section.x > 0:
		_header_label.text = BattleRows.section_title(_section.x, _section.y)
		_add_rows(BattleRows.section_rows(battle, _section.x, _section.y, _rebuild))
	else:
		_build_tab()
	_scroll.scroll_vertical = 0


func _build_tab() -> void:
	var top := Kit.hbox(8)
	var title := Kit.heading(_tab, 26, Pal.WHITE, HORIZONTAL_ALIGNMENT_LEFT)
	title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	top.add_child(title)
	if _tab != "Powers":
		_auto_label = Kit.label("Auto-buy", 18, Pal.WHITE, Fonts.heading(), HORIZONTAL_ALIGNMENT_RIGHT, true)
		top.add_child(_auto_label)
		_auto_switch = Switch.new()
		_auto_switch.on = battle.auto_tabs.get(_tab, false)
		var tab_name := _tab
		_auto_switch.toggled.connect(func(on: bool) -> void: battle.set_auto(tab_name, on))
		top.add_child(_auto_switch)
	else:
		top.add_child(Kit.label("Auto-cast", 18, Pal.WHITE, Fonts.heading(), HORIZONTAL_ALIGNMENT_RIGHT, true))
	_list.add_child(top)
	if _tab == "Walls":
		_add_rows(BattleRows.wall_rows(battle))
	var cards: Array[Control]
	match _tab:
		"Powers": cards = BattleRows.power_cards(battle)
		"Towers": cards = BattleRows.tower_cards(battle)
		_: cards = BattleRows.upgrade_cards(battle, _tab)
	var grid := GridContainer.new()
	grid.columns = 2
	grid.add_theme_constant_override("h_separation", 8)
	grid.add_theme_constant_override("v_separation", 8)
	grid.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	for c in cards:
		grid.add_child(c)
		_refreshers.append(c)
	_list.add_child(grid)


func _add_rows(rows: Array) -> void:
	for r in rows:
		_list.add_child(r)
		_refreshers.append(r)
