extends Control

const UI := preload("res://interface/atelier.gd")
const Art := preload("res://art/visual_slice_art.gd")
const ICONS := preload("res://assets/visual_slice/skills.svg")
const GOLD := Color("#d6b483")
const MUTED := Color("#a9b8bd")
const PAPER := Color("#f3e5cd")
const BLUE := Color("#80c9eb")
const LIFE := Color("#5dbda8")
const RED := Color("#e14e50")

var game
var sword: Button
var dash: Button
var burst: Button
var pause: Button
var portrait := Art.PORTRAIT
var hint: Label
var hint_left := 0.0
var plate := UI.box(Color("#0b101bf2"), Color("#6e5d47"), 3)
var cooldowns: Array[float] = [0.0, 0.0, 0.0]
var cooldown_peak: Array[float] = [0.0, 0.0, 0.0]

func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	sword = _button("剑气", _show_sword_hint, 0)
	sword.tooltip_text = "剑气自动追击附近敌人。走位可改变出剑位置。"
	dash = _button("冲刺", game._dash, 1)
	dash.tooltip_text = "E 或空格 · 向移动方向冲刺"
	burst = _button("爆发", game._ult, 2)
	burst.tooltip_text = "R · 开启爆发"
	pause = _button("暂停  Esc", game._pause)
	game.speed_button = _button("1×  [F]", game._speed)
	hint = UI.label("御剑贯虹 · 敌人进入射程时自动发出剑气", 17, BLUE)
	hint.visible = false
	add_child(hint)
	resized.connect(_layout)
	_layout()
	refresh()

func _button(value: String, action: Callable, icon_index := -1) -> Button:
	var button := UI.button(value, action)
	button.add_theme_font_size_override("font_size", 16)
	button.add_theme_stylebox_override("normal", UI.box(Color("#101a24f4"), Color("#8b7152"), 9))
	button.add_theme_stylebox_override("hover", UI.box(Color("#213443"), GOLD, 9))
	button.add_theme_stylebox_override("pressed", UI.box(Color("#294358"), BLUE, 9))
	button.add_theme_stylebox_override("disabled", UI.box(Color("#151a22f0"), Color("#554b43"), 9))
	button.add_theme_color_override("font_disabled_color", Color("#a7aaa9"))
	if icon_index >= 0:
		var icon := AtlasTexture.new()
		icon.atlas = ICONS
		icon.region = Rect2(icon_index * 32, 0, 32, 32)
		icon.filter_clip = true
		button.icon = icon
		button.add_theme_constant_override("icon_max_width", 27)
	add_child(button)
	return button

func _layout() -> void:
	var mid := size.x * 0.5
	var bottom := size.y - 78.0
	for i in 3:
		var button: Button = [sword, dash, burst][i]
		button.position = Vector2(mid - 204.0 + i * 138.0, bottom)
		button.size = Vector2(130.0, 47.0)
	pause.position = Vector2(size.x - 130.0, 27.0)
	pause.size = Vector2(106.0, 40.0)
	game.speed_button.position = Vector2(size.x - 219.0, 27.0)
	game.speed_button.size = Vector2(80.0, 40.0)
	hint.position = Vector2(mid - 194.0, bottom - 32.0)
	queue_redraw()

func _show_sword_hint() -> void:
	hint_left = 2.8
	hint.show()

func _process(delta: float) -> void:
	if hint_left > 0.0:
		hint_left = maxf(0.0, hint_left - delta)
		hint.visible = hint_left > 0.0

func refresh() -> void:
	var battle = game.battle
	var rate: float = battle.stats.get("aspd", 1.0) + (0.8 if battle.ult_timer > 0.0 else 0.0)
	cooldowns[0] = maxf(0.0, float(battle.attacks.timers.get("swordlance", 0.0)) / maxf(0.01, rate))
	cooldowns[1] = battle.dash_cd
	cooldowns[2] = battle.ult_cd
	for i in cooldowns.size():
		cooldown_peak[i] = 0.0 if cooldowns[i] <= 0.0 else maxf(cooldown_peak[i], cooldowns[i])
	sword.text = "剑气  自动" if cooldowns[0] <= 0.0 else "剑气 %.1f" % cooldowns[0]
	dash.text = "冲刺  E" if battle.dash_cd <= 0.0 else "冲刺 %.1f" % battle.dash_cd
	burst.text = "爆发  R" if battle.ult_cd <= 0.0 else "爆发 %.1f" % battle.ult_cd
	dash.disabled = battle.dash_cd > 0.0
	burst.disabled = battle.ult_cd > 0.0
	queue_redraw()

