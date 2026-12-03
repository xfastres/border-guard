extends SceneTree

const Main := preload("res://main.tscn")
const Camera := preload("res://art/space_projection.gd")
const Graybox := preload("res://art/space_graybox.gd")
const STEP := 1.0 / 60.0
const SOLDIER_FEET := [
	Vector2(0.522, 0.508), Vector2(0.522, 0.692), Vector2(0.430, 0.668),
	Vector2(0.456, 0.556), Vector2(0.484, 0.611), Vector2(0.602, 0.664),
	Vector2(0.639, 0.530), Vector2(0.673, 0.636), Vector2(0.721, 0.686),
]
const HERO_PIXELS := 0
const BOSS_PIXELS := 1
const SOLDIER_PIXELS := 2
const OCCLUSION_PIXELS := 3

var game
var failures := 0
var palettes: Array[Dictionary] = []

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	game = Main.instantiate()
	root.add_child(game)
	game.set_physics_process(false)
	game.arena.set_process(false)
	game.sound.muted = true
	await process_frame
	_check_space()
	var args := OS.get_cmdline_user_args()
	palettes = [_figure_palette(Graybox.HERO), _figure_palette(Graybox.BOSS), _figure_palette(Graybox.ENEMY)]
	if "--capture" in args:
		await _comparison_stills()
		await _check_rendered_guides()
	elif "--walk" in args:
		await _walk()
	elif "--occlude" in args:
		await _cross_boss()
	elif "--play-layout" in args and _play_layout():
		return
	game.queue_free()
	await process_frame
	if failures == 0:
		print("PASS graybox: 16:9, camera round trip, foot contacts, combat facing, W5 controls and campaign isolation.")
	quit(1 if failures else 0)

func _check_space() -> void:
	var baseline := Camera.new(25, Camera.CURRENT_FRAMING)
	for framing: int in Camera.FRAMING_PITCH:
		game._start_visual_slice(Graybox.DEFAULT_RATIO, 0, framing)
		game.arena._process(0.0)
		var arena = game.arena
		var camera: Camera = arena.space_stage.camera
		var battle = game.battle
		var start: Vector2 = battle.hero_pos
		var frame: Vector2 = Camera.VIEW * arena.field_scale
		_check(is_equal_approx(frame.aspect(), 16.0 / 9.0), "16:9 drawing area")
		_check(game.screen == "battle" and battle.wave == 5 and game.campaign.practice,
			"review uses isolated W5 practice")
		_check(not arena.night_pass.visible and not arena.landscape_display.visible,
			"the graybox displays its own geometry")
		_check(arena.space_stage.guides == ("--space-grid" in OS.get_cmdline_user_args()),
			"the grid starts hidden unless requested")
		_check(baseline.point(start).distance_to(Camera.R2_HERO_FEET) < 0.01,
			"the live W5 spawn retains its original world position")
		_check(is_equal_approx(camera.hero_anchor_scale, baseline.hero_anchor_scale)
			and is_equal_approx(camera.boss_anchor_scale, baseline.boss_anchor_scale),
			"model dimensions remain anchored to R2")
		var far: Vector2 = battle.bound(Vector2(480, 0), 1.2)
		var near: Vector2 = battle.bound(Vector2(480, 600), 1.2)
		_check(camera.size_at(near) > camera.size_at(far) * 1.48, "near soldiers grow under perspective")
		arena.shake_offset = Vector2(7.0, -5.0)
		for y in [far.y, 300.0, near.y]:
			for x in [38.4, 480.0, 921.6]:
				var world := Vector2(x, y)
				var foot: Vector2 = arena._screen_foot(world)
				_check(arena.arena_point(foot).distance_to(world) < 0.02,
					"click and foot round trip in framing %d at %s" % [framing, world])
		var enemy: Dictionary = battle.spawn("slime", "east", 1.0, Vector2(490, 285))
		var radius: float = enemy.radius
		var rim := camera.fan(enemy.pos, radius, 0.0, TAU, 24)
		for i in 24:
			var world: Vector2 = arena.arena_point(arena._origin() + rim[i] * arena.field_scale)
			_check(absf(world.distance_to(enemy.pos) - radius) < 0.02, "footprint uses the real enemy radius")
		battle.hazard("warn", Vector2(450, 300), 3.0, 2.0, 25.0, "boss1", "", Vector2.RIGHT)
		var warning: Dictionary = battle.effects.back()
		for offset in [Vector2(70, 0), Vector2(98, 0), Vector2(0, 40)]:
			var world: Vector2 = arena.arena_point(arena._screen_foot(warning.pos + offset))
			_check(battle.warning_hits(warning, world) == (offset == Vector2(70, 0)),
				"fan hit and miss match the screen in framing %d" % framing)
		arena.shake_offset = Vector2.ZERO
		Input.action_press("ui_up")
		game._physics_process(STEP)
		Input.action_release("ui_up")
		_check(battle.hero_pos.y < start.y and arena._screen_foot(battle.hero_pos).y < arena._screen_foot(start).y,
			"keyboard moves the real battle feet toward the rear")
	game._title()
	game.begin_run(2026)
	_check(game.arena.graybox_ratio == 0 and game.campaign.wave == 1,
		"standard campaign resets the review camera")

