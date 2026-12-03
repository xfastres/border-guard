extends Control

const UI := preload("res://interface/atelier.gd")
const Campaign := preload("res://domain/campaign.gd")
const Battle := preload("res://combat/battle.gd")
const Arena := preload("res://art/arena.gd")
const SpaceCamera := preload("res://art/space_projection.gd")
const SpaceGraybox := preload("res://art/space_graybox.gd")
const FortressGraybox := preload("res://art/fortress/fortress_graybox.gd")
const Audio := preload("res://art/sfx.gd")
const Training := preload("res://practice/training.gd")
const SliceHUD := preload("res://interface/visual_slice_hud.gd")
const RegionPassage := preload("res://interface/region_passage.gd")
const GROUPS := {"shop":"坊市", "gear":"行囊", "build":"修行", "destiny":"天命", "meta":"传承"}
const CHOICES := {"starter":"择一神通", "skill":"修为精进", "w10":"金丹突破", "branch":"择定一破形态", "w20":"化神突破", "chest":"开启宝匣", "boss_chest":"首领宝匣", "shrine_chest":"妖碑宝匣", "inventory":"装备管理", "transfer":"选择转印目标", "purchase":"确认购入", "destiny":"天命赐宝", "perk":"秘境赐福"}
var campaign = Campaign.new()
var visual_slice := false
var slice_hud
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
var boss_box: PanelContainer
var boss_name: Label
var boss_bar: ProgressBar
var boss_banner: PanelContainer
var boss_banner_title: Label
var boss_banner_sub: Label
var boss_banner_timer := 0.0
var boss_announced_id := -1
var fullscreen_button: Button
var prior_damage := 0.0
var prior_kills := 0
var final_clock_msec := 0
var records: Array[Dictionary] = []
var current_region := 1
var passage: RegionPassage
var region_arrival := Vector2.INF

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
	resized.connect(_relayout_overlay)
	get_window().focus_exited.connect(_focus_exited)
	_title()
	var args := OS.get_cmdline_user_args()
	for argument in args:
		if argument == "--fortress-art":
			_start_fortress_art()
			break
		if argument == "--fortress-graybox":
			_start_visual_slice(SpaceGraybox.DEFAULT_RATIO, 0, SpaceCamera.DEFAULT_FRAMING, true)
			break
		if argument == "--space-graybox" or argument.begins_with("--space-graybox="):
			var value := argument.trim_prefix("--space-graybox=")
			var ratio := SpaceGraybox.DEFAULT_RATIO if argument == "--space-graybox" else value.to_int()
			if (argument == "--space-graybox" or value.is_valid_int()) and ratio in SpaceGraybox.RATIOS:
				var pitch := _space_pitch(args)
				var default_framing := SpaceCamera.CURRENT_FRAMING if pitch > 0 else SpaceCamera.DEFAULT_FRAMING
				_start_visual_slice(ratio, pitch, _space_framing(args, default_framing))
			else:
				push_error("--space-graybox expects 20, 22, or 25")
			break
		if argument == "--visual-slice":
			_start_visual_slice()
			break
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
	fullscreen_button = null
	boss_banner = null
	slice_hud = null
	passage = null
	arena.show()
	for child in overlay.get_children():
		overlay.remove_child(child)
		child.queue_free()

func _place(node: Control, rect: Rect2, mode := "center") -> void:
	overlay.add_child(node)
	node.set_meta("_base_rect", rect)
	node.set_meta("_place_mode", mode)
	_apply_place(node)

func _apply_place(node: Control) -> void:
	if not node.has_meta("_base_rect"):
		return
	var rect: Rect2 = node.get_meta("_base_rect")
	var mode: String = str(node.get_meta("_place_mode"))
	var view := size if size.x > 0 and size.y > 0 else Vector2(1440, 900)
	var offset := (view - Vector2(1440, 900)) * 0.5
	match mode:
		"top_wide":
			var margin := rect.position.x
			node.position = Vector2(margin, rect.position.y)
			node.size = Vector2(maxf(640.0, view.x - margin * 2.0), rect.size.y)
		"top_center":
			node.position = Vector2((view.x - rect.size.x) * 0.5, rect.position.y)
			node.size = rect.size
		"bottom_center":
			node.position = Vector2((view.x - rect.size.x) * 0.5, view.y - (900.0 - rect.position.y))
			node.size = rect.size
		"bottom_left":
			node.position = Vector2(rect.position.x, view.y - (900.0 - rect.position.y))
			node.size = rect.size
		"bottom_right":
			node.position = Vector2(view.x - (1440.0 - rect.position.x), view.y - (900.0 - rect.position.y))
			node.size = rect.size
		_:
			node.position = rect.position + offset
			node.size = rect.size

