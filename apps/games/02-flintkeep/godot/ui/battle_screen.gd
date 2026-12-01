class_name BattleScreen
extends Control
## A run. The battlefield fills the whole screen, edge to edge (under the Dynamic Island and the
## home bar). Floating over its top: cash, coins, speed, lab and pause, then the time-of-day dial,
## running card surges and a boss bar. At the bottom a wood dock: the Keep's health, the wave
## and its threat (a raider's health and damage), the six tabs, and the upgrade panel, which
## folds away when its open tab is tapped again. Tap a foundation to build, a tower to upgrade
## it, a wall to see it; drag to look around and pinch to zoom (both spring back).
##
## The run is saved into the profile every wave and whenever the app goes to the background, so
## it can be continued from the menu. Coins are banked into the profile every wave as well.

signal finished(goto: String)  ## "menu", "research" or "again"

const FOLD_SECONDS := 0.25

var tier := 1
var battle: Battle
var view: BattleView

var _saved: Dictionary
var _banked := 0.0
var _cash_label: Label
var _coin_label: Label
var _speed_button: Button
var _hp_meter: Meter
var _wave_meter: Meter
var _threat_hp: Label
var _threat_hit: Label
var _panel: BattlePanel
var _banner: Label
var _banner_time := 0.0
var _field: Control
var _top: VBoxContainer
var _dock: PanelContainer
var _dock_style: StyleBoxFlat
var _overlay: Control
var _early_button: Button
var _boss_meter: Meter
var _surge_label: Label
var _picker: CardPicker
var _dial: DayDial
var _fold := 1.0  ## 1 = panel open, 0 = folded away (animated)
var _insets := Vector4.ZERO


func _init(p_tier: int, saved: Dictionary = {}) -> void:
	tier = p_tier
	_saved = saved
	set_anchors_preset(Control.PRESET_FULL_RECT)


func _ready() -> void:
	# live references: research and workshop levels finished mid-run apply at once
	if _saved.is_empty():
		battle = Battle.new(Profile.data.research, tier, 0, Profile.data.workshop)
	else:
		battle = Battle.from_dict(_saved, Profile.data.research, Profile.data.workshop)
		tier = battle.tier
	_banked = battle.coins_earned  # coins of a continued run were banked as it went
	Profile.changed.connect(battle.refresh_unlocks)
	Profile.data.refresh_missions(Missions.today())
	var bg := Kit.color_rect(Pal.GRASS_DARK)
	bg.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(bg)
	add_child(_build_field())
	add_child(_build_top())
	add_child(_build_dock())
	_banner = Kit.heading("", 48, Pal.WHITE)
	_banner.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_banner.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART  # long enemy names wrap instead of running off screen
	add_child(_banner)
	_show_banner("Wave %d" % battle.wave if _saved.is_empty() else "Welcome back!\nWave %d" % battle.wave, Pal.WHITE)
	_apply_insets()
	get_viewport().size_changed.connect(_apply_insets)
	_update_hud()
	if not battle.card_offer.is_empty():
		_offer_cards.call_deferred()


func _apply_insets() -> void:
	_insets = SafeMargin.insets(get_viewport())
	_dock_style.content_margin_bottom = 8 + _insets.w
	_dock_style.content_margin_left = 12 + _insets.x
	_dock_style.content_margin_right = 12 + _insets.z


# --- Building the screen ------------------------------------------------------------------

func _build_field() -> Control:
	_field = Control.new()
	_field.clip_contents = true
	_field.set_anchors_preset(Control.PRESET_FULL_RECT)
	view = BattleView.new()
	_field.add_child(view)
	view.setup(battle)
	view.day_mode = Profile.data.day_mode
	view.event.connect(_on_battle_event)
	view.tapped.connect(_on_tap)
	_field.gui_input.connect(view.field_input)
	return _field