func _start_review(framing := Camera.DEFAULT_FRAMING, hud := false) -> void:
	game._start_visual_slice(Graybox.DEFAULT_RATIO, 0, framing)
	game.overlay.visible = hud
	game.arena.reduced_effects = true

func _comparison_stills() -> void:
	await _capture("BG-Stage1-R3-Framing-Current", Camera.CURRENT_FRAMING)
	await _capture("BG-Stage1-R3-Framing-65", 65)
	await _capture("BG-Stage1-R3-Framing-70", 70)
	await _capture("BG-Stage1-R3-Boss-Layout", Camera.DEFAULT_FRAMING, true)

func _capture(label: String, framing: int, hud := false) -> void:
	_start_review(framing, hud)
	var anchor := Camera.new()
	var battle = game.battle
	# Every framing shows the same fight coordinates, independent of the live W5 spawns.
	battle.hero_pos = anchor.unproject(Camera.STAGE_HERO_FEET)
	var boss: Dictionary = battle.spawn("boss1", "east", 1.0, anchor.boss_start)
	var soldiers: Array[Dictionary] = []
	for foot: Vector2 in SOLDIER_FEET:
		soldiers.append(battle.spawn("slime", "east", 1.0, anchor.unproject(foot * Camera.VIEW)))
	game.arena._process(0.0)
	if hud:
		game._update_hud()
	var image := await _framebuffer()
	if image == null:
		return
	var hero_foot: Vector2 = game.arena._screen_foot(battle.hero_pos)
	var boss_foot: Vector2 = game.arena._screen_foot(boss.pos)
	var hero := _measure(image, hero_foot, HERO_PIXELS)
	var major := _measure(image, boss_foot, BOSS_PIXELS)
	var far := _measure(image, game.arena._screen_foot(soldiers[0].pos), SOLDIER_PIXELS)
	var near := _measure(image, game.arena._screen_foot(soldiers[1].pos), SOLDIER_PIXELS)
	var ground_top := _measure_ground_top(image, game.arena.space_stage.camera)
	var ground_share := (Camera.VIEW.y - ground_top) / Camera.VIEW.y * 100.0
	_check(absf(ground_share - framing) <= 0.5, "measured floor share matches the frame preset")
	_check(absf(hero.end.y - hero_foot.y) <= 1.5 and absf(major.end.y - boss_foot.y) <= 1.5,
		"measured body pixels meet the projected ground anchor")
	if framing == Camera.DEFAULT_FRAMING:
		_check(hero.size.y >= 171 and hero.size.y <= 216, "standard player measures 19–24%")
		_check(major.size.y >= 306 and major.size.y <= 387, "standard Boss measures 34–43%")
		_check(hero_foot.distance_to(Camera.STAGE_HERO_FEET) < 1.5 and boss_foot.distance_to(Camera.STAGE_BOSS_FEET) < 1.5,
			"standard formation is at 38% / 75% and 78% / 68%")
	_check(near.size.y > far.size.y + 14 and far.size.y > 55, "same soldier measures taller at the nearer depth")
	for x in [0, 1599]:
		_check(image.get_pixel(x, 650).v >= 0.25 and image.get_pixel(x, 850).v >= 0.25,
			"continuous ground fills both foreground sides")
	print("PIXELS " + JSON.stringify({
		"shot": label, "angle": game.arena.space_stage.camera.angle, "player": hero.size.y, "boss": major.size.y,
		"ground_start_y": ground_top, "ground_share": ground_share,
		"player_feet": [roundi(hero_foot.x), hero.end.y], "boss_feet": [roundi(boss_foot.x), major.end.y],
		"far_soldier": far.size.y, "near_soldier": near.size.y
	}))
	var directory := ProjectSettings.globalize_path("res://build/evidence/space-r3")
	DirAccess.make_dir_recursive_absolute(directory)
	_check(image.save_png(directory.path_join(label + ".png")) == OK, "saved " + label)