func _relayout_overlay() -> void:
	for child in overlay.get_children():
		if child is Control:
			_apply_place(child)

func _is_fullscreen() -> bool:
	var mode := DisplayServer.window_get_mode()
	return mode == DisplayServer.WINDOW_MODE_FULLSCREEN or mode == DisplayServer.WINDOW_MODE_EXCLUSIVE_FULLSCREEN

func _toggle_fullscreen() -> void:
	if DisplayServer.get_name() == "headless":
		return
	if _is_fullscreen():
		DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_WINDOWED)
	else:
		DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_FULLSCREEN)
	if fullscreen_button and is_instance_valid(fullscreen_button):
		fullscreen_button.text = ("窗口" if _is_fullscreen() else "全屏") + "  [F11]"
	elif screen == "pause":
		_pause()
	elif screen == "title":
		_title()

func _heading(text_value: String, pixels: int) -> Label:
	var item := UI.label(text_value, pixels, UI.GOLD)
	item.add_theme_font_override("font", serif)
	return item

func _title() -> void:
	_clear("title")
	visual_slice = false
	arena.set_visual_slice(false)
	arena.battle = null
	var frame := UI.panel(40)
	_place(frame, Rect2(80, 126, 510, 648))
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
	stack.add_child(UI.button("关隘试战 · 视觉样板", _start_fortress_art, true))
	stack.add_child(UI.button("阶段练习", _practice_menu))
	stack.add_child(UI.button("显示 · " + ("全屏 [F11]" if _is_fullscreen() else "窗口 [F11]"), _toggle_fullscreen))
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
	for line in ["WASD  /  方向键      移动", "鼠标左键点按或拖动      前往目标", "空格  /  E      冲刺", "R      爆发", "F      切换战斗倍速", "F11  /  Alt+Enter      切换全屏 / 窗口", "Esc  /  P      暂停战斗", "Enter      备战完成后开战"]:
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

func _space_pitch(args: PackedStringArray) -> int:
	for argument in args:
		if argument.begins_with("--space-pitch="):
			var value := argument.trim_prefix("--space-pitch=")
			if value.is_valid_int() and value.to_int() in SpaceCamera.ANGLES:
				return value.to_int()
			push_error("--space-pitch expects 25, 30, 33, or 35")
			break
	return 0

func _space_framing(args: PackedStringArray, fallback: int) -> int:
	for argument in args:
		if argument.begins_with("--space-framing="):
			var value := argument.trim_prefix("--space-framing=")
			if value.is_valid_int() and SpaceCamera.FRAMING_PITCH.has(value.to_int()):
				return value.to_int()
			push_error("--space-framing expects 57, 65, or 70")
			break
	return fallback

func _start_fortress_art() -> void:
	_start_visual_slice(SpaceGraybox.DEFAULT_RATIO, 0, SpaceCamera.DEFAULT_FRAMING, true, true)

func _start_visual_slice(graybox_ratio := 0, pitch := 0, framing := SpaceCamera.DEFAULT_FRAMING,
		fortress := false, painted := false) -> void:
	begin_run(2026, [7, "wind", "standard"], true, graybox_ratio, pitch, framing, fortress, painted)

