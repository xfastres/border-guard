extends "res://tests/space_graybox_test.gd"

const Fortress := preload("res://art/fortress/fortress_graybox.gd")
const Battle := preload("res://combat/battle.gd")
const OUTPUT := "res://build/evidence/fortress"
const WALK_FRAMES := 270
const ROUTE := {
	10: "ui_left", 43: "ui_up", 83: "ui_right", 148: "ui_down",
	185: "ui_left", 231: "ui_up", 258: "",
}

func _run() -> void:
	game = Main.instantiate()
	root.add_child(game)
	game.set_physics_process(false)
	game.arena.set_process(false)
	game.sound.muted = true
	await process_frame
	_check_layout()
	var r3 := _replay(false)
	var fortress := _replay(true)
	_check(r3 == fortress, "R3 and Stage 2 give identical W5 movement, damage and enemy results")
	var segments: Array = fortress[2]
	_check(segments.size() == ROUTE.size() - 1 and segments.all(func(delta: Vector2) -> bool:
		return delta.length() > 45.0), "each of the six input segments moves the hero")
	print("FORTRESS_REPLAY " + JSON.stringify(fortress.slice(0, 5)))

	var args := OS.get_cmdline_user_args()
	palettes = [_figure_palette(Graybox.HERO), _figure_palette(Graybox.BOSS), _figure_palette(Graybox.ENEMY)]
	if "--capture" in args:
		await _capture_layout()
		await _record_walk(true)
	elif "--record" in args:
		await _record_walk(false)
	elif "--occlude" in args:
		await _cross_boss()
	game.queue_free()
	await process_frame
	if failures == 0:
		print("PASS fortress: R3 projection, stair heights, clear combat plane and deterministic W5 replay.")
	quit(1 if failures else 0)

func _start_fortress(enabled: bool, hud := true) -> void:
	game._start_visual_slice(Graybox.DEFAULT_RATIO, 0, Camera.DEFAULT_FRAMING, enabled)
	game.overlay.visible = hud
	game.arena.reduced_effects = true
	game.arena._process(0.0)

func _start_review(_framing := Camera.DEFAULT_FRAMING, hud := false) -> void:
	_start_fortress(true, hud)

func _check_layout() -> void:
	_start_fortress(false)
	var r3: Graybox = game.arena.space_stage
	_start_fortress(true)
	var stage: Graybox = game.arena.space_stage
	_check(stage is Fortress and game.battle.wave == 5 and game.campaign.practice,
		"the fortress opens as isolated W5 practice")
	_check(stage.camera.angle == r3.camera.angle and stage.camera.framing == r3.camera.framing
		and stage.camera.lens_center == r3.camera.lens_center, "stage camera matches the R3 default")
	for point in [Vector2(37, 46), Vector2(510, 204), Vector2(785, 468), Vector2(-63, -195)]:
		for elevation in [0.0, 50.0, 220.0]:
			_check(stage.camera.point(point, elevation) == r3.camera.point(point, elevation), "same R3 projection")
		_check(stage.actor_height(point, Graybox.DEFAULT_RATIO, false) == r3.actor_height(point, Graybox.DEFAULT_RATIO, false)
			and stage.actor_height(point, 0, true) == r3.actor_height(point, 0, true), "same hero and Boss scale")
	var layout := Fortress.Layout.instantiate() as Node3D
	var count := _check_footprints(layout, Transform3D.IDENTITY)
	_check(count > 80, "the scenery nodes contain editable mesh volumes")
	var approach := layout.get_node("CourtApproach")
	var treads := approach.get_node("Flights").get_children()
	_check(treads.size() == 10, "ten individual stone treads")
	var previous_height := 0.0
	var previous_depth := 0.0
	for tread: MeshInstance3D in treads:
		var top := tread.position.y + tread.scale.y * 0.5
		_check(top > previous_height and tread.position.z < previous_depth, "each tread rises and recedes")
		previous_height = top
		previous_depth = tread.position.z
	var landing: MeshInstance3D = approach.get_node("UpperLanding")
	_check(is_equal_approx(landing.position.y + landing.scale.y * 0.5, previous_height)
		and landing.position.z + landing.scale.z * 0.5 >= previous_depth - 13.0,
		"the top tread meets the upper landing")
	layout.free()
	_start_fortress(false)
	_check(not game.arena.space_stage is Fortress, "the original R3 entry remains playable")