func _measure_ground_top(image: Image, camera: Camera) -> int:
	# The center-right scanline crosses the middle wall and a clear strip of courtyard.
	const SAMPLE_X := 928
	var edge_y := roundi(camera.point(Vector2(Camera.LOOK_AT.x, Camera.CENTER_WALL_FOOT_Y)).y)
	var top := edge_y + 22
	for y in range(top, edge_y - 22, -1):
		var pixel := image.get_pixel(SAMPLE_X, y)
		if pixel.r8 < Graybox.FAR_GROUND.r8 - 1 or pixel.r8 > Graybox.NEAR_GROUND.r8 + 1 \
				or pixel.b8 < Graybox.FAR_GROUND.b8 - 1 or pixel.b8 > Graybox.NEAR_GROUND.b8 + 1:
			break
		top = y
	return top

func _check_rendered_guides() -> void:
	_start_review()
	var stage: Graybox = game.arena.space_stage
	stage.guides = false
	game.arena._process(0.0)
	var normal := await _framebuffer()
	stage.guides = true
	game.arena._process(0.0)
	var debug := await _framebuffer()
	if normal == null or debug == null:
		return
	var sample := Vector2i(stage.camera.point(Vector2(480, 200)).round())
	_check(normal.get_pixelv(sample).v + 0.07 < debug.get_pixelv(sample).v,
		"the grid intersection appears only when the guide is enabled")

func _walk() -> void:
	_start_review()
	var battle = game.battle
	var camera: Camera = game.arena.space_stage.camera
	var near := camera.unproject(Camera.STAGE_HERO_FEET)
	battle.hero_pos = Vector2(near.x, 62.0)
	game.arena._process(0.0)
	var image := await _framebuffer()
	if image == null:
		return
	var first := _measure(image, game.arena._screen_foot(battle.hero_pos), HERO_PIXELS)
	var last := Rect2i()
	var stopped := false
	for frame in 142:
		if frame == 14:
			Input.action_press("ui_down")
		_tick_frame()
		if not stopped and battle.hero_pos.y >= near.y:
			stopped = true
			Input.action_release("ui_down")
			image = await _framebuffer()
			if image != null:
				var foot: Vector2 = game.arena._screen_foot(battle.hero_pos)
				last = _measure(image, foot, HERO_PIXELS)
				_check(absf(last.end.y - foot.y) <= 1.5, "walking pixel measurement ends at the drawn foot")
		else:
			await process_frame
	Input.action_release("ui_down")
	_check(stopped and first.size.y > 120 and last.size.y >= 180 and last.size.y > 1.35 * first.size.y,
		"continuous input takes the measured hero from the rear to the near anchor")
	print("WALK_PIXELS " + JSON.stringify({"far": first.size.y, "near": last.size.y, "near_foot_y": last.end.y}))

func _cross_boss() -> void:
	_start_review()
	var battle = game.battle
	var stage: Graybox = game.arena.space_stage
	var boss := _live_w5_boss()
	if boss.is_empty():
		return
	# Position the two combatants once, before applying ordinary movement input.
	boss.pos = stage.camera.boss_start
	battle.hero_pos = battle.bound(Vector2(boss.pos) + Vector2(-153.0, -73.0), 1.2)
	var behind := 0
	var marked := 0
	var in_front := 0
	var rendered_front := false
	for frame in 148:
		_cross_input(frame)
		_tick_frame()
		await process_frame
		await RenderingServer.frame_post_draw
		var hero: Vector2 = battle.hero_pos
		var foot: Vector2 = game.arena._screen_foot(hero)
		var core := stage.hero_core(hero, Graybox.DEFAULT_RATIO)
		if boss.hp <= 0.0 or not stage.occludes(core, boss.pos, true):
			continue
		if boss.pos.y > hero.y:
			behind += 1
			var pixels := root.get_texture().get_image()
			if game.arena.graybox_hero_occluded and _measure(pixels, foot, OCCLUSION_PIXELS).size.y > 12:
				marked += 1
		else:
			in_front += 1
			if not rendered_front:
				var pixels := root.get_texture().get_image()
				rendered_front = _measure(pixels, foot, HERO_PIXELS).size.y >= 150
	for action in ["ui_right", "ui_down", "ui_left"]:
		Input.action_release(action)
	_check(behind >= 5 and marked == behind, "each tested Boss-behind overlap frame renders the player cue")
	_check(in_front >= 5 and rendered_front, "a real crossing renders the player in front of the Boss")
	print("OCCLUSION_FRAMES " + JSON.stringify({"behind": behind, "with_visible_cue": marked, "in_front": in_front}))

