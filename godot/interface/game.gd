extends Control

const UI := preload("res://interface/atelier.gd")
const Campaign := preload("res://domain/campaign.gd")
const Battle := preload("res://combat/battle.gd")
const Arena := preload("res://art/arena.gd")
const Audio := preload("res://art/sfx.gd")
const Training := preload("res://practice/training.gd")
const GROUPS := {"shop":"坊市", "gear":"行囊", "build":"修行", "destiny":"天命", "meta":"传承"}
const CHOICES := {"starter":"择一神通", "skill":"修为精进", "w10":"金丹突破", "branch":"择定一破形态", "w20":"化神突破", "chest":"开启宝匣", "boss_chest":"首领宝匣", "shrine_chest":"妖碑宝匣", "inventory":"装备管理", "transfer":"选择转印目标", "purchase":"确认购入", "destiny":"天命赐宝", "perk":"秘境赐福"}
var campaign = Campaign.new()
var battle = null
var arena = Arena.new()
var sound = Audio.new()
var overlay := Control.new()
var serif := UI.font_family(["STZhongsong", "SimSun", "Noto Serif CJK SC", "Georgia"])
var seed_value := 0
var screen := "title"
var group := "shop"
var speed := 1
var suspended := false
var automatic := false
var automatic_left := 4.0
var run_kills := 0
var cleared := 0
var clock_text: Label
var build_hud: Label
var objective: Label
var health_text: Label
var health_bar: ProgressBar
var dash_button: Button
var ult_button: Button
var speed_button: Button
var launch_button: Button
var hud_timer := 0.0
var tracking_pointer := false
var muted := false
var boss_box: VBoxContainer
var boss_name: Label
var boss_bar: ProgressBar
var prior_damage := 0.0
var prior_kills := 0
var final_clock_msec := 0
var records: Array[Dictionary] = []

func _ready() -> void:
	theme = Theme.new()
	theme.default_font = UI.font_family(["Microsoft YaHei UI", "Noto Sans CJK SC", "Arial"])
	theme.default_font_size = 18
	add_child(arena)
	arena.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(sound)
	add_child(overlay)
	overlay.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	overlay.mouse_filter = Control.MOUSE_FILTER_IGNORE
	get_window().focus_exited.connect(_focus_exited)
	_title()
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--seed=") and argument.trim_prefix("--seed=").is_valid_int():
			begin_run(int(argument.trim_prefix("--seed=")))
			break
		if argument.begins_with("--practice="):
			var fields := argument.trim_prefix("--practice=").split("/")
			if fields.size() == 3 and Training.Presets.ROWS.has("/".join(fields)):
				begin_run(2026,[int(fields[0]),fields[1],fields[2]])
			break

func _clear(screen_name: String) -> void:
	screen = screen_name
	tracking_pointer = false
	for child in overlay.get_children():
		overlay.remove_child(child)
		child.queue_free()

func _place(node: Control, rect: Rect2) -> void:
	overlay.add_child(node)
	node.position = rect.position
	node.size = rect.size

func _heading(text_value: String, pixels: int) -> Label:
	var item := UI.label(text_value, pixels, UI.GOLD)
	item.add_theme_font_override("font", serif)
	return item

func _title() -> void:
	_clear("title")
	arena.battle = null
	var frame := UI.panel(40)
	_place(frame, Rect2(80, 150, 510, 600))
	var stack := UI.column(16)
	frame.add_child(stack)
	stack.add_child(UI.label("B O R D E R    G U A R D", 17, UI.JADE))
	stack.add_child(_heading("边 境 守 卫", 66))
	stack.add_child(HSeparator.new())
	var brief := UI.label("三十波妖潮逼近边境。\n择一神通，在每次出阵前整备法宝。", 22)
	stack.add_child(brief)
	stack.add_child(UI.expand(Control.new()))
	var play := UI.button("开 启 守 境", func(): begin_run(randi()), true)
	stack.add_child(play)
	play.grab_focus()
	stack.add_child(UI.button("阶段练习", _practice_menu))
	stack.add_child(UI.button("操作指南", _guide))
	stack.add_child(UI.button("退出游戏", func(): get_tree().quit()))