func begin_run(value: int, practice: Array = [], as_visual_slice := false, graybox_ratio := 0,
		pitch := 0, framing := SpaceCamera.DEFAULT_FRAMING, fortress := false, painted := false) -> void:
	seed_value = value
	visual_slice = as_visual_slice
	arena.set_visual_slice(visual_slice, graybox_ratio, pitch, framing, fortress, painted)
	if not practice.is_empty() or campaign.practice:
		campaign = Campaign.new()
	if not practice.is_empty():
		campaign.save_path = ""
	campaign.new_game(value)
	if not practice.is_empty():
		Training.apply_to(campaign, practice[0], practice[1], practice[2])
	current_region = campaign.stage()
	region_arrival = Vector2.INF
	run_kills = 0
	records.clear()
	final_clock_msec = 0
	cleared = 0
	speed = 1
	suspended = false
	automatic = false
	battle = null
	group = "shop"
	if visual_slice:
		# Fixed practice loadout, real W5 plan. Campaign and equipment formulas are shared.
		campaign.wave = 5
		_start_wave()
	else:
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
	var crossing := _region_pending()
	if not crossing:
		commands.add_child(UI.button("自动开战 · " + ("开" if automatic else "关"), _toggle_auto))
	var launch_label := "前往下一区域    ↵" if crossing else "开始第 %d 波    ↵" % campaign.wave
	launch_button = UI.button(launch_label, _start_wave, true)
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
	if _region_pending():
		_open_region_passage()
		return
	campaign.start_wave()
	if campaign.phase == "battle":
		_enter_battle()

func _region_pending() -> bool:
	return not visual_slice and cleared in [10, 20] and cleared == campaign.wave - 1 and campaign.stage() > current_region

func _open_region_passage() -> void:
	if screen == "passage":
		return
	_clear("passage")
	arena.hide()
	passage = RegionPassage.new()
	overlay.add_child(passage)
	passage.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	passage.texture_repeat = CanvasItem.TEXTURE_REPEAT_ENABLED
	passage.arrived.connect(_arrive_in_region, CONNECT_ONE_SHOT)
	var origin: Vector2 = battle.hero_pos if battle else Battle.SIZE * 0.5
	passage.open(origin, float(campaign.stats().get("move_speed", 5.55)) * Battle.UNIT)
	var panel := UI.panel(14)
	panel.mouse_filter = Control.MOUSE_FILTER_IGNORE
	panel.add_child(UI.label("安全通道 · 用 WASD 或方向键穿过前方城门", 18, UI.PALE))
	_place(panel, Rect2(432, 32, 576, 56))

func _arrive_in_region(position: Vector2) -> void:
	region_arrival = position
	current_region = campaign.stage()
	_start_wave()

func _enter_battle() -> void:
	if not visual_slice:
		var paint_first_region: bool = campaign.stage() == 1
		if arena.painted_fortress != paint_first_region:
			arena.set_visual_slice(paint_first_region, SpaceGraybox.DEFAULT_RATIO, 0,
				SpaceCamera.DEFAULT_FRAMING, paint_first_region, paint_first_region)
	battle = Battle.new()
	battle.visual_slice = visual_slice
	var stats: Dictionary = campaign.stats()
	if visual_slice and arena.graybox_ratio > 0:
		stats["hero_pos"] = arena.space_stage.camera.hero_start
	elif region_arrival.is_finite():
		stats["hero_pos"] = region_arrival
		region_arrival = Vector2.INF
	battle.begin(campaign.wave, stats, campaign.rng_state)
	arena.battle = battle
	prior_damage = 0
	prior_kills = 0
	boss_announced_id = -1
	boss_banner_timer = 0.0
	suspended = false
	sound.play_cue("boss" if campaign.wave % 5 == 0 else "start")
	if campaign.choice != "":
		_prep()
	else:
		_battle_hud()