func _build_top() -> Control:
	_top = Kit.vbox(6)
	_top.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var row := Kit.hbox(8)
	row.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_top.add_child(row)
	var cash: Array = Kit.pill("cash", Pal.CASH)
	_cash_label = cash[1]
	_cash_label.add_theme_font_size_override("font_size", 26)
	_cash_label.custom_minimum_size.x = 96
	row.add_child(cash[0])
	var coins: Array = Kit.pill("coin", Pal.GOLD)
	_coin_label = coins[1]
	_coin_label.add_theme_font_size_override("font_size", 22)
	row.add_child(coins[0])
	row.add_child(Kit.spacer(true))
	_speed_button = Kit.button("1x", Kit.Btn.SECONDARY, 20, 48)
	_speed_button.custom_minimum_size.x = 62
	Kit.tighten(_speed_button, 4.0)
	_speed_button.pressed.connect(_open_speed)
	row.add_child(_speed_button)
	var lab := Kit.button("Lab", Kit.Btn.PRIMARY, 20, 48)
	lab.custom_minimum_size.x = 58
	Kit.tighten(lab, 4.0)
	lab.pressed.connect(_open_lab)
	row.add_child(lab)
	var pause := Kit.icon_button("pause", Kit.Btn.PRIMARY, 48, 24)
	pause.pressed.connect(_pause)
	row.add_child(pause)
	var second := Kit.hbox(8)
	second.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_top.add_child(second)
	_surge_label = Kit.label("", 15, Pal.GOLD, Fonts.heading(), HORIZONTAL_ALIGNMENT_LEFT, true)
	_surge_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_surge_label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	second.add_child(_surge_label)
	_dial = DayDial.new()
	_dial.pressed.connect(_open_day_picker)
	second.add_child(_dial)
	_boss_meter = Meter.new(Color("#ff7a2a"), 30, 16)
	_boss_meter.visible = false
	_top.add_child(_boss_meter)
	return _top


func _build_dock() -> Control:
	_dock = PanelContainer.new()
	_dock_style = Kit.box(Pal.WOOD, Pal.INK, 22, 3)
	_dock_style.border_width_bottom = 0
	_dock_style.border_width_left = 0
	_dock_style.border_width_right = 0
	_dock_style.corner_radius_bottom_left = 0
	_dock_style.corner_radius_bottom_right = 0
	_dock_style.content_margin_top = 10
	_dock.add_theme_stylebox_override("panel", _dock_style)
	var col := Kit.vbox(8)
	_dock.add_child(col)
	col.add_child(_build_bars())
	_panel = BattlePanel.new(battle)
	_panel.close_slot.connect(_select_slot.bind(-1))
	col.add_child(_panel)
	return _dock


## The Keep's health and the wave, right above the tabs: what to watch while upgrading.
func _build_bars() -> Control:
	var bars := Kit.hbox(6)
	bars.add_child(Kit.icon("heart", 26))
	_hp_meter = Meter.new(Color("#ff4d4d"), 32, 16)
	_hp_meter.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_hp_meter.size_flags_stretch_ratio = 1.2
	bars.add_child(_hp_meter)
	_wave_meter = Meter.new(Color("#3fb6ff"), 32, 16)
	_wave_meter.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	bars.add_child(_wave_meter)
	# the wave's threat: one raider's health and damage, coloured against what you have
	var threat := Kit.vbox(-2)
	threat.custom_minimum_size.x = 86
	threat.tooltip_text = "A raider this wave: its health, and the damage it deals a second"
	_threat_hp = Kit.label("", 15, Pal.WHITE, Fonts.heading(), HORIZONTAL_ALIGNMENT_LEFT, true)
	_threat_hit = Kit.label("", 15, Pal.WHITE, Fonts.heading(), HORIZONTAL_ALIGNMENT_LEFT, true)
	for pair in [[Kit.icon("heart", 16), _threat_hp], [Icons.make("attack", 16), _threat_hit]]:
		var line := Kit.hbox(3)
		line.add_child(pair[0])
		line.add_child(pair[1])
		threat.add_child(line)
	bars.add_child(threat)
	_early_button = Kit.icon_button("speed", Kit.Btn.BUY, 40, 20)
	_early_button.tooltip_text = "Call the next wave now for bonus cash"
	_early_button.pressed.connect(func() -> void: battle.call_next_wave())
	bars.add_child(_early_button)
	return bars


