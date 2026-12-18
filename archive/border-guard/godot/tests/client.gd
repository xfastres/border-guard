extends SceneTree
## Drive the game's normal Controls with viewport pointer and key events.
var failed := false
var game

func _initialize() -> void:
	call_deferred("_exercise")

func _click(button: Button) -> void:
	await process_frame
	await process_frame
	if not button or button.disabled:
		failed = true
		printerr("Client test could not select expected button")
		return
	var point := button.get_global_rect().get_center()
	var motion := InputEventMouseMotion.new()
	motion.position = point
	root.push_input(motion,true)
	for down in [true,false]:
		var mouse := InputEventMouseButton.new()
		mouse.button_index=MOUSE_BUTTON_LEFT
		mouse.position=point
		mouse.pressed=down
		root.push_input(mouse,true)
	await process_frame
	await process_frame

func _find(prefix: String) -> Button:
	for node in game.find_children("*","Button",true,false):
		if node.is_visible_in_tree() and (node.text.begins_with(prefix) or str(node.get_meta("action_id","")).begins_with(prefix)):
			return node
	return null

func _check(ok: bool, msg: String) -> void:
	if not ok:
		failed = true
		printerr("Client failed: ",msg)

func _key(code: Key) -> void:
	for down in [true,false]:
		var key := InputEventKey.new()
		key.keycode=code
		key.pressed=down
		root.push_input(key,true)

func _exercise() -> void:
	change_scene_to_file("res://main.tscn")
	await scene_changed
	game=current_scene
	if not game.has_method("begin_run"):
		printerr("Missing packaged game controller")
		quit(1)
		return
	game.campaign.save_path=""
	await process_frame
	await _click(_find("开 启"))
	await _click(_find("pick/"))
	_check(game.screen=="prep" and game.campaign.choice=="","starter card")
	await _click(_find("buy/"))
	await _click(_find("pay"))
	_check(game.campaign.gold<57,"purchase hit test")
	await _click(_find("开始第"))
	if game.screen!="battle":
		printerr("Failed to enter exported battle")
		quit(1)
		return
	_key(KEY_E)
	_check(game.battle.dash_cd>0,"dash input")
	_key(KEY_P)
	_check(game.screen=="pause","pause input")
	await _click(_find("继续战斗"))
	_check(game.screen=="battle","continue")
	_key(KEY_ESCAPE)
	await _click(_find("放弃本局"))
	_check(game.screen=="ending","settlement")
	await _click(_find("查看逐波"))
	_check(game.screen=="records","wave report")
	if not failed: print("CONTROL INPUT PASS: native pointer + keyboard, shop, battle, settings and settlement")
	await create_timer(.8).timeout
	quit(1 if failed else 0)

