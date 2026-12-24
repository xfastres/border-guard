extends SceneTree

func _initialize() -> void:
	check.call_deferred()

func check() -> void:
	var stage = preload("CloudCourt.tscn").instantiate()
	root.add_child(stage)
	stage.set_process(false)
	stage.pair = true
	var count := 0
	for weapon in 2:
		stage.weapon = weapon
		for direction in [-1,1]:
			stage.facing = direction
			for sample in range(-4,101):
				var frame:int = 4 if sample>=0 else [1,2,3,7][-sample-1]
				var t := maxf(sample*.01,0)
				stage.refresh(frame,t)
				var r: Dictionary = stage.arm_at(t)
				for node in stage.actors:
					var art: Sprite3D = node.get_node("Figure")
					var blade: MeshInstance3D = node.get_node("Jian")
					var hand: Sprite3D = node.get_node("Grip")
					var grip := Vector2(direction*blade.position.x,blade.position.y)
					var normal := blade.basis.x.dot(hand.basis.x)
					var correct:bool = blade.mesh==stage.blades[weapon] and absf(normal)<.0001
					correct = correct and Vector2(hand.position.x,hand.position.y).is_equal_approx(Vector2(blade.position.x,blade.position.y))
					for layer in [art,hand,node.get_node("Upper"),node.get_node("Lower")]:
						if layer.visible:
							correct = correct and Rect2(Vector2.ZERO,layer.texture.get_size()).encloses(layer.region_rect)
					if frame==4:
						var expected:Vector2 = Vector2(r.grip.x,-r.grip.y)*stage.UNIT
						correct = correct and grip.is_equal_approx(expected)
						correct = correct and is_equal_approx(r.shoulder.distance_to(r.elbow),76.0)
						correct = correct and is_equal_approx(r.elbow.distance_to(r.wrist),64.0)
					if not correct:
						push_error("Registration failed at %s, frame %s" % [t,frame])
						quit(1)
						return
					count+=1
	print("CloudCourt PASS ",count," layer, grip and blade registrations")
	if "--capture" in OS.get_cmdline_user_args():
		stage.weapon = 0
		for t in [0.0,.345,.585,.73]:
			stage.refresh(4,t)
			for i in 3:
				await process_frame
			await RenderingServer.frame_post_draw
			root.get_texture().get_image().save_png("user://swing%d.png" % roundi(t*1000))
	quit()