# --- Every frame ---------------------------------------------------------------------------

func _process(delta: float) -> void:
	_fold = move_toward(_fold, 1.0 if _panel.open else 0.0, delta / FOLD_SECONDS)
	var eased := _fold * _fold * (3.0 - 2.0 * _fold)
	_panel.body.custom_minimum_size.y = BattlePanel.BODY_HEIGHT * eased
	_panel.body.visible = _fold > 0.01
	_place()
	view.layout(_field.size, _top.position.y + _top.size.y, size.y - _dock.position.y)
	_dial.phase = view.day_phase()
	_dial.night = view.night_amount()
	_update_boss_bar()
	if _picker != null and battle.card_offer.is_empty():
		_picker.queue_free()
		_picker = null
	_update_hud()
	if _banner_time > 0.0:
		_banner_time -= delta
		_banner.modulate.a = clampf(_banner_time / 0.4, 0.0, 1.0)
	_banner.size.x = size.x
	_banner.position = Vector2(0, _top.position.y + _top.size.y + 20.0)


## Puts the floating top bar under the status bar and the dock on the bottom edge.
func _place() -> void:
	var w := size.x
	_top.position = Vector2(12 + _insets.x, _insets.y + 6)
	_top.size = Vector2(w - 24 - _insets.x - _insets.z, 0)
	_top.size.y = _top.get_combined_minimum_size().y
	var h := _dock.get_combined_minimum_size().y
	_dock.size = Vector2(w, h)
	_dock.position = Vector2(0, size.y - h)


func _update_hud() -> void:
	_cash_label.text = Num.cash(battle.cash)
	_coin_label.text = Num.fmt(floorf(Profile.data.coins + battle.coins_earned - _banked))
	_hp_meter.set_state(battle.keep_hp / battle.keep_max_hp(), "%s / %s" % [Num.fmt(battle.keep_hp), Num.fmt(battle.keep_max_hp())])
	_wave_meter.set_state(battle.wave_elapsed() / Defs.WAVE_SECONDS, "Wave %d" % battle.wave)
	_early_button.disabled = not battle.can_call_early()
	_speed_button.text = Num.speed(view.speed) + "x"
	_update_threat()
	var parts: Array[String] = []
	for id in battle.surges:
		parts.append("%s · %d" % [Cards.LIST[id]["name"], int(battle.surges[id])])
	_surge_label.text = "  ".join(parts)


## A raider of this wave: its health (green when the Keep kills it in one shot, red when it
## takes many) and the damage it deals a second (green when the Keep's regeneration outheals
## it, red when it would chew through a tenth of the Keep's health in a second).
func _update_threat() -> void:
	var def: Dictionary = Defs.ENEMIES["footman"]
	var mult := Defs.tier_enemy_mult(tier)
	var hp: float = def["hp"] * Upgrades.enemy_scale(battle.wave, battle.siege()) * mult
	var hit: float = def["dps"] * Upgrades.dps_scale(battle.wave, battle.siege()) * sqrt(mult)
	_threat_hp.text = Num.fmt(hp)
	_threat_hit.text = Num.fmt(hit) + "/s"
	var shots := hp / maxf(battle.keep_damage(), 0.001)
	_threat_hp.add_theme_color_override("font_color", Pal.CASH if shots <= 1.0 else (Pal.GOLD if shots <= 4.0 else Color("#ff6b5a")))
	var share := hit / maxf(battle.keep_max_hp(), 0.001)
	var heal := battle.keep_regen() / maxf(battle.keep_max_hp(), 0.001)
	_threat_hit.add_theme_color_override("font_color", Pal.CASH if share <= heal else (Pal.GOLD if share <= 0.1 else Color("#ff6b5a")))


# --- Field taps ----------------------------------------------------------------------------