func _guide() -> void:
	_clear("guide")
	var panel := UI.panel(36)
	_place(panel, Rect2(85, 160, 590, 550))
	var stack := UI.column(16)
	panel.add_child(stack)
	stack.add_child(_heading("守境要诀", 42))
	stack.add_child(UI.label("神通自动攻击。走位聚怪，择机冲刺脱围。"))
	for line in ["WASD  /  方向键      移动", "鼠标左键点按或拖动      前往目标", "空格  /  E      冲刺", "R      爆发", "F      切换战斗倍速", "Esc  /  P      暂停战斗", "Enter      备战完成后开战"]:
		stack.add_child(UI.label(line, 19, UI.PALE))
	stack.add_child(UI.button("返回", _title))

func _practice_menu() -> void:
	_clear("practice")
	var panel := UI.panel(30)
	_place(panel, Rect2(110, 168, 590, 560))
	var stack := UI.column(16)
	panel.add_child(stack)
	stack.add_child(_heading("阶段练习", 42))
	stack.add_child(UI.label("选择起始波次与配装。练习结算不计入正式传承。", 18, UI.PALE))
	var wave := _select(stack, "波次", Training.WAVES.map(func(w): return "第 %d 波" % w))
	var routes: Array = Training.Data.BUILD_ROUTES.keys()
	var route := _select(stack, "流派", routes.map(func(k): return Training.Data.BUILD_ROUTES[k].name))
	var tier := _select(stack, "配装", ["标准","基础","优秀"])
	stack.add_child(UI.button("加载练习", func():
		begin_run(2026, [Training.WAVES[wave.selected], routes[route.selected], Training.TIERS[tier.selected]]), true))
	stack.add_child(UI.button("返回", _title))

func _select(parent: Container, caption: String, items: Array) -> OptionButton:
	var line := UI.row(20)
	parent.add_child(line)
	line.add_child(UI.label(caption))
	var picker := OptionButton.new()
	picker.custom_minimum_size.y = 44
	for item in items: picker.add_item(str(item))
	line.add_child(UI.expand(picker))
	return picker

func begin_run(value: int, practice: Array = []) -> void:
	seed_value = value
	if not practice.is_empty() or campaign.practice:
		campaign = Campaign.new()
	if not practice.is_empty():
		campaign.save_path = ""
	campaign.new_game(value)
	if not practice.is_empty():
		Training.apply_to(campaign, practice[0], practice[1], practice[2])
	run_kills = 0
	records.clear()
	final_clock_msec = 0
	cleared = 0
	speed = 1
	suspended = false
	automatic = false
	battle = null
	group = "shop"
	sound.play_cue("start")
	_prep()

