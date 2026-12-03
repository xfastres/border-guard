extends SceneTree
## Sustained near-cap enemy workload. Measures battle.step CPU separately from rendered frame intervals.
const Battle := preload("res://combat/battle.gd")
const Campaign := preload("res://domain/campaign.gd")
const Training := preload("res://practice/training.gd")
const Arena := preload("res://art/arena.gd")

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var campaign = Campaign.new()
	campaign.save_path = ""
	campaign.new_game(2026)
	Training.apply_to(campaign,30,"thunder","standard")
	var battle = Battle.new()
	battle.begin(30,campaign.stats(),2026)
	var rendered := DisplayServer.get_name() != "headless"
	var arena = Arena.new()
	root.add_child(arena)
	arena.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var args := OS.get_cmdline_user_args()
	if "--fortress" in args or "--fortress-art" in args:
		arena.set_visual_slice(true, 22, 0, 65, true, "--fortress-art" in args)
	arena.battle = battle
	var steps := PackedFloat64Array()
	var frames := PackedFloat64Array()
	var previous := Time.get_ticks_usec()
	for i in 360:
		battle.hp = battle.max_hp
		while battle.enemies.size() < 145:
			var slot: int = battle.enemies.size()
			var angle := (i + slot) * 2.4
			battle.spawn("wolf" if slot % 2 else "slime","west",30,battle.bound(Vector2(480,300)+Vector2.from_angle(angle)*250))
		var start := Time.get_ticks_usec()
		battle.step(1.0/60)
		var end := Time.get_ticks_usec()
		if i >= 60: steps.append((end-start)/1000.0)
		if rendered:
			await process_frame
			var now := Time.get_ticks_usec()
			if i >= 60: frames.append((now-previous)/1000.0)
			previous = now
	steps.sort()
	print("Density 145 enemies, 300 measured steps, step CPU ms median %.3f / p95 %.3f / max %.3f" % [steps[150],steps[284],steps[-1]])
	if rendered:
		frames.sort()
		print("Rendered frame ms median %.3f / p95 %.3f / max %.3f, viewport %s GPU %s" % [frames[150],frames[284],frames[-1],root.get_visible_rect().size,RenderingServer.get_video_adapter_name()])
	quit()