func _check_footprints(node: Node3D, parent: Transform3D) -> int:
	_check(not node is CollisionObject3D, "scenery has no physics bodies")
	var world := parent * node.transform
	var count := 0
	if node is MeshInstance3D:
		count = 1
		var bounds: AABB = world * node.get_aabb()
		var footprint := Rect2(Vector2(bounds.position.x, bounds.position.z), Vector2(bounds.size.x, bounds.size.z))
		_check(not footprint.intersects(Rect2(Vector2.ZERO, Battle.SIZE)),
			"%s is outside the combat plane" % node.name)
	for child: Node3D in node.get_children():
		count += _check_footprints(child, world)
	return count

func _replay(use_fortress: bool) -> Array:
	_start_fortress(use_fortress)
	var start: Vector2 = game.battle.hero_pos
	var last := start
	var distance := 0.0
	var segments: Array[Vector2] = []
	var segment_start := start
	var direction := ""
	for frame in WALK_FRAMES:
		if ROUTE.has(frame):
			if direction != "":
				segments.append(last - segment_start)
			segment_start = last
		direction = _route_input(frame, direction)
		_tick_frame()
		var pos: Vector2 = game.battle.hero_pos
		distance += pos.distance_to(last)
		last = pos
	var battle = game.battle
	var enemies := []
	for enemy: Dictionary in battle.enemies:
		enemies.append([enemy.pos, enemy.hp])
	return [start, distance, segments, battle.hero_pos, battle.elapsed,
		battle.hp, battle.shield, battle.kills, enemies]

func _route_input(frame: int, current: String) -> String:
	if not ROUTE.has(frame):
		return current
	if current != "":
		Input.action_release(current)
	var action: String = ROUTE[frame]
	if action != "":
		Input.action_press(action)
	return action

func _capture_layout() -> void:
	_start_fortress(true, false)
	var camera: Camera = game.arena.space_stage.camera
	var battle = game.battle
	battle.hero_pos = camera.unproject(Camera.STAGE_HERO_FEET)
	battle.spawn("boss1", "east", 1.0, camera.boss_start)
	for foot: Vector2 in SOLDIER_FEET:
		battle.spawn("slime", "east", 1.0, camera.unproject(foot * Camera.VIEW))
	game.arena._process(0.0)
	var image := await _framebuffer()
	if image == null:
		return
	var hero := _measure(image, game.arena._screen_foot(battle.hero_pos), HERO_PIXELS)
	var boss := _measure(image, game.arena._screen_foot(camera.boss_start), BOSS_PIXELS)
	_check(hero.size.y == 200 and boss.size.y == 376, "the R3 comparison keeps the rendered figure heights")
	print("FORTRESS_PIXELS hero=%d boss=%d" % [hero.size.y, boss.size.y])
	_save(image, "BG-Stage2-A-Battlefield")
	_save(image.get_region(Rect2i(95, 38, 998, 329)), "BG-Stage2-B-Architecture")
	_save(image.get_region(Rect2i(468, 0, 1132, 352)), "BG-Stage2-C-Distance")

func _record_walk(save_still: bool) -> void:
	_start_fortress(true)
	var direction := ""
	for frame in WALK_FRAMES:
		direction = _route_input(frame, direction)
		_tick_frame()
		if save_still and frame == 62:
			var image := await _framebuffer()
			if image != null:
				_save(image, "BG-Stage2-D-Player-Movement")
		else:
			await process_frame

func _save(image: Image, label: String) -> void:
	var directory := ProjectSettings.globalize_path(OUTPUT)
	DirAccess.make_dir_recursive_absolute(directory)
	_check(image.save_png(directory.path_join(label + ".png")) == OK, "saved " + label)
