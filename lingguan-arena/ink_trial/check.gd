extends SceneTree

func _initialize() -> void:
	check.call_deferred()

func check() -> void:
	var stage = preload("CloudCourt.tscn").instantiate()
	root.add_child(stage)
	stage.set_process(false)
	stage.pair = true
	var count := 0
	for look in 2:
		stage.look = look
		for weapon in 2:
			stage.weapon = weapon
			for direction in [-1,1]:
				stage.facing = direction
				for frame in 8:
					stage.refresh(frame)
					var pose: Array = stage.POSES.data[frame]
					for j in 2:
						var node = stage.actors[j]
						var art: Sprite3D = node.get_node("Figure")
						var blade: MeshInstance3D = node.get_node("Jian")
						var dims := Rect2(Vector2.ZERO,art.texture.get_size())
						var delta: Vector2 = Vector2(pose[6]-pose[4],pose[5]-pose[7])*stage.UNIT
						var grip := Vector2(direction*blade.position.x,blade.position.y)
						if not (dims.encloses(art.region_rect) and art.texture==stage.LOOKS[look^j] and blade.mesh==stage.blades[weapon] and grip.is_equal_approx(delta)):
							push_error("Invalid frame %d" % frame)
							quit(1)
							return
						count+=1
	print("CloudCourt PASS ",count," sprite and weapon registrations")
	if "--capture" in OS.get_cmdline_user_args():
		stage.look = 0
		stage.facing = 1
		stage.weapon = 0
		stage.refresh(0)
		for i in 4:
			await process_frame
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://court.png")
	quit()