func _draw() -> void:
	if not is_instance_valid(game) or game.battle == null or size.x <= 0.0:
		return
	var battle = game.battle
	var top := Vector2(24.0, 22.0)
	var clock := "%02d:%02d" % [floori(battle.elapsed / 60.0), int(battle.elapsed) % 60]
	_panel(Rect2(top, Vector2(236.0, 92.0)))
	_text(top + Vector2(15.0, 25.0), "残关 · 夜守", 18, GOLD, game.serif)
	_text(top + Vector2(154.0, 25.0), clock, 17, MUTED)
	_text(top + Vector2(15.0, 53.0), "第 %02d / 30 波" % battle.wave, 20, PAPER)
	_text(top + Vector2(154.0, 52.0), "击退 %d" % battle.kills, 15, MUTED)
	draw_line(top + Vector2(14.0, 62.0), top + Vector2(221.0, 62.0), Color(GOLD, 0.22))
	_text(top + Vector2(15.0, 82.0), "金币   %d" % game.campaign.gold, 15, GOLD)
	_text(top + Vector2(147.0, 82.0), "修为 Lv.%d" % game.campaign.level, 14, MUTED)
	_draw_vitals(battle)
	_draw_boss(battle)
	_draw_cooldowns()
	_text(Vector2(size.x - 220.0, size.y - 56.0), "WASD / 方向键移动", 16, PAPER)
	_text(Vector2(size.x - 220.0, size.y - 31.0), "左键指路  ·  F11 全屏", 15, MUTED)

func _draw_vitals(battle) -> void:
	var pos := Vector2(24.0, size.y - 112.0)
	_panel(Rect2(pos, Vector2(316.0, 88.0)))
	var portrait_box := Rect2(pos + Vector2(8.0, 8.0), Vector2(72.0, 72.0))
	draw_rect(portrait_box, Color("#202f40"))
	draw_texture_rect(portrait, portrait_box, false)
	draw_rect(portrait_box, Color("#ae8d60"), false, 1.0)
	_text(pos + Vector2(96.0, 25.0), "关隘剑修", 18, GOLD, game.serif)
	var fill := clampf(float(battle.hp) / maxf(1.0, battle.max_hp), 0.0, 1.0)
	_meter(Rect2(pos + Vector2(96.0, 34.0), Vector2(205.0, 11.0)), fill, LIFE if fill > 0.25 else RED)
	var ward_ratio := clampf(float(battle.shield) / maxf(1.0, battle.max_hp), 0.0, 1.0)
	_meter(Rect2(pos + Vector2(96.0, 50.0), Vector2(205.0, 6.0)), ward_ratio, BLUE)
	var life := "气血  %d / %d" % [ceili(battle.hp), ceili(battle.max_hp)]
	_text(pos + Vector2(96.0, 76.0), life, 16, PAPER)
	_text(pos + Vector2(236.0, 76.0), "护盾 %d" % ceili(battle.shield), 14, BLUE if battle.shield > 0.0 else MUTED)

func _draw_boss(battle) -> void:
	for enemy: Dictionary in battle.enemies:
		if not enemy.boss or enemy.hp <= 0:
			continue
		var pos := Vector2(size.x * 0.5 - 237.0, 21.0)
		_panel(Rect2(pos, Vector2(474.0, 64.0)))
		_text(pos + Vector2(17.0, 27.0), "镇关妖将", 21, PAPER, game.serif)
		if enemy.get("frenzied", false):
			_text(pos + Vector2(129.0, 26.0), "狂暴", 16, RED.lightened(0.32))
		var fill := clampf(float(enemy.hp) / maxf(1.0, enemy.max_hp), 0.0, 1.0)
		_text(pos + Vector2(412.0, 26.0), "%d%%" % ceili(fill * 100.0), 16, GOLD)
		_meter(Rect2(pos + Vector2(17.0, 39.0), Vector2(440.0, 11.0)), fill, RED)
		var marker := pos + Vector2(237.0, 38.0)
		draw_line(marker, marker + Vector2(0.0, 13.0), Color("#e6b59a"), 1.5)
		break

func _draw_cooldowns() -> void:
	var buttons := [sword, dash, burst]
	for i in buttons.size():
		var button: Button = buttons[i]
		var fill := 1.0 - clampf(cooldowns[i] / maxf(0.01, cooldown_peak[i]), 0.0, 1.0)
		_meter(Rect2(button.position + Vector2(1.0, 51.0), Vector2(button.size.x - 2.0, 4.0)),
			fill, GOLD if i == 2 else BLUE)

func _text(pos: Vector2, value: String, pixels: int, color: Color, font: Font = null) -> void:
	var face := font if font != null else get_theme_default_font()
	draw_string(face, pos, value, HORIZONTAL_ALIGNMENT_LEFT, -1, pixels, color)

func _panel(rect: Rect2) -> void:
	draw_style_box(plate, rect)
	draw_line(rect.position + Vector2(8.0, 1.0), rect.position + Vector2(43.0, 1.0), GOLD, 2.0)
	draw_line(rect.end - Vector2(43.0, 1.0), rect.end - Vector2(8.0, 1.0), GOLD, 2.0)

func _meter(rect: Rect2, fill: float, color: Color) -> void:
	draw_rect(rect, Color("#2a1d26"))
	if fill > 0.0:
		var amount := Rect2(rect.position, Vector2(rect.size.x * fill, rect.size.y))
		draw_rect(amount, color.darkened(0.13))
		draw_line(amount.position + Vector2(0.0, 1.0), Vector2(amount.end.x, amount.position.y + 1.0),
			color.lightened(0.48), 1.3)
	draw_rect(rect, Color("#6e564d"), false, 1.0)