func _prep() -> void:
	var in_battle: bool = campaign.phase == "battle"
	_clear("reward" if in_battle else "prep")
	arena.battle = battle if in_battle else null
	var header := UI.panel(20)
	_place(header, Rect2(50, 30, 1340, 90))
	var bar := UI.row(24)
	header.add_child(bar)
	bar.add_child(_heading("边境守卫", 32))
	bar.add_child(UI.expand(UI.label("%s  ·  第 %02d 波   /   三十重关" % [campaign.realm().name,campaign.wave], 22)))
	bar.add_child(UI.label("金币    %d" % campaign.gold, 24, UI.GOLD))
	if not in_battle: bar.add_child(UI.button("战局", _inspect))
	var panel := UI.panel(22)
	_place(panel, Rect2(126, 152, 1188, 610))
	var stack := UI.column(12)
	panel.add_child(stack)
	var choices: Array = campaign.actions()
	var pending: String = str(campaign.choice)
	var available := {}
	for action in choices:
		available[str(action.get("group", "shop"))] = true
	if not available.has(group) and not available.is_empty():
		group = str(available.keys()[0])
	var title_row := UI.row()
	stack.add_child(title_row)
	var title: String = CHOICES.get(pending, "择取机缘") if pending != "" else GROUPS.get(group, "整备")
	if pending == "starter" and group == "meta": title = "局外传承"
	if pending == "purchase": title = "确认购入"
	title_row.add_child(UI.expand(_heading(title, 34)))
	if pending in ["","starter"]:
		for key in available:
			var caption: String = "神通" if key == "build" and pending == "starter" else GROUPS.get(key, str(key))
			title_row.add_child(UI.button(caption, _select_group.bind(key), group == key))
	stack.add_child(HSeparator.new())
	if pending=="starter" and group=="meta":
		preload("res://interface/meta_files.gd").attach(self,stack,campaign,_prep)
	if pending == "" and group == "destiny":
		var bid_row := UI.row()
		stack.add_child(bid_row)
		bid_row.add_child(UI.label("自定押注"))
		var amount := SpinBox.new()
		amount.min_value = 1
		amount.max_value = maxi(1,campaign.gold)
		amount.value = mini(campaign.gold,30)
		bid_row.add_child(amount)
		bid_row.add_child(UI.button("押注", func():
			campaign.place_bet(int(amount.value))
			_prep()))
	var scroll := ScrollContainer.new()
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.follow_focus = true
	stack.add_child(scroll)
	var grid := GridContainer.new()
	grid.columns = 4 if pending == "starter" or (pending == "" and group == "shop") else 3
	grid.add_theme_constant_override("h_separation", 12)
	grid.add_theme_constant_override("v_separation", 12)
	scroll.add_child(UI.expand(grid))
	if pending=="purchase" and campaign.shop[campaign.buy_index].item.type=="gear":
		preload("res://interface/gear_checkout.gd").attach(grid,self)
	else:
		for action in choices:
			if pending not in ["","starter"] or str(action.get("group", "shop")) == group:
				grid.add_child(_card(action))
	if grid.get_child_count() == 0:
		grid.add_child(UI.label("当前没有待选项。", 20, UI.PALE))
	var footer := UI.panel(12)
	_place(footer, Rect2(126, 785, 1188, 80))
	var commands := UI.row(16)
	footer.add_child(commands)
	var status := UI.label(campaign.status_text().replace("\n", "　"), 17, UI.PALE)
	status.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	status.tooltip_text = campaign.status_text()
	commands.add_child(UI.expand(status))
	if in_battle:
		commands.add_child(UI.label("选择后继续战斗", 18, UI.JADE))
		return
	commands.add_child(UI.button("自动开战 · " + ("开" if automatic else "关"), _toggle_auto))
	launch_button = UI.button("开始第 %d 波    ↵" % campaign.wave, _start_wave, true)
	launch_button.disabled = pending != ""
	commands.add_child(launch_button)

func _card(action: Dictionary) -> Button:
	return preload("res://interface/offering_card.gd").new().setup(action,campaign,_action.bind(str(action.id)),serif)

func _select_group(key: String) -> void:
	group = key
	_prep()

func _action(key: String) -> void:
	var was_battle: bool = campaign.phase == "battle"
	campaign.act(key)
	sound.play_cue("select")
	automatic_left = 4.0
	if campaign.phase == "battle":
		if not was_battle:
			_enter_battle()
			return
		battle.plan.rng_state = campaign.rng_state
		battle.apply_stats(campaign.stats())
		if campaign.choice == "":
			_battle_hud()
			return
	_prep()

func _inspect() -> void:
	_clear("inspect")
	var panel := UI.panel(30)
	_place(panel, Rect2(270, 120, 900, 650))
	var stack := UI.column(16)
	panel.add_child(stack)
	stack.add_child(_heading("守境战录", 38))
	stack.add_child(UI.label("已守 %d 波    ·    击退 %d    ·    种子 %d" % [cleared, run_kills, seed_value], 20, UI.JADE))
	preload("res://interface/run_inspector.gd").attach(stack,self)
	stack.add_child(UI.button("返回战斗" if campaign.phase=="battle" else "返回整备", _close_inspector))

func _close_inspector() -> void:
	if campaign.phase=="battle": _battle_hud()
	else: _prep()

