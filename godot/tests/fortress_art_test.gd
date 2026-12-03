extends "res://tests/fortress_graybox_test.gd"
## Compares gameplay to Stage 2 while capturing the updated live render.

var painted := false

func _run() -> void:
	game = Main.instantiate()
	root.add_child(game)
	game.set_physics_process(false)
	game.arena.set_process(false)
	game.sound.muted = true
	await process_frame
	var reference := _replay(true)
	painted = true
	var updated := _replay(true)
	_check(reference == updated, "The painted fortress keeps Stage 2 W5 movement, damage, and enemy positions")
	_check(game.arena.painted_fortress, "The W5 review selected the painted fortress")
	var args := OS.get_cmdline_user_args()
	if "--managed-projection" in args:
		_check(game.arena.space_stage.camera.managed_projection != null, "W5 attached a managed camera projector")
	if "--capture" in args:
		await _capture_art()
		await _record_walk(true)
	elif "--record" in args:
		await _record_walk(false)
	game.queue_free()
	await process_frame
	if failures == 0:
		print("PASS fortress art: unchanged deterministic W5 walk and battle outcome.")
	quit(1 if failures else 0)

func _start_fortress(enabled: bool, hud := true) -> void:
	game._start_visual_slice(Graybox.DEFAULT_RATIO, 0, Camera.DEFAULT_FRAMING, enabled, painted)
	game.overlay.visible = hud
	game.arena.reduced_effects = true
	game.arena._process(0.0)

func _capture_art() -> void:
	_start_fortress(true, false)
	var overview := await _framebuffer()
	if overview != null:
		_save(overview, "fortress-overview-%dx%d" % [overview.get_width(), overview.get_height()])
	_start_fortress(true)
	var camera: Camera = game.arena.space_stage.camera
	var battle = game.battle
	battle.hero_pos = camera.unproject(Camera.STAGE_HERO_FEET)
	battle.spawn("boss1", "east", 5.0, camera.boss_start)
	for i in SOLDIER_FEET.size():
		var foot: Vector2 = SOLDIER_FEET[i]
		battle.spawn("wolf" if i % 3 == 1 else "slime", "east", 5.0, camera.unproject(foot * Camera.VIEW))
	for enemy: Dictionary in battle.enemies:
		if enemy.kind == "boss1":
			enemy.special = 0.01
	for _frame in range(8):
		_tick_frame()
	_check(battle.effects.any(func(effect: Dictionary) -> bool: return effect.kind == "warn"),
		"Boss AI produced a live warning before the capture")
	game._update_hud()
	game.arena._process(0.0)
	var fight := await _framebuffer()
	if fight != null:
		_save(fight, "fortress-boss-%dx%d" % [fight.get_width(), fight.get_height()])

func _save(image: Image, label: String) -> void:
	var directory := ProjectSettings.globalize_path("res://build/evidence/fortress-art")
	DirAccess.make_dir_recursive_absolute(directory)
	var name := label
	if label == "BG-Stage2-D-Player-Movement":
		name = "fortress-movement-%dx%d" % [image.get_width(), image.get_height()]
	_check(image.save_png(directory.path_join(name + ".png")) == OK, "saved " + name)

func _framebuffer() -> Image:
	await process_frame
	await RenderingServer.frame_post_draw
	var image := root.get_texture().get_image()
	if image == null:
		_check(false, "no Godot framebuffer was returned")
		return null
	var actual := image.get_size()
	if actual not in [Vector2i(1600, 900), Vector2i(1920, 1080)]:
		_check(false, "expected a 1600×900 or 1920×1080 framebuffer, got %s" % str(actual))
		return null
	return image
