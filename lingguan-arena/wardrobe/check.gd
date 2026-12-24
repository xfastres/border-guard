extends SceneTree
## Run after importing the project. The checks do not use a game save.

var failed := false

func check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		failed = true

func _initialize() -> void:
	run.call_deferred()

func run() -> void:
	var scene = preload("res://wardrobe/Atelier.tscn").instantiate()
	root.add_child(scene)
	scene.set_process(false)
	var actor = scene.hero
	check(actor.outfits[0].size() == 6 and actor.outfits[1].size() == 6, "Missing costume parts")
	for outfit in 2:
		for weapon in 2:
			scene.controls[0][outfit].pressed.emit()
			scene.controls[1][weapon].pressed.emit()
			for group in 2:
				for part in actor.outfits[group]:
					check(part.visible == (group == outfit), "Wrong garment " + part.name)
			var j: Dictionary = actor.joints

			for mode in 3:
				scene.controls[2][mode].pressed.emit()
				check(scene.selection[2] == mode, "Action selection")
				check(j.OpenPalm.visible == (mode != 2) and j.Fist.visible == (mode == 2), "Hand state")
				for k in ["Jade", "Iron"]:
					var active: bool = (k == "Jade") == (weapon == 0)
					check(j[k+"Sheath"].visible == active, "Scabbard")
					check(j[k+"Hilt"].visible == (active and mode != 2), "Hilt overlap")
					check(j[k].visible == (active and mode == 2), "Blade overlap")
				for step in 32:
					var u := step/32.0
					actor.rotation.y = u*TAU
					actor.pose(u*1.2, float(mode==1), u if mode==2 else 0.0)
					for blade in [j.Jade, j.Iron]:
						check(blade.global_position.is_equal_approx(j.Grip.global_position), "Grip offset")
						check(is_equal_approx(blade.global_basis.determinant(), 1.0), "Blade transform")
	var lids: MeshInstance3D = actor.joints.Eyelids
	check(lids.find_blend_shape_by_name("Blink") == 0, "Blink shape missing")
	for sample in [[2.65, 0.0], [2.695, 0.5], [2.75, 1.0], [2.845, 0.5], [2.92, 0.0]]:
		actor.pose(sample[0], 0.0, 0.0)
		check(is_equal_approx(lids.get_blend_shape_value(0), sample[1]), "Blink at %s" % sample[0])
	scene.compare.pressed.emit()
	check(scene.other.visible and not scene.panel.visible, "Comparison view")
	scene.overhead.pressed.emit()
	check(scene.camera.rotation.x < -0.6, "Overhead view")
	for key in [KEY_F, KEY_S, KEY_B]:
		var event := InputEventKey.new()
		event.keycode = key
		event.pressed = true
		scene._unhandled_input(event)
		check(not scene.high and not scene.rotating and scene.selection[2] == 0, "Reference pose")
		check(is_equal_approx(scene.yaw, {KEY_F: 0.0, KEY_S: -PI/2, KEY_B: PI}[key]), "Reference yaw")
	if not failed:
		print("WARDROBE PASS 4 loadouts, 3 actions, 384 poses, comparison and overhead")
	scene.free()
	quit(int(failed))