func _on_tap(pos: Vector2) -> void:
	var slot := view.slot_at(pos)
	if slot >= 0:
		Input.vibrate_handheld(12)
		_select_slot(slot)
		return
	var section := view.section_at(pos)
	if section.x > 0:
		_select_section(section)
	else:
		_select_slot(-1)


func _select_slot(index: int) -> void:
	view.selected_slot = index
	view.selected_section = Vector2i(-1, -1)
	_panel.show_slot(index)


func _select_section(section: Vector2i) -> void:
	view.selected_slot = -1
	view.selected_section = section
	_panel.show_section(section.x, section.y)


# --- Popups --------------------------------------------------------------------------------

## Game speed: a slider from 1x to the fastest researched, in half steps.
func _open_speed() -> void:
	var top := Research.max_speed(Profile.data.level("game_speed"))
	if top <= 1.0:
		_show_banner("Research Game speed\nto play faster", Pal.WHITE, 2.0)
		return
	var holder := [null]
	var body := Kit.vbox(14)
	body.add_child(Kit.heading("Game speed", 40, Pal.WHITE))
	var value := Kit.heading(Num.speed(view.speed) + "x", 56, Pal.GOLD)
	body.add_child(value)
	var slider := HSlider.new()
	slider.min_value = 1.0
	slider.max_value = top
	slider.step = Research.SPEED_STEP
	slider.value = view.speed
	slider.custom_minimum_size = Vector2(380, 48)
	slider.focus_mode = Control.FOCUS_NONE
	var track := Kit.box(Color("#4a2a16"), Pal.INK, 10, 3)
	track.content_margin_top = 8
	track.content_margin_bottom = 8
	slider.add_theme_stylebox_override("slider", track)
	var filled := Kit.box(Color("#4aa3ff"), Pal.INK, 10, 3)
	filled.content_margin_top = 8
	filled.content_margin_bottom = 8
	slider.add_theme_stylebox_override("grabber_area", filled)
	slider.add_theme_stylebox_override("grabber_area_highlight", filled)
	slider.value_changed.connect(func(v: float) -> void:
		view.speed = v
		value.text = Num.speed(v) + "x")
	body.add_child(slider)
	body.add_child(Kit.para("Research Game speed in the labs to go faster (up to 10x).", 17, Pal.WHITE, Fonts.bold(), HORIZONTAL_ALIGNMENT_CENTER, true))
	var close := Kit.button("Done", Kit.Btn.PRIMARY, 26, 62)
	close.pressed.connect(func() -> void: holder[0].queue_free())
	body.add_child(close)
	holder[0] = Kit.modal(self, body)


func _open_day_picker() -> void:
	var holder := [null]
	var body := Kit.vbox(14)
	body.add_child(Kit.heading("Time of day", 40, Pal.WHITE))
	body.add_child(Kit.para("Auto loops sunrise, day, sunset and night every 5 minutes. My clock follows your phone's time.",
		18, Pal.WHITE, Fonts.bold(), HORIZONTAL_ALIGNMENT_CENTER, true))
	body.add_child(DayPicker.build(func(mode: String) -> void: view.day_mode = mode))
	var close := Kit.button("Close", Kit.Btn.PRIMARY, 28, 66)
	close.pressed.connect(func() -> void: holder[0].queue_free())
	body.add_child(close)
	holder[0] = Kit.modal(self, body)


## The card choice (every 25 waves). Rerolling costs gems.
func _offer_cards() -> void:
	if _picker != null or battle.card_offer.is_empty():
		return
	_picker = CardPicker.make(battle)
	_picker.reroll.connect(func() -> void:
		if Profile.data.gems >= Cards.REROLL_GEMS and battle.reroll_cards():
			Profile.data.gems -= Cards.REROLL_GEMS
			Profile.save_game()
			_picker.queue_free()
			_picker = null
			_offer_cards())
	add_child(_picker)


func _show_banner(text: String, color: Color, seconds: float = 1.6) -> void:
	_banner.text = text
	_banner.add_theme_color_override("font_color", color)
	_banner_time = seconds


