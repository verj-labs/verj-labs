class_name ResearchScreen
extends Control
## Spend coins on permanent upgrades: the Workshop (stat levels) and the Labs (unlocks), both
## researched in a lab over time. Research keeps going while the game is closed, and can be
## opened mid-battle. You start with one lab and can buy up to ten with gems; gems also finish
## research early.

signal back

const GROUP_ICONS := {"Command": "keep", "Labs": "gem", "Arsenal": "cannon", "Powers": "arcane", "Fortress": "slot"}
const LAB_LIST_MAX := 176.0  ## more labs than fit scroll inside their box

var _coins_label: Label
var _lab_rows: Array = []  ## [meter, finish-with-gems button]
var _lab_list: VBoxContainer
var _slot_button: Button
var _gems_label: Label
var _rows: Array[UpgradeRow] = []
var _refresh_timer := 0.0
var _tab_workshop: Button
var _tab_labs: Button
var _workshop_list: VBoxContainer
var _labs_list: VBoxContainer
var _labs_box: Control


func _init() -> void:
	set_anchors_preset(Control.PRESET_FULL_RECT)


func _ready() -> void:
	add_child(Kit.backdrop())
	var margin := SafeMargin.new(16)
	add_child(margin)
	var col := Kit.vbox(10)
	margin.add_child(col)

	var top := Kit.hbox(10)
	var back_button := Kit.button("<", Kit.Btn.SECONDARY, 30, 58)
	back_button.custom_minimum_size.x = 64
	back_button.pressed.connect(func() -> void: back.emit())
	top.add_child(back_button)
	var title := Kit.heading("Upgrades", 40, Pal.WHITE, HORIZONTAL_ALIGNMENT_LEFT)
	title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	top.add_child(title)
	var pill: Array = Kit.pill("coin", Pal.GOLD)
	_coins_label = pill[1]
	top.add_child(pill[0])
	var gem_pill: Array = Kit.pill("gem", Pal.ARCANE)
	_gems_label = gem_pill[1]
	top.add_child(gem_pill[0])
	col.add_child(top)

	var tabs := Kit.hbox(6)
	_tab_workshop = Kit.button("Workshop", Kit.Btn.TAB_ON, 22, 50)
	_tab_labs = Kit.button("Labs", Kit.Btn.TAB, 22, 50)
	for b in [_tab_workshop, _tab_labs]:
		b.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		tabs.add_child(b)
	_tab_workshop.pressed.connect(_show.bind(true))
	_tab_labs.pressed.connect(_show.bind(false))
	col.add_child(tabs)
	var labs := Kit.panel_container(Kit.wood())
	_labs_box = labs
	var lab_scroll := TouchScroll.new()
	lab_scroll.name = "LabScroll"
	labs.add_child(lab_scroll)
	_lab_list = Kit.vbox(8)
	_lab_list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	lab_scroll.add_child(_lab_list)
	col.add_child(labs)
	_build_labs()

	var frame := Kit.panel_container(Kit.wood())
	frame.size_flags_vertical = Control.SIZE_EXPAND_FILL
	col.add_child(frame)
	var scroll := TouchScroll.new()
	frame.add_child(scroll)
	var holder := Kit.vbox(8)
	holder.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.add_child(holder)
	_workshop_list = Kit.vbox(8)
	holder.add_child(_workshop_list)
	_workshop_list.add_child(Kit.label("Permanent upgrades, researched in a lab. They stack.", 18, Pal.WHITE, Fonts.bold(), HORIZONTAL_ALIGNMENT_CENTER, true))
	for id in Workshop.ORDER:
		var row := _workshop_row(id)
		_workshop_list.add_child(row)
		_rows.append(row)
	var list := Kit.vbox(8)
	list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	holder.add_child(list)
	_labs_list = list
	for group in Research.GROUPS:
		var header := Kit.hbox(10)
		header.custom_minimum_size.y = 48
		header.add_child(Kit.icon(GROUP_ICONS[group], 30))
		header.add_child(Kit.heading(group, 28, Pal.WHITE, HORIZONTAL_ALIGNMENT_LEFT))
		list.add_child(header)
		for id in Research.ids_in(group):
			var row := _row(id)
			list.add_child(row)
			_rows.append(row)
	Profile.changed.connect(_refresh)
	_show(true)
	_refresh()


func _show(workshop: bool) -> void:
	_workshop_list.visible = workshop
	_labs_list.visible = not workshop
	Kit.style_button(_tab_workshop, Kit.Btn.TAB_ON if workshop else Kit.Btn.TAB, 22)
	Kit.style_button(_tab_labs, Kit.Btn.TAB if workshop else Kit.Btn.TAB_ON, 22)


func _workshop_row(id: String) -> UpgradeRow:
	var data := Profile.data
	var item: Dictionary = Workshop.ITEMS[id]
	var title := func() -> String: return "%s  ·  Lv %d" % [item["name"], data.workshop_level(id)]
	var detail := func() -> String:
		return Workshop.describe(id, data.workshop_level(id)) + "   ·   " + Num.duration(data.workshop_seconds(id)).to_lower()
	var research_price := func() -> float:
		var block := data.workshop_blocker(id)
		return -1.0 if block != "" and block != "NEED COINS" else data.workshop_research_cost(id)
	var research_label := func() -> String:
		match data.workshop_blocker(id):
			"MAX": return "Max"
			"IN LAB": return "In lab"
			"LABS BUSY": return "Busy"
		return Num.fmt(data.workshop_research_cost(id))
	var research := func() -> bool:
		var ok: bool = Profile.start_workshop_research(id)
		if ok:
			_build_labs()
		return ok
	var lab_it := {"label": research_label, "price": research_price, "run": research, "kind": Kit.Btn.PRIMARY, "wallet": func() -> float: return data.coins}
	return UpgradeRow.make(title, detail, [lab_it], Pal.TEXT)


