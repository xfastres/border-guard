extends SceneTree

const Main := preload("res://main.tscn")
const Camera := preload("res://art/space_projection.gd")
const Graybox := preload("res://art/space_graybox.gd")
const STEP := 1.0 / 60.0
const RATIOS := [20, 22, 25]
const SOLDIER_FEET := [
	Vector2(0.18, 0.79), Vector2(0.27, 0.59), Vector2(0.37, 0.55),
	Vector2(0.47, 0.64), Vector2(0.53, 0.54), Vector2(0.62, 0.57),
	Vector2(0.62, 0.76), Vector2(0.75, 0.77), Vector2(0.87, 0.69),
]

var game
var failures := 0

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	game = Main.instantiate()
	root.add_child(game)
	game.set_physics_process(false)
	game.arena.set_process(false)
	game.sound.muted = true
	await process_frame
	_check_space()
	if "--capture" in OS.get_cmdline_user_args():
		for ratio in RATIOS:
			await _capture(ratio)
	elif "--walk" in OS.get_cmdline_user_args():
		await _walk()
	game.queue_free()
	await process_frame
	if failures == 0:
		print("PASS stage 1: 16:9 frame, feet and contact, depth sizing, W5 controls and campaign isolation.")
	quit(1 if failures else 0)

func _check_space() -> void:
	game._start_visual_slice(22)
	game.arena._process(0.0)
	var arena = game.arena
	var battle = game.battle
	var start: Vector2 = battle.hero_pos
	var frame: Vector2 = Camera.VIEW * arena.field_scale
	_check(is_equal_approx(frame.aspect(), 16.0 / 9.0), "16:9 drawing area")
	_check(game.screen == "battle" and battle.wave == 5 and game.campaign.practice,
		"review uses isolated W5 practice")
	_check(not arena.night_pass.visible and not arena.landscape_display.visible,
		"the graybox displays its own geometry")
	_check(Camera.point(start).distance_to(Camera.HERO_FEET) < 0.01, "start feet at 36%, 75%")
	for ratio in RATIOS:
		_check(is_equal_approx(Graybox.actor_height(start, ratio, false) / Camera.VIEW.y, ratio / 100.0),
			"hero starts at %d%% height with the same foot position" % ratio)
	var boss := Camera.unproject(Camera.BOSS_FEET)
	_check(is_equal_approx(Graybox.actor_height(boss, 0, true) / Camera.VIEW.y, 0.40),
		"boss reference mark gives 40% height on the right")
	var far: Vector2 = battle.bound(Vector2(480, 0), 1.2)
	var near: Vector2 = battle.bound(Vector2(480, 600), 1.2)
	_check(Graybox.actor_height(near, 0, false) > 1.55 * Graybox.actor_height(far, 0, false),
		"same soldier is visibly larger at the front of the playable court")
	var old_shake: Vector2 = arena.shake_offset
	arena.shake_offset = Vector2(7.0, -5.0)
	for y in [far.y, 300.0, near.y]:
		for x in [38.4, 480.0, 921.6]:
			var world := Vector2(x, y)
			var foot: Vector2 = arena._screen_foot(world)
			_check(arena.arena_point(foot).distance_to(world) < 0.02,
				"the same feet, pointer and battle coordinates at %s" % world)
	var enemy: Dictionary = battle.spawn("slime", "east", 1.0, Vector2(490, 285))
	var radius: float = enemy.radius
	var rim := Camera.fan(enemy.pos, radius, 0.0, TAU, 24)
	for i in 24:
		var world: Vector2 = arena.arena_point(arena._origin() + rim[i] * arena.field_scale)
		_check(absf(world.distance_to(enemy.pos) - radius) < 0.02, "drawn footprint uses the enemy collision radius")
	battle.hazard("warn", Vector2(450, 300), 3.0, 2.0, 25.0, "boss1", "", Vector2.RIGHT)
	var warning: Dictionary = battle.effects.back()
	for offset in [Vector2(70, 0), Vector2(98, 0), Vector2(0, 40)]:
		var world: Vector2 = arena.arena_point(arena._screen_foot(warning.pos + offset))
		_check(battle.warning_hits(warning, world) == (offset == Vector2(70, 0)),
			"the new projection preserves the fan hit and miss boundaries")
	arena.shake_offset = old_shake
	Input.action_press("ui_up")
	game._physics_process(STEP)
	Input.action_release("ui_up")
	_check(battle.hero_pos.y < start.y, "keyboard input moves the real Battle hero up the court")
	_check(arena._screen_foot(battle.hero_pos).y < arena._screen_foot(start).y, "walking toward the back moves feet up the frame")
	game._title()
	game.begin_run(2026)
	_check(arena.graybox_ratio == 0 and game.campaign.wave == 1, "ordinary campaign resets the review camera")

func _capture(ratio: int) -> void:
	game._start_visual_slice(ratio)
	game.overlay.hide()
	var battle = game.battle
	# Review the three heights against identical positions without changing the W5 spawn table.
	battle.spawn("boss1", "east", 1.0, Camera.unproject(Camera.BOSS_FEET))
	for foot: Vector2 in SOLDIER_FEET:
		battle.spawn("slime", "east", 1.0, Camera.unproject(foot * Camera.VIEW))
	game.arena._process(0.0)
	await process_frame
	await RenderingServer.frame_post_draw
	var image := root.get_texture().get_image()
	_check(image != null and image.get_size() == Vector2i(Camera.VIEW), "captured 1600×900 engine framebuffer")
	if image != null and not image.is_empty():
		var directory := ProjectSettings.globalize_path("res://build/evidence")
		DirAccess.make_dir_recursive_absolute(directory)
		var path := directory.path_join("Border-Guard-Stage1-%d.png" % ratio)
		_check(image.save_png(path) == OK, "saved " + path.get_file())

func _walk() -> void:
	game._start_visual_slice(22)
	game.overlay.hide()
	game.arena.reduced_effects = true
	var start: Vector2 = game.battle.hero_pos
	for frame in 176:
		if frame == 18:
			Input.action_press("ui_up")
		if frame == 103:
			Input.action_release("ui_up")
		if frame == 112:
			Input.action_press("ui_right")
		if frame == 152:
			Input.action_release("ui_right")
		for _tick in 2:
			game._physics_process(STEP)
		game.arena._process(STEP * 2.0)
		await process_frame
	var end: Vector2 = game.battle.hero_pos
	var start_px := Graybox.actor_height(start, 22, false)
	var end_px := Graybox.actor_height(end, 22, false)
	_check(end.y < 115.0 and end.x > start.x, "recorded input reached the far side and then moved sideways")
	_check(end_px < start_px * 0.76, "the same moving hero gets smaller with distance")
	print("Stage 1 walk: start %s (%.1f px), end %s (%.1f px)." % [start, start_px, end, end_px])

func _check(condition: bool, message: String) -> void:
	if not condition:
		printerr("FAIL: ", message)
		failures += 1