func _update_boss_bar() -> void:
	var boss: Entities.Enemy = null
	for e in battle.enemies:
		if e.boss:
			boss = e
			break
	_boss_meter.visible = boss != null
	Sfx.boss(boss != null)
	# drums come in as the run gets going and when the Keep is hurt
	var tension := clampf((battle.wave - 3) / 20.0, 0.0, 1.0)
	tension = maxf(tension, 1.0 - battle.keep_hp / battle.keep_max_hp())
	Sfx.intensity(tension)
	if boss != null:
		_boss_meter.set_state(boss.hp / boss.max_hp, "%s  %s" % [Defs.ENEMY_ROSTER[boss.kind]["name"], Num.fmt(maxf(boss.hp, 0.0))])


# --- Battle events -------------------------------------------------------------------------

func _on_battle_event(e: Dictionary) -> void:
	_track_missions(e)
	match e["type"]:
		"gem":
			Sfx.play("coin", 0.0)
			view.fx.float_text(BattleView.proj(e["pos"]) + Vector2(0, -26), "+1 gem", Pal.ARCANE, 1.8, 9)
		"card_offer":
			_offer_cards()
		"card_chosen":
			var c: Dictionary = Cards.LIST[e["id"]]
			_show_banner(c["name"] + "!", Color(Cards.RARITIES[c["rarity"]]["color"]), 1.8)
		"surge_over":
			_show_banner(Cards.LIST[e["id"]]["name"] + " fades", Pal.WHITE, 1.4)
		"phoenix":
			_show_banner("The Keep rises!", Pal.ORANGE, 2.4)
		"ring_opened":
			_show_banner("Ring %d opened!" % e["ring"], Pal.GOLD, 2.0)
		"power":
			_show_banner(Powers.LIST[e["id"]]["name"] + "!", Pal.CYAN, 1.2)
		"wave":
			var gems := Profile.data.reach_wave(tier, e["wave"])
			if gems > 0:
				Sfx.play("research_done", 0.0)
				view.fx.float_text(Vector2(0, -56), "+%d gems" % gems, Pal.ARCANE, 2.4, 9)
			_save_run()  # (banks the wave's coins too)
			Sfx.play("boss" if e["boss"] else "wave", 0.0)
			var fresh := _new_enemy(e["wave"])
			if fresh != "" and not e["boss"]:
				_show_banner("Wave %d\nNew enemy: %s" % [e["wave"], fresh], Pal.ORANGE, 2.4)
			elif e["boss"]:
				var boss := BattleWaves.boss_for(e["wave"])
				var name: String = Defs.ENEMY_ROSTER[boss]["name"]
				if boss in Defs.CHAMPIONS and int(Defs.ENEMY_ROSTER[boss]["wave"]) == int(e["wave"]):
					_show_banner("Wave %d\nA champion arrives:\n%s!" % [e["wave"], name], Pal.GOLD, 3.2)
				elif boss in Defs.CHAMPIONS:
					_show_banner("Wave %d\nThe %s returns" % [e["wave"], name], Pal.ORANGE, 2.6)
				else:
					_show_banner("Wave %d\nThe %s comes" % [e["wave"], name], Pal.ORANGE, 2.6)
			else:
				_show_banner("Wave %d" % e["wave"], Pal.WHITE)
		"early":
			view.fx.float_text(Vector2(0, -48), "Early! +" + Num.cash(e["cash"]), Pal.CASH, 1.4, 8)
		"interest":
			if e["cash"] >= 1.0:
				view.fx.float_text(Vector2(0, -40), "Wave pay +" + Num.cash(e["cash"]), Pal.CASH, 1.4, 7)
		"game_over":
			Sfx.play("game_over", 0.0)
			_end_run()


func _new_enemy(wave: int) -> String:
	var kind := BattleWaves.newcomer(wave, battle.tier)
	return "" if kind == "" else Defs.ENEMY_ROSTER[kind]["name"]


