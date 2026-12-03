extends SceneTree

const Battle := preload("res://combat/battle.gd")
const Main := preload("res://main.tscn")
const STEP := 1.0 / 60.0

var game
var failures := 0
var capture := false

func _initialize() -> void:
	call_deferred("_run")

func _check(condition: bool, detail: String) -> void:
	if not condition:
		printerr("FAIL: ", detail)
		failures += 1

func _run() -> void:
	capture = "--capture" in OS.get_cmdline_user_args()
	game = Main.instantiate()
	root.add_child(game)
	game.set_physics_process(false)
	game.arena.set_process(false)
	game._start_visual_slice()
	game.arena._process(0.0)
	_check(game.screen == "battle" and game.battle.wave == 5, "menu enters W5 directly")
	_check(game.campaign.practice and game.campaign.save_path.is_empty(), "practice has no save writes")
	_check(game.battle.stats.get("skills", {}).has("swordlance"), "practice uses the wind build")
	_check(game.slice_hud.sword.is_inside_tree() and game.slice_hud.dash.is_inside_tree()
		and game.slice_hud.burst.is_inside_tree(), "three skill controls are visible")
	_check(game.arena._hero_frame(1.0).texture != null, "the hero atlas is imported")
	game.slice_hud.dash.pressed.emit()
	game.arena._process(STEP)
	_check(game.battle.dash_cd > 0.0 and game.arena.pass_art.hero_pose(false) == "dash", "dash uses the dash pose")
	game.slice_hud.burst.pressed.emit()
	_check(game.battle.ult_cd > 0.0, "burst uses the existing combat action")
	_check_warnings()
	game._start_visual_slice()
	game.arena._process(0.0)
	await _play_wave()
	game._title()
	game.begin_run(2026)
	_check(not game.visual_slice and game.campaign.wave == 1 and game.campaign.choice == "starter",
		"ordinary campaign enters W1 and uses ordinary visuals")
	if failures == 0:
		print("Visual slice test passed: W5, three controls, dash pose, sword cast, enemy mix, matching fan damage, and campaign isolation.")
	game.queue_free()
	await process_frame
	await process_frame
	quit(1 if failures else 0)

func _check_warnings() -> void:
	var battle := Battle.new()
	var center := Vector2(450.0, 300.0)
	battle.begin(5, game.campaign.stats(), 2026)
	battle.hazard("warn", center, 3.0, 0.015, 25.0, "boss1", "", Vector2.RIGHT)
	var sweep: Dictionary = battle.effects.back()
	_check(battle.warning_hits(sweep, center + Vector2(70, 0)), "fan hits in front")
	_check(not battle.warning_hits(sweep, center + Vector2(0, 40)), "fan clears the flank")
	_check(not battle.warning_hits(sweep, center + Vector2(98, 0)), "fan stops at the drawn radius")
	battle.hero_pos = center + Vector2(0, 40)
	battle._update_effects(STEP)
	_check(battle.damage_taken == 0.0, "standing beside a real fan takes zero damage")
	_check(battle.effects.back().kind == "ring" and battle.effects.back().has("sweep_direction"),
		"impact retains the telegraphed outline")
	battle.hazard("warn", center, 3.0, 0.015, 25.0, "boss1", "", Vector2.RIGHT)
	battle.hero_pos = center + Vector2(72, 0)
	battle._update_effects(STEP)
	_check(battle.damage_taken > 0.0, "staying in the real fan deals damage")
	battle.hazard("warn", center, 3.0, 0.015, 25.0, "boss1")
	_check(battle.warning_hits(battle.effects.back(), center + Vector2(0, 40)),
		"the ordinary campaign warning remains circular")

func _play_wave() -> void:
	var saw_soldier := false
	var saw_wolf := false
	var saw_boss := false
	var saw_cast := false
	var saw_fan := false
	var captured_wave := false
	var captured_fan := false
	for tick in 2400:
		if game.screen == "reward":
			for node in game.find_children("*", "Button", true, false):
				if node.has_meta("action_id") and not node.disabled:
					node.pressed.emit()
					break
			continue
		if game.screen != "battle":
			break
		var battle = game.battle
		var active_fan: Dictionary = {}
		var boss: Dictionary = {}
		var squad := {}
		for enemy: Dictionary in battle.enemies:
			if enemy.boss:
				boss = enemy
			squad[enemy.kind] = true
		for fx: Dictionary in battle.effects:
			if fx.kind == "warn" and fx.has("sweep_direction"):
				active_fan = fx
				break
		saw_soldier = saw_soldier or squad.has("slime")
		saw_wolf = saw_wolf or squad.has("wolf")
		saw_boss = saw_boss or not boss.is_empty()
		saw_cast = saw_cast or game.arena.pass_art.swing_left > 0.0
		saw_fan = saw_fan or not active_fan.is_empty()

		if capture and not captured_wave and battle.elapsed >= 4.2 and battle.enemies.size() >= 4 and squad.has("wolf") \
				and squad.has("slime") and game.arena.pass_art.swing_left > 0.045:
			await _capture("w5-sword-strike")
			captured_wave = true
		if capture and not captured_fan and not active_fan.is_empty() and active_fan.life < 0.36:
			await _capture("w5-general-sweep")
			captured_fan = true
		if saw_cast and saw_fan and saw_soldier and saw_wolf and saw_boss \
				and (not capture or (captured_wave and captured_fan)):
			break

		if not active_fan.is_empty():
			var position: Vector2 = active_fan.pos
			var aim: Vector2 = active_fan.sweep_direction
			battle.set_goal(battle.bound(position + aim.orthogonal() * 84.0, 1.2))
		elif not boss.is_empty():
			battle.set_goal(battle.bound(Vector2(boss.pos) + Vector2(30.0, 0.0), 1.2))
		else:
			battle.set_goal(Vector2(309.0, 320.0))
		game._physics_process(STEP)
		game.arena._process(STEP)

	_check(saw_soldier and saw_wolf and saw_boss, "ordinary W5 spawn plan reached all three enemy silhouettes")
	_check(saw_cast, "the existing swordlance attack drove a visible swing")
	_check(saw_fan, "the W5 boss AI scheduled a directional fan in live play")
	if capture:
		_check(captured_wave and captured_fan, "captured sword strike and active boss warning")

func _capture(name_value: String) -> void:
	game._update_hud()
	game.arena.queue_redraw()
	await process_frame
	await RenderingServer.frame_post_draw
	var directory := ProjectSettings.globalize_path("res://build/evidence")
	DirAccess.make_dir_recursive_absolute(directory)
	var shot := root.get_texture().get_image()
	_check(shot != null and not shot.is_empty(), "real game framebuffer " + name_value)
	if shot != null and not shot.is_empty():
		_check(shot.save_png(directory.path_join(name_value + ".png")) == OK, "save " + name_value)