func _toggle_auto() -> void:
	automatic = not automatic
	automatic_left = 4.0
	_prep()

func _start_wave() -> void:
	if campaign.choice != "" or campaign.phase != "prep":
		return
	campaign.start_wave()
	if campaign.phase == "battle":
		_enter_battle()

func _enter_battle() -> void:
	battle = Battle.new()
	battle.begin(campaign.wave, campaign.stats(), campaign.rng_state)
	arena.battle = battle
	prior_damage = 0
	prior_kills = 0
	suspended = false
	sound.play_cue("boss" if campaign.wave % 5 == 0 else "start")
	if campaign.choice != "":
		_prep()
	else:
		_battle_hud()

func _battle_hud() -> void:
	_clear("battle")
	var panel := UI.panel(10)
	_place(panel, Rect2(36, 18, 1368, 68))
	var bar := UI.row(18)
	panel.add_child(bar)
	bar.add_child(_heading("第 %02d 关" % campaign.wave, 26))
	health_text = UI.label("", 18)
	bar.add_child(health_text)
	var vitals := UI.column(0)
	vitals.alignment = BoxContainer.ALIGNMENT_CENTER
	health_bar = UI.meter(UI.JADE)
	health_bar.custom_minimum_size.x = 150
	vitals.add_child(health_bar)
	bar.add_child(vitals)
	clock_text = UI.label("", 18, UI.PALE)
	bar.add_child(UI.expand(clock_text))
	speed_button = UI.button("%d×  [F]" % speed, _speed)
	bar.add_child(speed_button)
	bar.add_child(UI.button("暂停  [Esc]", _pause))
	boss_box = UI.column(2)
	_place(boss_box, Rect2(540, 92, 360, 50))
	boss_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	boss_name = UI.label("", 19, UI.IVORY)
	boss_name.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	boss_box.add_child(boss_name)
	boss_bar = UI.meter(UI.WINE, 9)
	boss_box.add_child(boss_bar)
	var skills := UI.row(14)
	_place(skills, Rect2(510, 824, 420, 56))
	dash_button = UI.button("", _dash)
	ult_button = UI.button("", _ult)
	skills.add_child(UI.expand(dash_button))
	skills.add_child(UI.expand(ult_button))
	build_hud = UI.label("", 18, UI.PALE)
	_place(build_hud, Rect2(48, 812, 405, 70))
	objective = UI.label("", 18, UI.GOLD)
	objective.horizontal_alignment=HORIZONTAL_ALIGNMENT_RIGHT
	_place(objective, Rect2(970, 812, 420, 70))
	_update_hud()

func _update_hud() -> void:
	health_text.text = "气血 %d / %d   护盾 %d" % [ceili(battle.hp), ceili(battle.max_hp), ceili(battle.shield)]
	health_bar.max_value = battle.max_hp
	health_bar.value = battle.hp
	clock_text.text = "战时 %02d:%02d　 ·　 击退 %d" % [int(battle.elapsed)/60, int(battle.elapsed)%60, battle.kills]
	dash_button.text = "冲刺   " + ("[E / 空格]" if battle.dash_cd <= 0 else "%.1fs" % battle.dash_cd)
	ult_button.text = "爆发   " + ("[R]" if battle.ult_cd <= 0 else "%.1fs" % battle.ult_cd)
	dash_button.disabled = battle.dash_cd > 0
	ult_button.disabled = battle.ult_cd > 0
	build_hud.text = "%s　Lv.%d　修为 %d / %d\n%s" % [campaign.realm().name,campaign.level,campaign.xp,campaign.xp_next(),campaign.seal.name+"　%d★" % campaign.seal.star if campaign.seal else "主印未铭刻"]
	match str(battle.signature_phase):
		"signature_telegraph","signature_shockwave": objective.text="深渊震荡将至\n进入翠色护阵避险"
		"final_combo": objective.text="深渊主宰 · 终局连击"
		_:
			if battle.hp < battle.max_hp*.25: objective.text="气血告急 · 冲刺脱围"
			elif campaign.wave in Training.Data.SHRINE_WAVES and not battle.shrine_cleared: objective.text="血色妖碑 · 靠近可发起挑战"
			elif campaign.wave==28: objective.text="终局阴云 · 守住前哨"
			else: objective.text="战局详情  [C]"
	boss_box.visible = false
	for enemy in battle.enemies:
		if enemy.boss and enemy.hp > 0:
			boss_box.visible = true
			boss_name.text = "%s   ·   %d%%" % [Training.Data.ENEMY_SPECS[enemy.kind].name, ceili(100 * enemy.hp / enemy.max_hp)]
			boss_bar.max_value = enemy.max_hp
			boss_bar.value = enemy.hp
			break
	if battle.kills > prior_kills:
		sound.play_cue("kill")
	elif battle.damage_taken > prior_damage:
		sound.play_cue("hit")
	prior_damage = battle.damage_taken
	prior_kills = battle.kills