func _track_missions(e: Dictionary) -> void:
	var list: Array = Profile.data.missions
	match e["type"]:
		"kill":
			Missions.track(list, "kills", 1)
			if Defs.ENEMIES[e["kind"]]["air"]:
				Missions.track(list, "flyers", 1)
			if e["boss"]:
				Missions.track(list, "boss", 1)
		"wave": Missions.track(list, "wave", e["wave"])
		"built": Missions.track(list, "build", 1)
		"upgraded": Missions.track(list, "upgrade", 1)
		"wall_built":
			if not e.get("regrown", false):  # walls mending themselves do not count
				Missions.track(list, "walls", 1)


## The workshop and labs over the running battle: research while you fight.
func _open_lab() -> void:
	_bank_coins()
	var screen := ResearchScreen.new()
	screen.back.connect(func() -> void: screen.queue_free())
	add_child(screen)


func _bank_coins() -> void:
	Profile.add_coins(battle.coins_earned - _banked)
	_banked = battle.coins_earned
	if battle.gems_earned > 0:
		Profile.data.gems += battle.gems_earned
		battle.gems_earned = 0
	for kind in battle.kinds_seen:
		Profile.data.seen_enemies[kind] = true
	Profile.save_game()


## Keeps the run in the profile so it can be continued after the app closes.
func _save_run() -> void:
	_bank_coins()  # a continued run counts its coins as banked, so bank them first
	if battle.over:
		Profile.data.saved_run = {}
	else:
		Profile.data.saved_run = battle.to_dict()
	Profile.save_game()


func _exit_tree() -> void:
	if Profile.changed.is_connected(battle.refresh_unlocks):
		Profile.changed.disconnect(battle.refresh_unlocks)
	if get_viewport().size_changed.is_connected(_apply_insets):
		get_viewport().size_changed.disconnect(_apply_insets)


func _notification(what: int) -> void:
	if (what == NOTIFICATION_APPLICATION_PAUSED or what == NOTIFICATION_WM_CLOSE_REQUEST) and battle != null:
		_save_run()


# --- Pause and game over ------------------------------------------------------------------------

func _pause() -> void:
	if _overlay != null:
		return
	view.paused = true
	var body := Kit.vbox(16)
	body.add_child(Kit.heading("Paused", 44))
	body.add_child(Kit.label("Tier %d  ·  Wave %d" % [tier, battle.wave], 22, Pal.WHITE, Fonts.bold(), HORIZONTAL_ALIGNMENT_CENTER, true))
	var resume := Kit.button("Resume", Kit.Btn.PRIMARY, 26, 72)
	resume.pressed.connect(_resume)
	body.add_child(resume)
	var later := Kit.button("Menu (continue later)", Kit.Btn.SECONDARY, 22, 62)
	later.pressed.connect(func() -> void:
		_close_overlay()
		_save_run()
		finished.emit("menu"))
	body.add_child(later)
	var settings := Kit.button("Settings", Kit.Btn.SECONDARY, 24, 62)
	settings.pressed.connect(func() -> void:
		_close_overlay()
		_open_overlay(SettingsPanel.build(func() -> void:
			_close_overlay()
			_pause(), false)))
	body.add_child(settings)
	var retreat := Kit.button("Retreat and end the run", Kit.Btn.DANGER, 22, 60)
	retreat.pressed.connect(_end_run)
	body.add_child(retreat)
	_open_overlay(body)


func _resume() -> void:
	_close_overlay()
	view.paused = false


func _end_run() -> void:
	_close_overlay()
	if _picker != null:
		_picker.queue_free()
		_picker = null
	view.paused = true
	battle.over = true
	_bank_coins()
	Profile.data.saved_run = {}
	var record := Profile.data.record_run(tier, battle.wave, battle.kills)
	Profile.save_game()
	_open_overlay(RunSummary.build(battle, tier, record, _banked, finished.emit))


func _open_overlay(body: Control) -> void:
	_overlay = Kit.modal(self, body)


func _close_overlay() -> void:
	if _overlay != null:
		_overlay.queue_free()
		_overlay = null
