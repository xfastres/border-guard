extends SceneTree

func _initialize() -> void:
	call_deferred("_check_main_scene")


func _check_main_scene() -> void:
	var scene_path: String = ProjectSettings.get_setting("application/run/main_scene")
	var error := change_scene_to_file(scene_path)
	if error != OK:
		printerr("Failed to load the main scene: ", error_string(error))
		quit(1)
		return

	await scene_changed
	if not current_scene.get_node_or_null("Status") is Label:
		printerr("Main scene is missing its status label")
		quit(1)
		return

	print("Godot smoke test passed")
	quit(0)