func _pause() -> void:
	suspended = true
	_clear("pause")
	var panel := UI.panel(30)
	_place(panel, Rect2(505, 240, 430, 390))
	var stack := UI.column(14)
	panel.add_child(stack)
	stack.add_child(_heading("暂歇", 44))
	stack.add_child(UI.label("第 %d 波    ·    已击退 %d" % [campaign.wave, battle.kills]))
	stack.add_child(UI.button("继续战斗", _resume, true))
	stack.add_child(UI.button("音效 · " + ("关" if muted else "开"), _toggle_audio))
	stack.add_child(UI.button("特效 · " + ("精简" if arena.reduced_effects else "完整"), _toggle_effects))
	stack.add_child(UI.button("放弃本局并结算", _retire))

func _toggle_audio() -> void:
	muted = not muted
	AudioServer.set_bus_mute(0, muted)
	_pause()

func _toggle_effects() -> void:
	arena.reduced_effects = not arena.reduced_effects
	_pause()

func _resume() -> void:
	suspended = false
	_battle_hud()

func _focus_exited() -> void:
	tracking_pointer = false
	if screen == "battle":
		_pause()

func _speed() -> void:
	speed = 2 if speed == 1 else 1
	speed_button.text = "%d×  [F]" % speed

func _dash() -> void:
	if screen == "battle" and battle.dash_cd <= 0:
		battle.dash()
		sound.play_cue("dash")

func _ult() -> void:
	if screen == "battle" and battle.ult_cd <= 0:
		battle.overdrive()
		sound.play_cue("overdrive")

func _retire() -> void:
	suspended = false
	_finish(false)

func _finish(won: bool) -> void:
	run_kills += int(battle.kills)
	if won:
		cleared = campaign.wave
	var report: Dictionary = battle.report()
	campaign.rng_state = battle.plan.rng_state
	records.append({"wave":campaign.wave, "elapsed":battle.elapsed, "kills":battle.kills,
		"damage_dealt":battle.damage_dealt, "damage_taken":battle.damage_taken})
	campaign.collect_battle(report)
	campaign.finish_wave(won, battle.kills)
	if campaign.phase in ["won","lost"]:
		_ending()
	else:
		automatic_left = 4.0
		group = "shop"
		_prep()
	sound.play_cue("win" if won else "lose")

func _ending() -> void:
	_clear("ending")
	var panel := UI.panel(32)
	_place(panel, Rect2(374, 178, 692, 536))
	var stack := UI.column(18)
	panel.add_child(stack)
	stack.add_child(_heading("山河无恙" if campaign.phase == "won" else "此役落幕", 50))
	stack.add_child(UI.label("守至第 %d 波　　击退 %d　　剩余金币 %d" % [campaign.wave,run_kills,campaign.gold], 22, UI.GOLD))
	var detail := UI.label(campaign.status_text(), 17, UI.PALE)
	detail.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	detail.max_lines_visible = 6
	stack.add_child(detail)
	stack.add_child(UI.button("查看逐波战报", _records))
	if campaign.save_error and not campaign.practice:
		preload("res://interface/meta_files.gd").attach(self,stack,campaign,_ending)
	stack.add_child(UI.button("再守一局", func(): begin_run(randi()), true))
	stack.add_child(UI.button("返回主菜单", _title))