func _battle_hud() -> void:
	_clear("battle")
	if visual_slice:
		var hud := SliceHUD.new()
		hud.game = self
		slice_hud = hud
		overlay.add_child(hud)
		hud.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		return
	var panel := UI.panel(8)
	_place(panel, Rect2(24, 12, 1392, 58), "top_wide")
	var bar := UI.row(16)
	panel.add_child(bar)
	bar.add_child(_heading("第 %02d 关" % campaign.wave, 25))
	health_text = UI.label("", 17)
	bar.add_child(health_text)
	var vitals := UI.column(0)
	vitals.alignment = BoxContainer.ALIGNMENT_CENTER
	health_bar = UI.meter(UI.JADE)
	health_bar.custom_minimum_size.x = 150
	vitals.add_child(health_bar)
	bar.add_child(vitals)
	clock_text = UI.label("", 17, UI.PALE)
	bar.add_child(UI.expand(clock_text))
	speed_button = UI.button("%d×  [F]" % speed, _speed)
	speed_button.custom_minimum_size = Vector2(96, 38)
	bar.add_child(speed_button)
	fullscreen_button = UI.button(("窗口" if _is_fullscreen() else "全屏") + "  [F11]", _toggle_fullscreen)
	fullscreen_button.custom_minimum_size = Vector2(118, 38)
	bar.add_child(fullscreen_button)
	var pause_btn := UI.button("暂停  [Esc]", _pause)
	pause_btn.custom_minimum_size = Vector2(118, 38)
	bar.add_child(pause_btn)
	boss_box = PanelContainer.new()
	var boss_style := UI.box(Color("#190910dd"), Color("#e0b164"), 8)
	boss_style.set_border_width_all(2)
	boss_box.add_theme_stylebox_override("panel", boss_style)
	_place(boss_box, Rect2(440, 78, 560, 62), "top_center")
	boss_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var boss_stack := UI.column(4)
	boss_stack.mouse_filter = Control.MOUSE_FILTER_IGNORE
	boss_box.add_child(boss_stack)
	boss_name = UI.label("", 20, Color("#ffe4a8"))
	boss_name.add_theme_font_override("font", serif)
	boss_name.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	boss_stack.add_child(boss_name)
	boss_bar = UI.boss_meter(16)
	boss_stack.add_child(boss_bar)
	boss_banner = PanelContainer.new()
	var banner_style := UI.box(Color("#120509b8"), Color("#e6b25c"), 10)
	banner_style.set_border_width_all(1)
	boss_banner.add_theme_stylebox_override("panel", banner_style)
	_place(boss_banner, Rect2(410, 146, 620, 86), "top_center")
	boss_banner.mouse_filter = Control.MOUSE_FILTER_IGNORE
	boss_banner.visible = false
	var banner_stack := UI.column(2)
	banner_stack.mouse_filter = Control.MOUSE_FILTER_IGNORE
	boss_banner.add_child(banner_stack)
	boss_banner_sub = UI.label("—  强 敌 降 临  —", 15, Color("#f28b7d"))
	boss_banner_sub.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	banner_stack.add_child(boss_banner_sub)
	boss_banner_title = UI.label("", 34, Color("#ffe39e"))
	boss_banner_title.add_theme_font_override("font", serif)
	boss_banner_title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	banner_stack.add_child(boss_banner_title)
	var skills := UI.row(14)
	_place(skills, Rect2(510, 834, 420, 50), "bottom_center")
	dash_button = UI.button("", _dash)
	ult_button = UI.button("", _ult)
	skills.add_child(UI.expand(dash_button))
	skills.add_child(UI.expand(ult_button))
	build_hud = UI.label("", 17, UI.PALE)
	_place(build_hud, Rect2(28, 824, 420, 66), "bottom_left")
	objective = UI.label("", 17, UI.GOLD)
	objective.horizontal_alignment=HORIZONTAL_ALIGNMENT_RIGHT
	_place(objective, Rect2(990, 824, 420, 66), "bottom_right")
	_update_hud()

func _update_hud() -> void:
	if visual_slice:
		slice_hud.refresh()
		_play_battle_feedback()
		return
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
			var bname: String = Training.Data.ENEMY_SPECS[enemy.kind].name
			boss_name.text = "❖  %s  ·  %d%%  ❖" % [bname, ceili(100 * enemy.hp / enemy.max_hp)]
			boss_bar.max_value = enemy.max_hp
			boss_bar.value = enemy.hp
			if boss_announced_id != int(enemy.id):
				boss_announced_id = int(enemy.id)
				boss_banner_timer = 2.1
				if boss_banner_title:
					boss_banner_title.text = bname
				if arena.has_method("trigger_boss_entrance"):
					arena.trigger_boss_entrance()
			break
	if boss_banner and is_instance_valid(boss_banner):
		if boss_banner_timer > 0.0:
			boss_banner.visible = true
			boss_banner.modulate.a = clampf(minf(boss_banner_timer * 1.6, (2.1 - boss_banner_timer) * 4.5 + 0.15), 0.0, 1.0)
		else:
			boss_banner.visible = false
	_play_battle_feedback()

