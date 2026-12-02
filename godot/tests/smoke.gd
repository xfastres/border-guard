extends SceneTree

var game
var failures := 0
var visuals := false

func _initialize() -> void:
	call_deferred("_run")

func check(ok: bool, description: String) -> void:
	if not ok:
		printerr("FAIL ", description)
		failures += 1

func button_with_action() -> Button:
	for node in game.find_children("*","Button",true,false):
		if node.has_meta("action_id") and not node.disabled:
			return node
	return null

func capture(label: String) -> void:
	if not visuals: return
	await process_frame
	await process_frame
	await RenderingServer.frame_post_draw
	var folder := ProjectSettings.globalize_path("res://build/evidence")
	DirAccess.make_dir_recursive_absolute(folder)
	var err := root.get_texture().get_image().save_png(folder.path_join(label + ".png"))
	check(err == OK, "save capture " + label)

func _run() -> void:
	visuals = "--capture" in OS.get_cmdline_user_args()
	check(change_scene_to_file("res://main.tscn") == OK, "load game scene")
	await scene_changed
	game = current_scene
	if not game.has_method("begin_run"):
		printerr("Main scene controller unavailable")
		quit(1)
		return
	game.campaign.save_path = ""
	check(game.screen == "title", "main menu")
	await capture("title")
	game.begin_run(2026)
	check(game.campaign.wave == 1 and game.campaign.choice == "starter", "starter gate")
	var first := button_with_action()
	if first == null:
		printerr("Missing starter card")
		quit(1)
		return
	await capture("starter")
	first.pressed.emit()
	check(game.campaign.choice == "", "starter card selects a skill")
	await capture("shop")
	for action in game.campaign.actions():
		if str(action.id).begins_with("buy/") and action.enabled:
			game._action(action.id)
			if game.campaign.choice == "purchase": game._action("pay")
			break
	game.launch_button.pressed.emit()
	check(game.screen == "battle", "start through prep button")
	if game.screen != "battle":
		quit(1)
		return
	game._pause()
	var elapsed: float = game.battle.elapsed
	game._physics_process(1.0/60)
	check(game.battle.elapsed == elapsed, "pause stops simulation")
	game._resume()
	game._dash()
	check(game.battle.dash_cd > 0, "dash activates")
	var ticks := 0
	while game.screen in ["battle","reward"] and ticks < 20000:
		if game.screen == "reward":
			button_with_action().pressed.emit()
			ticks += 1
			continue
		game.battle.set_goal(Vector2(480,300)+Vector2.from_angle(ticks/150.0)*185)
		if game.battle.ult_cd <= 0: game._ult()
		game._physics_process(1.0/60)
		ticks += 1
	check(game.campaign.wave == 2 and game.cleared == 1, "clear actual W1 and award progress")
	if failures: print("W1 diagnostics: ", game.screen, " ", game.battle.report())
	game.begin_run(2026,[30,"fire","strong"])
	check(game.campaign.practice and game.campaign.save_path == "", "practice persistence isolation")
	game.launch_button.pressed.emit()
	for frame in 550:
		if game.screen == "battle":
			game._physics_process(1.0/60)
		elif game.screen == "reward":
			button_with_action().pressed.emit()
	await capture("w30")
	game._retire()
	check(game.campaign.phase == "lost" and game.screen == "ending", "settlement")
	await capture("settlement")
	if failures == 0: print("Godot smoke test passed: title, starter, prep, W1 clear, pause, dash, W30 practice and settlement.")
	quit(1 if failures else 0)
