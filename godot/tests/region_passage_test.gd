extends SceneTree

const Main := preload("res://main.tscn")
const Training := preload("res://practice/training.gd")
const Passage := preload("res://interface/region_passage.gd")
const STEP := 1.0 / 60.0

var failures := 0

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	for wave in [10, 20]:
		await _cross(wave)
	await _fail_w20()
	if failures == 0:
		print("PASS region passages: W10/W20 rewards, traversal, closed gates, state continuity and W20 failure.")
	quit(1 if failures else 0)

func _new_game(wave: int) -> Control:
	var game := Main.instantiate()
	root.add_child(game)
	game.set_physics_process(false)
	game.sound.muted = true
	game.campaign.save_path = ""
	game.begin_run(2026)
	Training.apply_to(game.campaign, wave, "wind", "standard")
	game.current_region = game.campaign.stage()
	game._start_wave()
	return game

func _cross(wave: int) -> void:
	var game := _new_game(wave)
	game.battle.hero_pos = Vector2(280.0, 26.0)
	game._finish(true)
	_check(game.screen == "prep" and game.campaign.wave == wave + 1, "W%d resolves normally before transit" % wave)
	_check(game.campaign.choice == ("w10" if wave == 10 else "w20"), "W%d still presents the breakthrough reward" % wave)
	game._start_wave()
	_check(game.screen == "prep", "W%d pending rewards block opening the passage" % wave)
	for _choice in range(8):
		if game.campaign.choice == "":
			break
		var actions: Array = game.campaign.actions()
		var take := actions.filter(func(action: Dictionary) -> bool: return str(action.id).begins_with("pick/"))
		if take.is_empty():
			break
		game._action(take[0].id)
	game._start_wave()
	var transit: Passage = game.passage
	_check(game.screen == "passage" and transit != null, "W%d prep opens the walkable route" % wave)
	if transit == null:
		game.queue_free()
		await process_frame
		return
	var build: Dictionary = game.campaign.stats()
	var rng: int = game.campaign.rng_state
	var gold: int = game.campaign.gold
	var hp: float = game.campaign.hp
	var shield: float = game.campaign.shield
	_check(transit.feet == Vector2(280.0, 26.0), "The route opens at the end-of-wave position")
	_input_for(game, "ui_up", 50)
	_check(is_zero_approx(transit.feet.y) and not transit.entered, "The guard wall blocks walking off the route")
	_input_for(game, "ui_right", 49)
	_input_for(game, "ui_up", 19)
	_check(transit.entered, "The player crossed the open source gate")
	_input_for(game, "ui_down", 45)
	_check(transit.feet.y <= 0.0, "The source gate cannot be crossed in reverse")
	_input_for(game, "ui_up", 1, 2.0)
	_check(transit.gate_closed and game.campaign.phase == "prep" and game.arena.battle == null,
		"The far gate closes with no active battle or enemies in transit")
	_check(game.campaign.stats() == build and game.campaign.rng_state == rng and game.campaign.gold == gold,
		"The corridor does not modify builds, consume randomness or grant rewards")
	_input_for(game, "ui_down", 1, 0.61)
	_check(game.screen == "battle" and game.battle.wave == wave + 1, "The normal battle resumes inside the new region")
	_check(is_equal_approx(game.battle.hero_pos.y, 600.0 - Passage.ARRIVAL_DEPTH), "The battle starts at the walkable arrival position")
	_check(game.battle.hp == hp and game.battle.shield == shield, "New battle retains campaign life and shield")
	_check(game.battle.dash_cd == 0.0 and game.battle.ult_cd == 0.0, "Keeps the baseline wave-start cooldown behavior")
	game.queue_free()
	await process_frame

func _fail_w20() -> void:
	var game := _new_game(20)
	game._finish(false)
	game._start_wave()
	_check(game.campaign.phase == "lost" and game.screen == "ending" and game.passage == null, "Losing W20 ends the run")
	game.queue_free()
	await process_frame

func _input_for(game: Control, action: String, steps: int, delta := STEP) -> void:
	Input.action_press(action)
	for _i in range(steps):
		game._physics_process(delta)
	Input.action_release(action)

func _check(condition: bool, message: String) -> void:
	if not condition:
		failures += 1
		printerr("FAIL: " + message)
