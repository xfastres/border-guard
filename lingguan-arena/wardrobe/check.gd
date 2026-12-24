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
			check(j.Jade.visible == (weapon == 0) and j.Iron.visible == (weapon == 1), "Blade overlap")
			for mode in 3:
				scene.controls[2][mode].pressed.emit()
				check(scene.selection[2] == mode, "Action selection")
				for step in 32:
					var u := step/32.0
					actor.rotation.y = u*TAU
					actor.pose(u*1.2, float(mode==1), u if mode==2 else 0.0)
					for blade in [j.Jade, j.Iron]:
						check(blade.global_position.is_equal_approx(j.Grip.global_position), "Grip offset")
						check(is_equal_approx(blade.global_basis.determinant(), 1.0), "Blade transform")
	scene.compare.pressed.emit()
	check(scene.other.visible and not scene.panel.visible, "Comparison view")
	scene.overhead.pressed.emit()
	check(scene.camera.rotation.x < -0.6, "Overhead view")
	if not failed:
		print("WARDROBE PASS 4 loadouts, 3 actions, 384 poses, comparison and overhead")
	scene.free()
	quit(int(failed))