func _row(id: String) -> UpgradeRow:
	var data := Profile.data
	var title := func() -> String:
		var item: Dictionary = Research.ITEMS[id]
		if int(item["max"]) == 1:
			return item["name"]
		return "%s  ·  Lv %d" % [item["name"], data.level(id)]
	var detail := func() -> String:
		var text := Research.describe(id, data.level(id))
		if not data.is_maxed(id):
			text += "   ·   " + Num.duration(data.next_seconds(id)).to_lower()
		return text
	var price := func() -> float:
		var block := data.blocker(id)
		return -1.0 if block != "" and block != "NEED COINS" else data.next_cost(id)
	var label := func() -> String:
		match data.blocker(id):
			"MAX": return "Done"
			"IN LAB": return "In lab"
			"LABS BUSY": return "Busy"
		if data.blocker(id).begins_with("NEEDS"):
			return "Locked"
		return Num.fmt(data.next_cost(id))
	var action := {"label": label, "price": price, "run": Profile.start_research.bind(id), "kind": Kit.Btn.PRIMARY,
		"wallet": func() -> float: return data.coins}
	var icon := id if Defs.WEAPONS.has(id) else ("arcane" if id.begins_with("power_") else "")
	var row := UpgradeRow.make(title, detail, [action], Pal.TEXT, icon)
	row.acted.connect(_refresh)
	return row


func _process(delta: float) -> void:
	_refresh_timer -= delta
	if _refresh_timer <= 0.0:
		_refresh_timer = 0.25
		_refresh()


## One row per lab slot (progress, finish with coins or gems), then "buy a lab slot".
func _build_labs() -> void:
	for c in _lab_list.get_children():
		c.queue_free()
	_lab_rows.clear()
	for i in Profile.data.labs.size():
		var row := Kit.hbox(6)
		var m := Meter.new(Color("#b45cff"), 40, 16)
		m.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		row.add_child(m)
		var gem_btn := Kit.button("", Kit.Btn.SECONDARY, 16, 44)
		gem_btn.custom_minimum_size.x = 96
		gem_btn.pressed.connect(_finish.bind(i))
		row.add_child(gem_btn)
		_lab_list.add_child(row)
		_lab_rows.append([m, gem_btn])
	var price := Profile.data.next_slot_gems()
	_slot_button = null
	if price >= 0:
		_slot_button = Kit.button("Buy lab slot %d: %d gems" % [Profile.data.labs.size() + 1, price], Kit.Btn.SECONDARY, 18, 46)
		_slot_button.pressed.connect(func() -> void:
			if Profile.data.buy_lab_slot():
				Sfx.play("upgrade", 0.0)
				Profile.save_game()
				Profile.changed.emit()
				_build_labs()
			else:
				Sfx.play("denied"))
		_lab_list.add_child(_slot_button)
	var rows := _lab_rows.size() + (1 if _slot_button != null else 0)
	var scroll := _labs_box.get_node("LabScroll") as Control
	scroll.custom_minimum_size.y = minf(rows * 52.0, LAB_LIST_MAX)


func _finish(lab: int) -> void:
	var data := Profile.data
	var ok := data.finish_with_gems(lab, Profile.now())
	if ok:
		Sfx.play("research_done", 0.0)
		Profile.save_game()
		Profile.changed.emit()
	else:
		Sfx.play("denied")


func _lab_name(id: String) -> String:
	if id.begins_with(ProfileData.WORKSHOP_PREFIX):
		return Workshop.ITEMS[id.trim_prefix(ProfileData.WORKSHOP_PREFIX)]["name"]
	return Research.ITEMS[id]["name"]


func _refresh() -> void:
	var data := Profile.data
	_coins_label.text = Num.fmt(data.coins)
	_gems_label.text = str(data.gems)
	if _lab_rows.size() != data.labs.size():
		_build_labs()
	var now := Profile.now()
	for i in _lab_rows.size():
		var m: Meter = _lab_rows[i][0]
		var gem_btn: Button = _lab_rows[i][1]
		var id: String = data.labs[i]["id"]
		if id == "":
			m.set_state(0.0, "Lab %d is idle" % (i + 1))
			gem_btn.visible = false
			continue
		var total: float = maxf(float(data.labs[i].get("total", 0.0)), 1.0)
		var left := data.seconds_left(i, now)
		m.set_state(1.0 - left / total, "%s  ·  %s" % [_lab_name(id), Num.duration(left).to_lower()])
		var gems := data.finish_gem_cost(i, now)
		gem_btn.visible = true
		gem_btn.text = "%d gem%s" % [gems, "" if gems == 1 else "s"]
		gem_btn.disabled = gems > data.gems
	if _slot_button != null:
		_slot_button.disabled = data.gems < data.next_slot_gems()
	for r in _rows:
		r.refresh()