func _records() -> void:
	_clear("records")
	var panel := UI.panel(30)
	_place(panel, Rect2(280, 130, 880, 625))
	var stack := UI.column()
	panel.add_child(stack)
	stack.add_child(_heading("逐波战报", 36))
	var scroll := ScrollContainer.new()
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	stack.add_child(scroll)
	var entries := UI.column(8)
	scroll.add_child(entries)
	for rec in records:
		entries.add_child(UI.label("第 %02d 波　 %5.1f 秒　 击退 %d　 伤害 %d　 承伤 %d" % [rec.wave, rec.elapsed, rec.kills, rec.damage_dealt, rec.damage_taken], 18))
	stack.add_child(UI.button("返回结算", _ending))

func _physics_process(dt: float) -> void:
	if screen in ["prep", "inspect"]:
		var now := Time.get_ticks_msec()
		var real_delta := (now - final_clock_msec) / 1000.0 if final_clock_msec else dt
		final_clock_msec = now
		if campaign.tick_final_prep(real_delta):
			_enter_battle()
			return
		if screen == "prep":
			if campaign.final_prep_left >= 0:
				launch_button.text = "终战准备    %ds" % ceili(campaign.final_prep_left)
			elif automatic and campaign.choice == "":
				automatic_left -= dt
				launch_button.text = "自动出阵    %.1fs" % maxf(0,automatic_left)
				if automatic_left <= 0:
					_start_wave()
		return
	if screen != "battle":
		return
	final_clock_msec = 0
	var direction := Vector2(
		int(Input.is_key_pressed(KEY_D) or Input.is_action_pressed("ui_right")) - int(Input.is_key_pressed(KEY_A) or Input.is_action_pressed("ui_left")),
		int(Input.is_key_pressed(KEY_S) or Input.is_action_pressed("ui_down")) - int(Input.is_key_pressed(KEY_W) or Input.is_action_pressed("ui_up")))
	battle.move(direction.normalized())
	if tracking_pointer:
		battle.set_goal(arena.arena_point(arena.get_local_mouse_position()))
	for substep in speed:
		battle.step(dt)
		if battle.result != "":
			_finish(battle.result == "win")
			return
		var rewards: Dictionary = battle.take_live_rewards()
		if not rewards.is_empty():
			campaign.rng_state = battle.plan.rng_state
			var pending: bool = campaign.collect_live(rewards)
			battle.plan.rng_state = campaign.rng_state
			battle.apply_stats(campaign.stats())
			if pending:
				_prep()
				return
	hud_timer -= dt
	if hud_timer <= 0:
		hud_timer = 0.1
		_update_hud()

func _input(event: InputEvent) -> void:
	if event is InputEventMouseButton and not event.pressed:
		tracking_pointer = false
	if event is InputEventKey and event.pressed and not event.echo:
		match screen:
			"battle":
				match event.keycode:
					KEY_E, KEY_SPACE: _dash()
					KEY_R: _ult()
					KEY_F: _speed()
					KEY_P, KEY_ESCAPE: _pause()
					KEY_C: _inspect()
					_: return
			"pause":
				if event.keycode in [KEY_ESCAPE, KEY_P]: _resume()
				else: return
			"prep":
				if event.keycode == KEY_ENTER and get_viewport().gui_get_focus_owner() == null: _start_wave()
				elif event.keycode==KEY_Q and campaign.choice=="": _action("refresh")
				elif event.keycode==KEY_C: _inspect()
				else: return
			"inspect":
				if event.keycode in [KEY_ESCAPE,KEY_C]: _close_inspector()
				else: return
			"guide":
				if event.keycode == KEY_ESCAPE: _title()
				else: return
			_: return
		get_viewport().set_input_as_handled()

func _unhandled_input(event: InputEvent) -> void:
	if screen == "battle" and event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and event.pressed:
		tracking_pointer = true
		battle.set_goal(arena.arena_point(arena.get_local_mouse_position()))