func _live_w5_boss() -> Dictionary:
	var battle = game.battle
	var boss: Dictionary = {}
	# Advance W5 until its ordinary spawn plan supplies a single live Boss.
	for _tick in 360:
		game._physics_process(STEP)
		for enemy: Dictionary in battle.enemies:
			if enemy.boss and enemy.hp > 0.0:
				boss = enemy
				break
		if not boss.is_empty():
			break
	_check(not boss.is_empty(), "W5 spawned its live Boss")
	return boss

func _play_layout() -> bool:
	_start_review(Camera.DEFAULT_FRAMING, true)
	var boss := _live_w5_boss()
	if boss.is_empty() or failures > 0:
		return false
	var camera: Camera = game.arena.space_stage.camera
	game.battle.hero_pos = camera.unproject(Camera.STAGE_HERO_FEET)
	boss.pos = camera.boss_start
	var index := 0
	for enemy: Dictionary in game.battle.enemies:
		if enemy.boss or index == SOLDIER_FEET.size():
			continue
		enemy.pos = camera.unproject(SOLDIER_FEET[index] * Camera.VIEW)
		index += 1
	game.sound.muted = false
	game.arena.reduced_effects = false
	game.arena.set_process(true)
	game.set_physics_process(true)
	print("PLAY_LAYOUT: W5 Boss and %d nearby enemies positioned. Live controls enabled." % index)
	return true

func _cross_input(frame: int) -> void:
	match frame:
		14: Input.action_press("ui_right")
		42:
			Input.action_release("ui_right")
			Input.action_press("ui_down")
		72:
			Input.action_release("ui_down")
			Input.action_press("ui_left")
		124: Input.action_release("ui_left")

func _tick_frame() -> void:
	for _tick in 2:
		game._physics_process(STEP)
	game.arena._process(STEP * 2.0)

func _framebuffer() -> Image:
	await process_frame
	await RenderingServer.frame_post_draw
	var image := root.get_texture().get_image()
	if image == null or image.get_size() != Vector2i(Camera.VIEW):
		_check(false, "expected a 1600 × 900 engine framebuffer")
		return null
	return image

func _measure(image: Image, foot: Vector2, kind: int) -> Rect2i:
	# Segment actual rendered figure colors in a generous window around the feet.
	# Screen heights are the top-most head pixel to the bottom-most foot pixel.
	var half_width := 165 if kind == BOSS_PIXELS else (23 if kind == SOLDIER_PIXELS else 115)
	var search_height := 420 if kind == BOSS_PIXELS else (130 if kind == SOLDIER_PIXELS else 270)
	var center := Vector2i(foot.round())
	var window := Rect2i(center - Vector2i(half_width, search_height),
		Vector2i(half_width * 2, search_height + 6)).intersection(Rect2i(Vector2i.ZERO, image.get_size()))
	var min_xy := window.end
	var max_xy := window.position - Vector2i.ONE
	for y in range(window.position.y, window.end.y):
		for x in range(window.position.x, window.end.x):
			var color := image.get_pixel(x, y)
			if _is_figure_pixel(color, kind):
				min_xy = min_xy.min(Vector2i(x, y))
				max_xy = max_xy.max(Vector2i(x, y))
	if max_xy.x < min_xy.x:
		return Rect2i()
	return Rect2i(min_xy, max_xy - min_xy + Vector2i.ONE)

func _is_figure_pixel(c: Color, kind: int) -> bool:
	if kind == OCCLUSION_PIXELS:
		return absf(c.r - Graybox.OCCLUDED_EDGE.r) < 0.012 and absf(c.g - Graybox.OCCLUDED_EDGE.g) < 0.012 \
			and absf(c.b - Graybox.OCCLUDED_EDGE.b) < 0.012
	return palettes[kind].has((c.r8 << 16) | (c.g8 << 8) | c.b8)

func _figure_palette(tint: Color) -> Dictionary:
	var colors := {}
	for i in Graybox.PARTS.size():
		var base := Graybox.part_color(tint, i)
		for shade: Color in [base, base.darkened(Graybox.SIDE_SHADE), base.lightened(Graybox.TOP_LIGHT)]:
			for r in range(maxi(0, shade.r8 - 1), mini(255, shade.r8 + 1) + 1):
				for g in range(maxi(0, shade.g8 - 1), mini(255, shade.g8 + 1) + 1):
					for b in range(maxi(0, shade.b8 - 1), mini(255, shade.b8 + 1) + 1):
						colors[(r << 16) | (g << 8) | b] = true
	return colors

func _check(condition: bool, message: String) -> void:
	if not condition:
		printerr("FAIL: ", message)
		failures += 1