func _play_battle_feedback() -> void:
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
	_place(panel, Rect2(505, 210, 430, 450))
	var stack := UI.column(14)
	panel.add_child(stack)
	stack.add_child(_heading("暂歇", 44))
	stack.add_child(UI.label("第 %d 波    ·    已击退 %d" % [campaign.wave, battle.kills]))
	stack.add_child(UI.button("继续战斗", _resume, true))
	stack.add_child(UI.button("显示 · " + ("全屏 [F11]" if _is_fullscreen() else "窗口 [F11]"), _toggle_fullscreen))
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
	if visual_slice:
		_show_slice_result(won)
	elif campaign.phase in ["won","lost"]:
		_ending()
	else:
		automatic_left = 4.0
		group = "shop"
		_prep()
	sound.play_cue("win" if won else "lose")

func _show_slice_result(won: bool) -> void:
	_clear("ending")
	arena.battle = null
	var panel := UI.panel(28)
	_place(panel, Rect2(454, 232, 532, 436))
	var stack := UI.column(18)
	panel.add_child(stack)
	stack.add_child(UI.label("残关 · 第五波", 17, UI.GOLD))
	stack.add_child(_heading("关隘已守住" if won else "剑修力竭", 42))
	stack.add_child(UI.label("用时 %.1f 秒    击退 %d" % [battle.elapsed, battle.kills], 20, UI.PALE))
	stack.add_child(UI.expand(Control.new()))
	var pitch: int = arena.space_stage.camera.angle if arena.graybox_ratio > 0 else 0
	var framing: int = arena.space_stage.camera.framing if arena.graybox_ratio > 0 else SpaceCamera.DEFAULT_FRAMING
	var fortress: bool = arena.space_stage is FortressGraybox
	stack.add_child(UI.button("重试关隘", _start_visual_slice.bind(arena.graybox_ratio, pitch, framing,
		fortress, arena.painted_fortress), true))
	stack.add_child(UI.button("返回主菜单", _title))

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
	if screen == "passage" and is_instance_valid(passage):
		if get_window().has_focus() or DisplayServer.get_name() == "headless":
			passage.advance(dt, _move_direction())
		return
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
			elif automatic and campaign.choice == "" and not _region_pending():
				automatic_left -= dt
				launch_button.text = "自动出阵    %.1fs" % maxf(0,automatic_left)
				if automatic_left <= 0:
					_start_wave()
		return
	if screen != "battle":
		return
	final_clock_msec = 0
	battle.move(_move_direction())
	if tracking_pointer:
		battle.set_goal(arena.arena_point(arena.get_local_mouse_position()))
	if visual_slice and arena.pass_art.hit_pause_left > 0.0 and not arena.reduced_effects:
		return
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
	if boss_banner_timer > 0.0:
		boss_banner_timer = maxf(0.0, boss_banner_timer - dt)
		if boss_banner and is_instance_valid(boss_banner):
			boss_banner.visible = boss_banner_timer > 0.0
			boss_banner.modulate.a = clampf(minf(boss_banner_timer * 1.6, (2.1 - boss_banner_timer) * 4.5 + 0.15), 0.0, 1.0)
	hud_timer -= dt
	if hud_timer <= 0:
		hud_timer = 0.1
		_update_hud()

func _move_direction() -> Vector2:
	return Vector2(
		int(Input.is_key_pressed(KEY_D) or Input.is_action_pressed("ui_right")) - int(Input.is_key_pressed(KEY_A) or Input.is_action_pressed("ui_left")),
		int(Input.is_key_pressed(KEY_S) or Input.is_action_pressed("ui_down")) - int(Input.is_key_pressed(KEY_W) or Input.is_action_pressed("ui_up"))).normalized()

func _input(event: InputEvent) -> void:
	if event is InputEventMouseButton and not event.pressed:
		tracking_pointer = false
	if event is InputEventKey and event.pressed and not event.echo:
		if event.keycode == KEY_F11 or (event.keycode == KEY_ENTER and event.alt_pressed):
			_toggle_fullscreen()
			get_viewport().set_input_as_handled()
			return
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

