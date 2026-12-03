extends Control

const Scenery = preload("res://art/scenery.gd")
const FoeAtlas := preload("res://art/foe_atlas.gd")
const ArtAssets := preload("res://art/art_assets.gd")
const BossArt := preload("res://art/boss_art.gd")
const PassArt := preload("res://art/visual_slice_art.gd")
const PassCamera := preload("res://art/pass_projection.gd")
const SpaceCamera := preload("res://art/space_projection.gd")
const SpaceGraybox := preload("res://art/space_graybox.gd")
const FortressGraybox := preload("res://art/fortress/fortress_graybox.gd")
const FortressArt := preload("res://art/fortress/fortress_art.gd")
const NightPass := preload("res://art/night_pass.tscn")
const MANAGED_PROJECTION := "res://managed/FortressProjection.cs"

var art := ArtAssets.new()
var pass_art := PassArt.new()
var night_pass = NightPass.instantiate()
var visual_slice := false
var graybox_ratio := 0
var painted_fortress := false
var _managed_projection: Node
var space_stage: SpaceGraybox
var graybox_hero_occluded := false
var pass_projection = PassCamera
var foe_texture: ViewportTexture
var glow_texture: ImageTexture

const REFERENCE := Vector2(960, 600)
const JADE := Color("#89e4c5")
const GOLD := Color("#f2cf7e")
const RUBY := Color("#ff666b")
const INK := Color("#10232a")
const BRAZIERS := [
	Vector2(63.2, 60.2),
	Vector2(896.0, 61.5),
	Vector2(72.7, 519.1),
	Vector2(885.9, 519.6),
]

var battle: RefCounted
var scenery := Scenery.new()
var landscape := SubViewport.new()
var landscape_display := TextureRect.new()
var clock := 0.0
var field_scale := 1.0
var field_origin := Vector2.ZERO
var shake_offset := Vector2.ZERO
var shake_mag := 0.0
var boss_mood := 0.0
var boss_flash := 0.0
var previous_battle: RefCounted
var previous_hp := {}
var previous_enemies := {}
var feedback: Array[Dictionary] = []
var particles: Array[Dictionary] = []
var afterimages: Array[Dictionary] = []
var trails := PackedVector2Array()
var trail_delay := 0.0
var ember_timer := 0.0
var last_hero := Vector2.ZERO
var last_dash_cd := 0.0
var last_ult_cd := 0.0
var travel := 0.0
var art_travel_origin := 0.0
var still_time := 0.0
var is_boss := false
var reduced_effects := false
var _vis_rng := RandomNumberGenerator.new()

func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	clip_contents = true
	_vis_rng.seed = 42060
	art.load_manifest()
	_build_glow_texture()
	var atlas_view := SubViewport.new()
	atlas_view.disable_3d = true
	atlas_view.transparent_bg = true
	atlas_view.size = Vector2i(FoeAtlas.KINDS.size(), 1) * FoeAtlas.ZOOM * FoeAtlas.CELL
	atlas_view.render_target_update_mode = SubViewport.UPDATE_ONCE
	add_child(atlas_view)
	atlas_view.add_child(FoeAtlas.new())
	foe_texture = atlas_view.get_texture()
	landscape.disable_3d = true
	landscape.size = Vector2i(1440, 900)
	landscape.render_target_update_mode = SubViewport.UPDATE_ONCE
	add_child(landscape)
	landscape.add_child(scenery)
	scenery.scale = Vector2(1.5, 1.5)
	landscape_display.texture = landscape.get_texture()
	landscape_display.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	landscape_display.mouse_filter = Control.MOUSE_FILTER_IGNORE
	landscape_display.show_behind_parent = true
	add_child(landscape_display)
	night_pass.glow = glow_texture
	night_pass.hide()
	add_child(night_pass)
	resized.connect(_layout)
	_layout()

func _build_glow_texture() -> void:
	var dim := 64
	var img := Image.create(dim, dim, false, Image.FORMAT_RGBA8)
	var half := (dim - 1) * 0.5
	for y in dim:
		for x in dim:
			var d := Vector2(x - half, y - half).length() / half
			var a := pow(clampf(1.0 - d, 0.0, 1.0), 2.15)
			img.set_pixel(x, y, Color(1.0, 1.0, 1.0, a))
	glow_texture = ImageTexture.create_from_image(img)

func set_visual_slice(enabled: bool, review_ratio := 0, pitch := 0,
		framing := SpaceCamera.DEFAULT_FRAMING, fortress := false, painted := false) -> void:
	visual_slice = enabled
	graybox_ratio = review_ratio if enabled and review_ratio in SpaceGraybox.RATIOS else 0
	painted_fortress = graybox_ratio > 0 and fortress and painted
	texture_repeat = TEXTURE_REPEAT_ENABLED if painted_fortress else TEXTURE_REPEAT_PARENT_NODE
	space_stage = null
	if is_instance_valid(_managed_projection):
		_managed_projection.queue_free()
		_managed_projection = null
	if graybox_ratio > 0:
		var guides := "--space-grid" in OS.get_cmdline_user_args()
		if painted_fortress:
			space_stage = FortressArt.new(guides)
		else:
			space_stage = FortressGraybox.new(guides) if fortress else SpaceGraybox.new(pitch, guides, framing)
	pass_projection = space_stage.camera if space_stage != null else PassCamera
	if painted_fortress and "--managed-projection" in OS.get_cmdline_user_args():
		_connect_managed_projection()
	graybox_hero_occluded = false
	night_pass.hide()
	landscape_display.show()
	texture_filter = TEXTURE_FILTER_LINEAR_WITH_MIPMAPS if enabled else TEXTURE_FILTER_PARENT_NODE
	pass_art.reset()
	_layout()
	queue_redraw()

func _connect_managed_projection() -> void:
	if not ClassDB.class_exists("CSharpScript"):
		push_error("The managed projection requires the Godot .NET editor.")
		return
	var script: Script = load(MANAGED_PROJECTION)
	if script == null or not script.can_instantiate():
		push_error("Build BorderGuard.csproj to enable the managed projection.")
		return
	_managed_projection = Node.new()
	_managed_projection.set_script(script)
	add_child(_managed_projection)
	var camera := space_stage.camera
	_managed_projection.call("Configure", camera.lens_center, camera.pitch_sin, camera.pitch_cos)
	camera.managed_projection = _managed_projection

func _layout() -> void:
	if size.x <= 0 or size.y <= 0:
		return
	# Cover the entire viewport with the far mountain backdrop (zero black bars at 16:9 / 21:9).
	var cover_scale := maxf(size.x / REFERENCE.x, size.y / REFERENCE.y)
	landscape_display.size = REFERENCE * cover_scale
	landscape_display.position = (size - landscape_display.size) * 0.5
	# Maximize playable stone courtyard footprint while leaving compact HUD breathing room.
	var sky_scale := minf(size.x / REFERENCE.x, size.y / REFERENCE.y)
	field_scale = minf((size.x - 16.0) / REFERENCE.x, (size.y - 60.0 * sky_scale) / REFERENCE.y)
	field_origin = (size - REFERENCE * field_scale) * 0.5
	if graybox_ratio > 0:
		field_scale = minf(size.x / SpaceCamera.VIEW.x, size.y / SpaceCamera.VIEW.y)
		field_origin = (size - SpaceCamera.VIEW * field_scale) * 0.5
	elif visual_slice:
		field_scale = minf(size.x / PassCamera.VIEW.x, size.y / PassCamera.VIEW.y)
		field_origin = size * 0.5 - PassCamera.CENTER * field_scale

func arena_point(local_point: Vector2) -> Vector2:
	if visual_slice:
		var world: Vector2 = pass_projection.unproject((local_point - _origin()) / maxf(0.001, field_scale))
		return world.clamp(Vector2.ZERO, REFERENCE)
	return ((local_point - field_origin) / maxf(0.001, field_scale)).clamp(Vector2.ZERO, REFERENCE)

func _stage_point(world: Vector2) -> Vector2:
	return pass_projection.point(world) if visual_slice else world

func _screen_foot(world: Vector2) -> Vector2:
	return _origin() + _stage_point(world) * field_scale

func _body_scale(world: Vector2) -> float:
	return field_scale * pass_projection.size_at(world) if visual_slice else field_scale

func trigger_boss_entrance() -> void:
	if reduced_effects:
		return
	shake_mag = maxf(shake_mag, 11.0)
	boss_flash = 1.0
	for _i in 26:
		var ang := _vis_rng.randf() * TAU
		var spd := _vis_rng.randf_range(50.0, 190.0)
		_spawn_particle(REFERENCE * 0.5 + Vector2.from_angle(ang) * _vis_rng.randf_range(40.0, 260.0),
			Vector2.from_angle(ang) * spd, Color("#ff684d"), _vis_rng.randf_range(3.0, 6.5), _vis_rng.randf_range(0.45, 0.95))

func _process(delta: float) -> void:
	clock += delta
	if previous_battle != battle:
		previous_battle = battle
		pass_art.reset()
		previous_hp.clear()
		previous_enemies.clear()
		feedback.clear()
		particles.clear()
		afterimages.clear()
		trails.clear()
		shake_mag = 0.0
		boss_flash = 0.0
		art_travel_origin = travel
		if battle:
			last_hero = battle.hero_pos
			last_dash_cd = float(battle.dash_cd)
			last_ult_cd = float(battle.ult_cd)
			if visual_slice:
				still_time = 0.16
		scenery.in_battle = battle != null
		scenery.queue_redraw()
		landscape.render_target_update_mode = SubViewport.UPDATE_ONCE
	if battle:
		var far := art.still("env_far")
		var has_floor := art.still("env_floor") != null
		if scenery.far_texture != far or scenery.has_floor != has_floor:
			scenery.far_texture = far
			scenery.has_floor = has_floor
			scenery.queue_redraw()
			landscape.render_target_update_mode = SubViewport.UPDATE_ONCE
		var next_boss := false
		for enemy: Dictionary in battle.enemies:
			next_boss = next_boss or _major(enemy)
		if is_boss != next_boss:
			is_boss = next_boss
			scenery.late_wave = is_boss
			scenery.queue_redraw()
			landscape.render_target_update_mode = SubViewport.UPDATE_ONCE
		boss_mood = move_toward(boss_mood, 1.0 if is_boss else 0.0, delta * 1.4)
		boss_flash = maxf(0.0, boss_flash - delta * 1.6)
		landscape_display.modulate = Color.WHITE.lerp(Color(0.86, 0.62, 0.68, 1.0), boss_mood * 0.65)
		if visual_slice:
			pass_art.observe(self, delta)
		_update_feedback(delta)
	else:
		boss_mood = move_toward(boss_mood, 0.0, delta * 2.5)
		boss_flash = 0.0
		shake_mag = 0.0
		shake_offset = Vector2.ZERO
		landscape_display.modulate = Color.WHITE
		if is_boss:
			is_boss = false
			scenery.late_wave = false
			scenery.queue_redraw()
			landscape.render_target_update_mode = SubViewport.UPDATE_ONCE
	var show_pass := visual_slice and battle != null
	night_pass.visible = show_pass and graybox_ratio == 0
	landscape_display.visible = not show_pass
	if night_pass.visible and size.x > 0.0 and size.y > 0.0:
		var subjects := PackedVector2Array([PassCamera.point(battle.hero_pos)])
		for enemy: Dictionary in battle.enemies:
			if _major(enemy):
				subjects.append(PassCamera.point(enemy.pos))
		night_pass.present(size, _origin(), field_scale, subjects, clock, delta, reduced_effects)
	queue_redraw()

func _major(enemy: Dictionary) -> bool:
	return bool(enemy.get("boss", false)) or str(enemy.get("kind", "")).begins_with("boss")

func _spawn_particle(pos: Vector2, vel: Vector2, col: Color, sz: float, life: float) -> void:
	if reduced_effects or particles.size() >= 180:
		return
	particles.append({"pos": pos, "vel": vel, "color": col, "size": sz, "life": life, "max_life": life})

func _update_feedback(delta: float) -> void:
	var current: Vector2 = battle.hero_pos
	var moved := current.distance_to(last_hero)
	still_time = 0.0 if moved > 0.15 else still_time + delta
	travel += minf(moved, 30.0)
	trail_delay += delta
	if trail_delay > 0.032:
		trail_delay = 0.0
		trails.append(current)
		if trails.size() > 9:
			trails.remove_at(0)
	# Detect Dash / Overdrive activation for cinematic juice
	var cur_dash := float(battle.dash_cd)
	if cur_dash > last_dash_cd + 0.2 and not reduced_effects:
		var side := -1.0 if battle.facing.x < -0.12 else 1.0
		afterimages.append({"pos": last_hero, "side": side, "life": 0.28, "max_life": 0.28})
		for _i in 8:
			var ang := _vis_rng.randf() * TAU
			_spawn_particle(current, Vector2.from_angle(ang) * _vis_rng.randf_range(30.0, 95.0), JADE, _vis_rng.randf_range(2.2, 4.2), 0.35)
	last_dash_cd = cur_dash
	var cur_ult := float(battle.ult_cd)
	if cur_ult > last_ult_cd + 0.5 and not reduced_effects:
		shake_mag = maxf(shake_mag, 7.5)
		for _i in 18:
			var ang := _vis_rng.randf() * TAU
			_spawn_particle(current, Vector2.from_angle(ang) * _vis_rng.randf_range(60.0, 175.0), GOLD, _vis_rng.randf_range(2.8, 5.2), 0.52)
	last_ult_cd = cur_ult
	if moved > 9.0 and not reduced_effects and afterimages.size() < 6:
		var side := -1.0 if battle.facing.x < -0.12 else 1.0
		afterimages.append({"pos": last_hero, "side": side, "life": 0.22, "max_life": 0.22})
	last_hero = current

	# Ambient rising fire sparks from the 4 corner braziers
	ember_timer -= delta
	if ember_timer <= 0.0 and not reduced_effects and graybox_ratio == 0:
		ember_timer = 0.09 if boss_mood > 0.3 else 0.16
		var b_pos: Vector2 = BRAZIERS[_vis_rng.randi() % BRAZIERS.size()]
		if visual_slice:
			b_pos = PassCamera.unproject(night_pass.lamp(_vis_rng.randi() % 3))
		var ember_col := Color("#ff6b42").lerp(Color("#ff3a66"), boss_mood * 0.5)
		_spawn_particle(b_pos + Vector2(_vis_rng.randf_range(-8, 8), _vis_rng.randf_range(-6, 4)),
			Vector2(_vis_rng.randf_range(-12, 12), _vis_rng.randf_range(-34, -14)),
			ember_col, _vis_rng.randf_range(1.6, 3.2), _vis_rng.randf_range(0.65, 1.25))

	# Damage popups, hit sparks, and death bursts
	var alive := {}
	var next_enemies := {}
	for enemy: Dictionary in battle.enemies:
		var id: int = enemy.get("id", 0)
		var hp: float = enemy.hp
		alive[id] = hp
		next_enemies[id] = {"pos": enemy.pos, "kind": str(enemy.kind), "boss": _major(enemy), "elite": bool(enemy.get("elite", false))}
		if previous_hp.has(id) and hp < float(previous_hp[id]) - 0.5:
			var dmg := float(previous_hp[id]) - hp
			if visual_slice and _major(enemy) and dmg >= 26.0:
				pass_art.mark_heavy_hit(self)
			if feedback.size() < 22:
				var is_big_hit := dmg > 45.0
				_pop(enemy.pos, str(roundi(dmg)), Color("#fff0a8") if is_big_hit else GOLD, id, is_big_hit)
			if not reduced_effects:
				var rim := _enemy_rim(str(enemy.kind), _major(enemy), bool(enemy.get("elite", false)))
				for _k in (3 if _major(enemy) else 2):
					var ang := _vis_rng.randf() * TAU
					_spawn_particle(enemy.pos + Vector2(0, -10), Vector2.from_angle(ang) * _vis_rng.randf_range(35, 110), rim.lightened(0.35), _vis_rng.randf_range(1.8, 3.6), 0.28)
	for prev_id in previous_enemies:
		if not next_enemies.has(prev_id) and not reduced_effects:
			var info: Dictionary = previous_enemies[prev_id]
			if visual_slice:
				pass_art.remember_death(info, current.x < info.pos.x)
			var rim := _enemy_rim(info.kind, info.boss, info.elite)
			var burst := 24 if info.boss else (12 if info.elite else 5)
			if info.boss:
				shake_mag = maxf(shake_mag, 12.0)
			elif info.elite:
				shake_mag = maxf(shake_mag, 4.5)
			for _k in burst:
				var ang := _vis_rng.randf() * TAU
				var spd := _vis_rng.randf_range(40.0, 175.0 if info.boss else 105.0)
				_spawn_particle(info.pos + Vector2(0, -8), Vector2.from_angle(ang) * spd, rim.lightened(0.25), _vis_rng.randf_range(2.2, 5.2 if info.boss else 3.6), _vis_rng.randf_range(0.30, 0.72 if info.boss else 0.45))

	if previous_hp.has(-1) and battle.hp < float(previous_hp[-1]) - 0.5:
		_pop(current, "−" + str(roundi(float(previous_hp[-1]) - battle.hp)), RUBY, 0, true)
		if not reduced_effects:
			shake_mag = maxf(shake_mag, 5.5)
	alive[-1] = battle.hp
	previous_hp = alive
	previous_enemies = next_enemies

	# Decay shake, popups, particles, afterimages
	if shake_mag > 0.05:
		shake_mag = maxf(0.0, shake_mag - delta * 26.0)
		shake_offset = Vector2(_vis_rng.randf_range(-1, 1), _vis_rng.randf_range(-1, 1)) * shake_mag
	else:
		shake_mag = 0.0
		shake_offset = Vector2.ZERO

	for i in range(feedback.size() - 1, -1, -1):
		feedback[i].life -= delta
		if feedback[i].life <= 0.0:
			feedback.remove_at(i)
	for i in range(particles.size() - 1, -1, -1):
		var pt: Dictionary = particles[i]
		pt.life -= delta
		if pt.life <= 0.0:
			particles.remove_at(i)
		else:
			pt.pos += pt.vel * delta
			pt.vel *= maxf(0.0, 1.0 - delta * 3.2)
	for i in range(afterimages.size() - 1, -1, -1):
		afterimages[i].life -= delta
		if afterimages[i].life <= 0.0:
			afterimages.remove_at(i)

func _pop(p: Vector2, value: String, col: Color, id: int, big := false) -> void:
	feedback.append({"pos": p + Vector2((id % 3 - 1) * 7, -26), "label": value, "color": col, "life": 0.68, "big": big})

func _draw_glow(p: Vector2, radius: float, col: Color) -> void:
	if glow_texture == null or radius <= 0.5 or col.a <= 0.005:
		return
	draw_texture_rect(glow_texture, Rect2(p.x - radius, p.y - radius, radius * 2.0, radius * 2.0), false, col)

func _origin() -> Vector2:
	return field_origin + shake_offset

func _world_transform() -> void:
	draw_set_transform(_origin(), 0.0, Vector2.ONE * field_scale)

func _draw_graybox_matte() -> void:
	draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)
	var pad := field_origin
	var matte := Color("#21262b")
	if pad.x > 0.0:
		draw_rect(Rect2(0, 0, pad.x, size.y), matte)
		draw_rect(Rect2(size.x - pad.x, 0, pad.x, size.y), matte)
	if pad.y > 0.0:
		draw_rect(Rect2(0, 0, size.x, pad.y), matte)
		draw_rect(Rect2(0, size.y - pad.y, size.x, pad.y), matte)

func _draw() -> void:
	if size.x <= 0 or size.y <= 0:
		return
	if not battle:
		var stage_scale := landscape_display.size.x / REFERENCE.x
		var p: Vector2 = landscape_display.position + Vector2(664, 397) * stage_scale
		var s := stage_scale * 1.9
		var frame := _hero_frame(1.0)
		if not frame.is_empty():
			_contact_shadow(p, s, 19)
		_hero(p, s, 1.0, 0.0, false, frame)
		draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)
		return

	var graybox := graybox_ratio > 0
	_world_transform()
	if graybox:
		space_stage.draw_stage(self)
	elif not visual_slice:
		var floor_texture := art.still("env_floor")
		if floor_texture != null:
			_draw_courtyard_depth()
			draw_texture_rect(floor_texture, Rect2(Vector2.ZERO, REFERENCE), false)
			_draw_courtyard_atmosphere()

	var p: Vector2 = battle.hero_pos
	# 1. Friendly ground fields (deduplicated)
	var drawn_fields: Array[Dictionary] = []
	for fx: Dictionary in battle.effects:
		if fx.kind != "pool" or not fx.get("friendly", false):
			continue
		var overlap := false
		for prior in drawn_fields:
			if prior.source == fx.source and absf(prior.radius - fx.radius) < 8.0 and prior.pos.distance_squared_to(fx.pos) < pow(fx.radius * 0.32, 2):
				overlap = true
				break
		if not overlap:
			drawn_fields.append(fx)
			_effect(fx)
	# 2. Other ground effects (warnings, waves, safe zones, enemy pools, pickups)
	for fx: Dictionary in battle.effects:
		if str(fx.kind) in ["warn", "wave", "safe", "pool", "shrine", "gem", "orb", "chest", "ring"]:
			if fx.kind == "pool" and fx.get("friendly", false):
				continue
			_effect(fx)

	# 3. Hero dash ribbon & ghost trails
	if trails.size() > 1 and not reduced_effects:
		for i in range(1, trails.size()):
			if trails[i].distance_to(trails[i - 1]) < 95.0:
				var alpha := 0.04 + float(i) * 0.028
				var tint := PassArt.SWORD_BLUE if visual_slice else JADE
				draw_line(_stage_point(trails[i - 1]), _stage_point(trails[i]),
					Color(tint, alpha), 1.6 + float(i) * 1.0, true)

	var facing: Vector2 = battle.facing
	if visual_slice and pass_art.swing_left > 0.0 and pass_art.dash_left <= 0.0:
		facing = pass_art.sword_direction
	var side := -1.0 if facing.x < -0.12 else 1.0
	var hero_frame := {} if graybox and not painted_fortress else _hero_frame(side)

	# 4. Collect sprite-backed enemies and draw windup telegraphs + Boss ground auras
	var enemy_frames := {}
	var art_enemies: Array[Dictionary] = []
	for enemy: Dictionary in battle.enemies:
		var frame := {} if graybox and not painted_fortress else _enemy_frame(enemy)
		if graybox or not frame.is_empty():
			enemy_frames[enemy.id] = frame
			art_enemies.append(enemy)
			_enemy_windup(enemy)
		if _major(enemy) and not visual_slice:
			var rim := _enemy_rim(str(enemy.kind), true, false)
			var is_w := str(enemy.get("mode", "")) == "windup"
			BossArt.draw_ground_aura(self, _origin() + enemy.pos * field_scale, field_scale, _visual_radius(enemy), rim, clock, is_w, glow_texture)

	# 5. Unified contact shadows BEFORE bodies
	if graybox and not painted_fortress:
		_world_transform()
		for enemy in art_enemies:
			space_stage.draw_contact(self, enemy.pos, enemy.radius, SpaceGraybox.BOSS if _major(enemy) else SpaceGraybox.ENEMY)
		space_stage.draw_contact(self, p, SpaceGraybox.HERO_CONTACT, SpaceGraybox.HERO)
	elif painted_fortress:
		var fortress := space_stage as FortressArt
		for enemy in art_enemies:
			fortress.draw_actor_shadow(self, enemy.pos, _visual_radius(enemy), _major(enemy), glow_texture)
		fortress.draw_actor_shadow(self, p, 23.0, false, glow_texture)
	else:
		for enemy in art_enemies:
			var shadow_r := _visual_radius(enemy) * (2.1 if _major(enemy) else 1.25)
			_contact_shadow(_screen_foot(enemy.pos), _body_scale(enemy.pos), shadow_r)
		if not hero_frame.is_empty():
			_contact_shadow(_screen_foot(p), _body_scale(p), 18.0)

	# 6. Dash afterimages
	if not reduced_effects and not hero_frame.is_empty():
		for img in afterimages:
			var a: float = clampf(img.life / img.max_life, 0.0, 1.0) * 0.42
			var f := PassArt.frame("dash", img.side < 0) if visual_slice else _hero_frame(img.side)
			if not f.is_empty():
				var tint := PassArt.SWORD_BLUE if visual_slice else JADE
				_draw_tinted_frame(f, _screen_foot(img.pos), _body_scale(img.pos), Vector2.ONE, 0.0, Color(tint, a))

	if visual_slice and not graybox:
		pass_art.draw_fallen(self)

	# 7. Y-sorted entity drawing (hero + enemies sorted by ground Y for natural 2.5D occlusion)
	var draw_list: Array[Dictionary] = []
	for enemy: Dictionary in battle.enemies:
		draw_list.append({"y": float(enemy.pos.y), "key": int(enemy.get("id", 0)), "is_hero": false, "enemy": enemy})
	draw_list.append({"y": float(p.y), "key": 2147483647, "is_hero": true})
	draw_list.sort_custom(func(a: Dictionary, b: Dictionary) -> bool:
		if a.y == b.y:
			return a.key < b.key
		return a.y < b.y)

	var pace := sin(travel * 0.12) if still_time < 0.16 else 0.0
	var hero_core := space_stage.hero_core(p, graybox_ratio) if graybox else Rect2()
	graybox_hero_occluded = false
	for item in draw_list:
		if graybox:
			var world: Vector2 = p if item.is_hero else item.enemy.pos
			var major: bool = not item.is_hero and _major(item.enemy)
			var ratio := graybox_ratio if item.is_hero else 0
			if painted_fortress:
				_draw_fortress_actor(world, ratio, major, hero_frame if item.is_hero else enemy_frames[item.enemy.id],
					item.enemy if not item.is_hero else {}, pace)
			else:
				space_stage.draw_actor(self, world, ratio, major)
			if not graybox_hero_occluded and world.y > p.y:
				graybox_hero_occluded = space_stage.occludes(hero_core, world, major)
		elif item.is_hero:
			_hero(_screen_foot(p), _body_scale(p), side, pace, battle.shield > 0, hero_frame)
		else:
			var e: Dictionary = item.enemy
			_enemy(e, enemy_frames.get(e.id, {}))

	# 8. Air VFX (thunder, energy beams, projectiles) + Particles
	_world_transform()
	if visual_slice:
		pass_art.draw_swing(self, p)
	if hero_frame.is_empty() and not graybox:
		_bar(p + Vector2(0, 21), 38, battle.hp / maxf(1.0, battle.max_hp), JADE)
	for fx: Dictionary in battle.effects:
		if str(fx.kind) not in ["warn", "wave", "safe", "pool", "shrine", "gem", "orb", "chest", "ring"]:
			_effect(fx)
	if not reduced_effects:
		for pt in particles:
			var ratio: float = clampf(pt.life / pt.max_life, 0.0, 1.0)
			var col: Color = pt.color
			var sz: float = pt.size * (0.45 + 0.55 * ratio)
			var spark := _stage_point(pt.pos)
			_draw_glow(spark, sz * 2.6, Color(col.r, col.g, col.b, ratio * 0.48))
			draw_circle(spark, sz * 0.72, Color(col.lightened(0.45), ratio * 0.95), true, -1, true)

	# 9. Status overlays (HP bars, shields, freeze/burn) cleanly on top
	for enemy in art_enemies:
		_enemy_art_status(enemy)
	if graybox or not hero_frame.is_empty():
		if battle.shield > 0:
			draw_set_transform(_screen_foot(p), 0.0, Vector2(side, 1.0) * _body_scale(p))
			_hero_shield()
		_world_transform()
		_bar(_stage_point(p) + Vector2(0, 17.0 if visual_slice else 20.0), 40, battle.hp / maxf(1.0, battle.max_hp), JADE)
	elif not art_enemies.is_empty():
		_world_transform()

	# 10. Floating damage numbers
	for f in feedback:
		var t: float = 1.0 - f.life / 0.68
		var loc: Vector2 = _stage_point(f.pos) + Vector2(0, -t * 28.0)
		var col: Color = f.color
		col.a = minf(1.0, f.life * 4.5)
		var font_sz := 17 if f.get("big", false) else 14
		var label: String = f.label
		draw_string_outline(ThemeDB.fallback_font, loc + Vector2(-24, 0), label, HORIZONTAL_ALIGNMENT_CENTER, 48, font_sz, 3, Color(0.03, 0.06, 0.09, col.a))
		draw_string(ThemeDB.fallback_font, loc + Vector2(-24, 0), label, HORIZONTAL_ALIGNMENT_CENTER, 48, font_sz, col)

	if graybox:
		_world_transform()
		if graybox_hero_occluded:
			space_stage.draw_occluded_hero(self, p, graybox_ratio)
		_draw_graybox_matte()
	else:
		# Screen-space atmospheric vignette & Boss dramatic rim glow.
		draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)
		_draw_screen_vignette()

func _draw_courtyard_depth() -> void:
	# Drop shadow and carved 2.5D cliff plinth beneath the ancient stone platform
	draw_rect(Rect2(-14, -8, REFERENCE.x + 28, REFERENCE.y + 38), Color(0.01, 0.03, 0.05, 0.68))
	draw_rect(Rect2(-8, -4, REFERENCE.x + 16, REFERENCE.y + 24), Color(0.02, 0.05, 0.07, 0.85))
	# Chiseled southern cliff masonry thickness
	var wall := PackedVector2Array([
		Vector2(0, REFERENCE.y),
		Vector2(REFERENCE.x, REFERENCE.y),
		Vector2(REFERENCE.x - 10, REFERENCE.y + 18),
		Vector2(10, REFERENCE.y + 18),
	])
	draw_colored_polygon(wall, Color("#112126"))
	draw_line(Vector2(0, REFERENCE.y + 1), Vector2(REFERENCE.x, REFERENCE.y + 1), Color("#3d5a5c", 0.72), 2.0, true)
	draw_line(Vector2(10, REFERENCE.y + 18), Vector2(REFERENCE.x - 10, REFERENCE.y + 18), Color("#071115"), 2.0, true)

func _draw_courtyard_atmosphere() -> void:
	# Subtle golden-bronze courtyard rim frame
	var rim_col := Color("#c99d58", 0.34).lerp(Color("#f04d5a", 0.55), boss_mood)
	draw_rect(Rect2(1, 1, REFERENCE.x - 2, REFERENCE.y - 2), rim_col, false, 2.0)
	if reduced_effects:
		return
	# Live flickering firelight blooms & dancing flame tongues on all 4 corner braziers
	for i in BRAZIERS.size():
		var bp: Vector2 = BRAZIERS[i]
		var flick := 0.88 + 0.12 * sin(clock * 11.5 + i * 2.1) + 0.06 * sin(clock * 23.0 + i * 4.3)
		var outer_col := Color(1.0, 0.52, 0.18, 0.36 * flick).lerp(Color(1.0, 0.22, 0.28, 0.44 * flick), boss_mood)
		var core_col := Color(1.0, 0.88, 0.48, 0.62 * flick).lerp(Color(1.0, 0.65, 0.42, 0.68 * flick), boss_mood)
		_draw_glow(bp, 68.0 * flick, outer_col)
		_draw_glow(bp, 22.0 * flick, core_col)
		var sway := sin(clock * 9.0 + i * 1.7) * 2.4
		var flame := PackedVector2Array([
			bp + Vector2(-5.5, 2.0),
			bp + Vector2(sway, -13.0 * flick),
			bp + Vector2(5.5, 2.0),
			bp + Vector2(0.0, 5.0),
		])
		draw_colored_polygon(flame, Color("#ff8833", 0.78).lerp(Color("#ff384f", 0.85), boss_mood))
		draw_circle(bp + Vector2(sway * 0.35, -3.0), 3.2 * flick, Color("#fff3b8", 0.9), true, -1, true)
	# Subtle Boss crimson pressure overlay across the courtyard
	if boss_mood > 0.01:
		var pulse := 0.78 + 0.22 * sin(clock * 2.8)
		draw_rect(Rect2(Vector2.ZERO, REFERENCE), Color(0.28, 0.04, 0.09, boss_mood * 0.14 * pulse))

func _draw_screen_vignette() -> void:
	if boss_mood <= 0.01 and boss_flash <= 0.01:
		return
	var edge_a := boss_mood * (0.24 + 0.08 * sin(clock * 3.0)) + boss_flash * 0.28
	if visual_slice:
		edge_a *= 0.43
	var vcol := Color(0.55, 0.06, 0.14, clampf(edge_a, 0.0, 0.48))
	var strip := minf(size.x, size.y) * 0.14
	# Soft gradient borders on all 4 viewport edges
	draw_polygon(PackedVector2Array([Vector2(0, 0), Vector2(size.x, 0), Vector2(size.x, strip), Vector2(0, strip)]),
		PackedColorArray([vcol, vcol, Color(vcol, 0.0), Color(vcol, 0.0)]))
	draw_polygon(PackedVector2Array([Vector2(0, size.y - strip), Vector2(size.x, size.y - strip), Vector2(size.x, size.y), Vector2(0, size.y)]),
		PackedColorArray([Color(vcol, 0.0), Color(vcol, 0.0), vcol, vcol]))
	draw_polygon(PackedVector2Array([Vector2(0, 0), Vector2(strip, 0), Vector2(strip, size.y), Vector2(0, size.y)]),
		PackedColorArray([vcol, Color(vcol, 0.0), Color(vcol, 0.0), vcol]))
	draw_polygon(PackedVector2Array([Vector2(size.x - strip, 0), Vector2(size.x, 0), Vector2(size.x, size.y), Vector2(size.x - strip, size.y)]),
		PackedColorArray([Color(vcol, 0.0), vcol, vcol, Color(vcol, 0.0)]))

func _shape(coords: Array, color: Color) -> void:
	var points := PackedVector2Array()
	points.resize(coords.size() >> 1)
	for i in points.size():
		points[i] = Vector2(coords[i * 2], coords[i * 2 + 1])
	draw_colored_polygon(points, color)

func _hero_frame(side: float) -> Dictionary:
	if visual_slice and battle:
		return PassArt.frame(pass_art.hero_pose(still_time < 0.13), side < 0.0)
	if battle and still_time < 0.16:
		var moving := art.sample("chr_hero", "move", side < 0, (travel - art_travel_origin) / 120.0)
		if not moving.is_empty():
			return moving
	return art.sample("chr_hero", "idle", side < 0, battle.elapsed if battle else clock)

func _enemy_frame(e: Dictionary) -> Dictionary:
	if visual_slice:
		return _slice_enemy_frame(e)
	var id := ""
	if e.kind == "slime" and not _major(e):
		id = "chr_slime"
	elif e.kind == "wolf" and not _major(e):
		id = "chr_wolf"
	elif e.kind == "boss1" and _major(e):
		id = "chr_boss1"
	if id.is_empty():
		return {}
	var mode: String = e.get("mode", "chase")
	var left: bool = battle.hero_pos.x < e.pos.x
	var time: float = battle.elapsed
	if mode == "windup":
		time = maxf(0.0, (0.36 if id == "chr_wolf" else 0.55) - float(e.get("mode_time", 0.0)))
	var clip_name := "move" if mode == "chase" or id == "chr_slime" else mode
	return art.sample(id, clip_name, left, time)

func _slice_enemy_frame(e: Dictionary) -> Dictionary:
	var p: Vector2 = e.pos
	var left: bool = battle.hero_pos.x < p.x
	if _major(e):
		var bracing: bool = e.mode == "windup"
		var striking: bool = e.mode == "charge"
		for warning: Dictionary in battle.effects:
			if warning.kind == "warn" and warning.has("sweep_direction"):
				bracing = true
				left = warning.sweep_direction.x < 0.0
				break
			if warning.kind == "ring" and warning.has("sweep_direction") and warning.max_life - warning.life < 0.14:
				striking = true
				left = warning.sweep_direction.x < 0.0
		var boss := PassArt.frame("windup" if bracing or striking else "general", left)
		boss.bracing = bracing
		boss.striking = striking
		return boss
	if e.kind in ["wolf", "runner", "hound"]:
		return PassArt.frame("wolf", left)
	var attacking := float(e.cd) > (1.32 if e.kind in ["mage", "shaman"] else 0.77)
	var soldier := PassArt.frame("strike" if attacking else "soldier", left)
	soldier.tint = Color(1.10, 1.05, 1.01)
	match str(e.kind):
		"brute":
			soldier.density *= 0.83
			soldier.tint = Color("#eac49b")
		"mage", "shaman":
			soldier.tint = Color("#b5c1f5")
		"bomber":
			soldier.density *= 1.18
			soldier.tint = Color("#ff9a73")
	return soldier

func _contact_shadow(p: Vector2, scale_val: float, radius: float) -> void:
	draw_set_transform(p, 0.0, Vector2(1.0, 0.45) * scale_val)
	if visual_slice:
		draw_set_transform(p, 0.21, Vector2(1.45, 0.39) * scale_val)
		_draw_glow(Vector2(radius * 0.53, radius * 0.28), radius * 2.35, Color(0.007, 0.011, 0.022, 0.65))
		draw_set_transform(p, 0.0, Vector2(1.0, 0.47) * scale_val)
		_draw_glow(Vector2.ZERO, radius * 1.64, Color(0.007, 0.011, 0.022, 0.92))
	else:
		draw_circle(Vector2.ZERO, radius, Color(0.01, 0.04, 0.07, 0.68), true, -1, true)

func _draw_tinted_frame(frame: Dictionary, point: Vector2, logical_scale: float, anim_scale: Vector2, angle: float, tint: Color) -> void:
	var base_scale := Vector2(-1.0 if frame.mirror else 1.0, 1.0) * (logical_scale / float(frame.density))
	var final_scale := Vector2(base_scale.x * anim_scale.x, base_scale.y * anim_scale.y)
	draw_set_transform_matrix(ArtAssets.anchored_transform(point, frame.anchor, final_scale, angle))
	var source: Rect2 = frame.rect
	draw_texture_rect_region(frame.texture, Rect2(Vector2.ZERO, source.size), source, tint)

func _hero(p: Vector2, s: float, side: float, pace: float, shielded: bool, frame: Dictionary = {}) -> void:
	draw_set_transform(p, 0.0, Vector2(s, s * 0.45))
	if frame.is_empty():
		draw_circle(Vector2(0, 9), 17, Color("#031014b9"), true, -1, true)
	# Subtle luminous hero locator ring under boots
	_draw_glow(Vector2(0, 4), 28.0, Color(JADE.r, JADE.g, JADE.b, 0.24))
	if visual_slice:
		draw_arc(Vector2(0, 5), 21, 0.13, 2.98, 28, Color("#b6dfff", 0.65), 1.5, true)
	else:
		draw_arc(Vector2(0, 5), 22, 0.12 + clock * 0.4, 2.8 + clock * 0.4, 32, Color(JADE, 0.65), 1.4, true)
		draw_arc(Vector2(0, 5), 22, 3.25 + clock * 0.4, 5.8 + clock * 0.4, 32, Color(GOLD, 0.62), 1.4, true)
	if not frame.is_empty():
		var moving := battle != null and still_time < 0.16
		var bounce := -absf(pace) * 3.2 * s if moving else sin(clock * 2.6) * 0.9 * s
		var squash := Vector2(1.0 + absf(pace) * 0.04, 1.0 - absf(pace) * 0.03) if moving else Vector2(1.0 - sin(clock * 2.6) * 0.015, 1.0 + sin(clock * 2.6) * 0.02)
		var tilt := pace * 0.06 * side if moving else 0.0
		var tint := Color(1.55, 1.55, 1.55, 1.0) if (battle and float(battle.invuln) > 0.1 and int(clock * 24.0) % 2 == 0) else Color.WHITE
		if visual_slice and battle:
			if pass_art.hit_left > 0.0:
				tint = tint.lerp(Color(1.46, 0.85, 0.75), pass_art.hit_left / 0.16)
				tilt -= side * 0.13 * pass_art.hit_left / 0.16
			tint *= night_pass.light_at((p - _origin()) / field_scale)
			bounce *= 0.57
		_draw_tinted_frame(frame, p + Vector2(0, bounce), s, squash, tilt, tint)
		return
	draw_set_transform(p + Vector2(0, (sin(clock * 2.4) * 0.6 - absf(pace) * 1.3) * s), 0.0, Vector2(side * s, s))
	if shielded:
		_hero_shield()
	var flutter := sin(clock * 4.2) * 1.6 + pace * 2.2
	_shape([-3, -12, -12, -8, -21, -11 + flutter, -30, -9 + flutter, -20, -7 + flutter, -12, -4, 1, -8], Color("#529b94"))
	_shape([-4, -9, -14, -3, -22, -4 + flutter, -27, -1 + flutter, -19, -2 + flutter, -9, 1, 1, -7], Color("#e2b779"))
	_shape([-5, 4, 0, 4, -2 + pace * 2, 11, -8 + pace * 2, 14, -9 + pace * 2, 12], INK)
	_shape([0, 4, 5, 3, 6 - pace * 2, 10, 10 - pace * 2, 12, 10 - pace * 2, 14, 2 - pace * 2, 13], INK)
	_shape([-2, -16, -10, -11, -11, -4, -17, 6, -11, 5, -16, 12, -7, 9, -6, 12, 1, 8, 7, 9, 5, 0, 4, -12], Color("#254952"))
	_shape([-8, -9, -9, -1, -16, 9, -8, 6, 0, -7], Color("#437572"))
	_shape([-4, -14, 3, -12, 6, -4, 4, -1, 8, 7, 2, 5, -1, 8, -7, 6, -4, 0, -6, -5], Color("#c3d9c3"))
	_shape([-6, -13, -2, -9, 2, -11, -2, -4, -5, -5], Color("#f0e9cc"))
	_shape([-6, -3, 4, -4, 5, -1, -5, 0], Color("#518f83"))
	_shape([-1, -3, 2, -3, 2, -1, -1, 0], GOLD)
	_shape([4, -7, 8, -3, 11, -3, 10, 0, 6, 1, 2, -3], Color("#91b5a4"))
	_shape([11, -3, 28, -11, 24, -7, 12, -1], Color("#c7ecdf"))
	draw_line(Vector2(14, -4), Vector2(27, -10), Color("#f4f1c6"), 0.85, true)
	draw_line(Vector2(9, -5), Vector2(12, 0), GOLD, 1.35, true)
	draw_line(Vector2(7, 0), Vector2(11, -3), INK, 1.4, true)
	_shape([-5, -18, 1, -21, 6, -17, 4, -12, 1, -10, -3, -13], Color("#b8a07c"))
	_shape([-6, -19, 2, -20, 6, -18, 3, -16, -2, -15, -3, -11, -7, -13], INK)
	_shape([-14, -17, -6, -21, -1, -26, 4, -23, 8, -19, 15, -16, 6, -15, -6, -16], Color("#dcc798"))
	_shape([-14, -17, -4, -19, 1, -24, 0, -18, 8, -17, 15, -16, 4, -16, -4, -15], Color("#839b8c"))
	draw_line(Vector2(-13, -17), Vector2(12, -16), Color("#f4db9c"), 1.05, true)
	draw_line(Vector2(-1, -25), Vector2(7, -19), Color("#fff1cd"), 0.8, true)

func _hero_shield() -> void:
	if visual_slice:
		draw_arc(Vector2(0, -25), 29.0, 0.34, 2.81, 38, Color("#96dcff", 0.68), 1.45, true)
		return
	_draw_glow(Vector2(0, -16), 34.0, Color(JADE.r, JADE.g, JADE.b, 0.20))
	draw_arc(Vector2(0, -16), 27.0, clock * 0.7, clock * 0.7 + TAU - 0.16, 54, Color(JADE, 0.85), 1.8, true)
	draw_arc(Vector2(0, -16), 23.0, -clock * 0.9, -clock * 0.9 + TAU - 0.35, 42, Color(GOLD, 0.50), 1.0, true)

func _bar(p: Vector2, w: float, ratio: float, col: Color, h := 3.0) -> void:
	draw_rect(Rect2(p.x - w * 0.5 - 1.5, p.y - 1.5, w + 3.0, h + 3.0), Color("#071116e6"))
	draw_rect(Rect2(p.x - w * 0.5, p.y, w * clampf(ratio, 0.0, 1.0), h), col)
	draw_rect(Rect2(p.x - w * 0.5 - 1.0, p.y - 1.0, w + 2.0, h + 2.0), Color(col, 0.42), false, 0.8)

func _enemy(e: Dictionary, frame: Dictionary = {}) -> void:
	var p: Vector2 = e.pos
	var base := _screen_foot(p)
	var draw_scale := _body_scale(p)
	var kind: String = str(e.kind)
	var big := _major(e)
	var elite := bool(e.get("elite", false))
	var radius := _visual_radius(e)
	var mode: String = str(e.get("mode", "chase"))
	var phase := clock * (7.5 if not big else 4.2) + float(e.get("id", 0)) * 1.91
	var step := sin(phase)
	var hit_flash := float(e.get("flash", 0.0)) > 0.0
	var frozen := float(e.get("freeze", 0.0)) > 0.0

	if not frame.is_empty():
		var anim_scale := Vector2.ONE
		var bounce := 0.0
		var tilt := 0.0
		var tint: Color = frame.get("tint", Color.WHITE)
		if mode == "windup" or frame.get("bracing", false):
			var trem := sin(clock * 46.0) * 1.6 * draw_scale
			base.x += trem
			anim_scale = Vector2(1.09, 0.90)
			tint = Color(1.38, 0.88, 0.72, 1.0)
		elif mode in ["charge", "leap"] or frame.get("striking", false):
			anim_scale = Vector2(1.12, 0.92)
			bounce = -6.0 * draw_scale
			tilt = (-0.12 if battle.hero_pos.x < p.x else 0.12)
		else:
			bounce = -absf(step) * (4.2 if big else 3.0) * draw_scale
			anim_scale = Vector2(1.0 + step * 0.035, 1.0 - step * 0.035)
			tilt = step * (0.045 if big else 0.07)
		if frozen:
			tint = tint.lerp(Color(0.62, 0.92, 1.25, 1.0), 0.65)
		if hit_flash:
			tint = Color(1.9, 1.85, 1.75, 1.0)
		if visual_slice:
			tint *= night_pass.light_at(PassCamera.point(p))
			tilt += 0.09 * signf(battle.hero_pos.x - p.x) if hit_flash else 0.0
		# Extra magma glow behind boss1 sprite for towering presence
		if big and not reduced_effects:
			draw_set_transform(base + Vector2(0, -56.0 * draw_scale), 0.0, Vector2.ONE * draw_scale)
			var pulse := 0.75 + 0.25 * sin(clock * 5.0)
			_draw_glow(Vector2.ZERO, 84.0 * pulse, Color(1.0, 0.34, 0.14, 0.28 if mode != "windup" else 0.52))
		_draw_tinted_frame(frame, base + Vector2(0, bounce), draw_scale, anim_scale, tilt, tint)
		return

	var s := radius / 12.0
	var move_side := 1.0 if battle.hero_pos.x >= p.x else -1.0
	var rim := _enemy_rim(kind, big, elite)
	_enemy_windup(e)
	var body_tint := Color(1.85, 1.8, 1.75, 1.0) if hit_flash else (Color(0.65, 0.92, 1.25, 1.0) if frozen else Color.WHITE)
	if big:
		draw_set_transform(base, 0.0, Vector2(s * 1.45, s * 0.65) * field_scale)
		draw_circle(Vector2.ZERO, 24.0, Color(0.01, 0.04, 0.07, 0.70), true, -1, true)
		var boss_scale := clampf(radius / 12.5, 1.55, 2.25)
		var bob := -absf(step) * 3.5 * field_scale
		var shake_x := sin(clock * 46.0) * 1.8 * field_scale if mode == "windup" else 0.0
		draw_set_transform(base + Vector2(shake_x, bob), 0.0, Vector2(move_side * boss_scale, boss_scale) * field_scale)
		BossArt.draw_procedural_boss(self, kind, rim, clock, mode == "windup", glow_texture)
	else:
		var index := FoeAtlas.index_for(kind)
		var unit := FoeAtlas.CELL * FoeAtlas.ZOOM
		var draw_dim := 78.0 if not elite else 94.0
		var bob := -absf(step) * 2.8 * field_scale
		var tilt := step * 0.06
		draw_set_transform(base + Vector2(0, bob), tilt, Vector2(move_side * s, s) * field_scale)
		if elite and not reduced_effects:
			_draw_glow(Vector2(0, -16), 44.0, Color(rim.r, rim.g, rim.b, 0.36))
		draw_texture_rect_region(foe_texture, Rect2(-draw_dim * 0.5, -draw_dim * 0.78, draw_dim, draw_dim), Rect2(index * unit, 0, unit, unit), body_tint)
	_enemy_status(e, radius, rim, big, elite, false)

func _visual_radius(e: Dictionary) -> float:
	return clampf(float(e.get("radius", 12)), 8, 45)

func _sprite_top_offset(e: Dictionary, has_art: bool) -> float:
	var radius := _visual_radius(e)
	if _major(e):
		if has_art and e.kind == "boss1":
			return 134.0
		return clampf(radius / 12.5, 1.55, 2.25) * 86.0
	if has_art:
		return 48.0 if e.kind == "slime" else 42.0
	return radius * 2.45 + 10.0

func _enemy_rim(kind: String, big: bool, elite: bool) -> Color:
	if big:
		var colors := {"boss1": "#ff7a45", "boss2": "#b86eff", "boss3": "#ff4d5a", "boss4": "#ff4da6", "boss5": "#d46eff", "boss6": "#ff2949"}
		return Color(colors.get(kind, "#ff5c66"))
	if elite: return Color("#d48cff")
	if kind in ["mage", "shaman", "totem", "pillar", "void_guard"]: return Color("#cfaae7")
	if kind in ["wolf", "runner", "hound"]: return Color("#f6af84")
	if kind in ["brute", "guard", "tank"]: return Color("#d9b477")
	if kind == "bomber": return Color("#6bffa8")
	return Color("#9be07b")

func _enemy_windup(e: Dictionary) -> void:
	if str(e.get("mode", "")) != "windup":
		return
	_world_transform()
	var p: Vector2 = e.pos
	var charge_dir: Vector2 = e.get("dir", Vector2.RIGHT)
	var big := _major(e)
	var length := 115.0 if big else 74.0
	var end := p + charge_dir * length
	var col := Color("#ff5544") if big else GOLD
	var w := 12.0 if big else 6.0
	var ortho := charge_dir.orthogonal() * w
	draw_colored_polygon(PackedVector2Array([_stage_point(p - ortho), _stage_point(end - ortho),
		_stage_point(end + ortho), _stage_point(p + ortho)]), Color(col, 0.22))
	p = _stage_point(p)
	end = _stage_point(end)
	charge_dir = p.direction_to(end)
	draw_dashed_line(p, end, Color(col.lightened(0.25), 0.94), 2.4 if big else 1.8, 5.0, true, true)
	draw_line(end, end - charge_dir.rotated(0.48) * 11.0, col.lightened(0.35), 2.0, true)
	draw_line(end, end - charge_dir.rotated(-0.48) * 11.0, col.lightened(0.35), 2.0, true)

func _boss_mark(rim: Color) -> void:
	draw_arc(Vector2.ZERO, 22.0, clock * 0.6, clock * 0.6 + TAU - 0.14, 50, Color(rim, 0.50), 0.9, true)

func _enemy_art_status(e: Dictionary) -> void:
	var big := _major(e)
	var elite := bool(e.get("elite", false))
	var radius := _visual_radius(e)
	var rim := _enemy_rim(e.kind, big, elite)
	var s := radius / 12.0
	var side := 1.0 if battle.hero_pos.x >= e.pos.x else -1.0
	draw_set_transform(_screen_foot(e.pos), 0.0, Vector2(side * s, s) * _body_scale(e.pos))
	_enemy_status(e, radius, rim, big, elite, true)

func _enemy_status(e: Dictionary, radius: float, rim: Color, big: bool, elite: bool, has_art := false) -> void:
	if float(e.get("shield", 0)) > 0:
		draw_arc(Vector2(0, -12), 18, -2.7, 2.7, 30, Color(JADE, 0.90), 1.6, true)
	if float(e.get("freeze", 0)) > 0:
		var frost := PackedVector2Array()
		for i in 7:
			frost.append(Vector2(0, -12) + Vector2.from_angle(i * TAU / 6.0) * 16.0)
		draw_polyline(frost, Color("#b0ecfb"), 1.6, true)
	elif float(e.get("burn_time", 0)) > 0:
		draw_arc(Vector2(0, -10), 15, 0.1, 2.95, 24, Color("#ff8d4d"), 1.7, true)
	if visual_slice and big:
		return # The sample already shows the boss meter at the top of the screen.
	if big or elite or float(e.hp) < float(e.max_hp):
		_world_transform()
		var top_y := _sprite_top_offset(e, has_art)
		var bar_w := maxf(68.0, radius * 3.8) if big else (maxf(34.0, radius * 2.4) if elite else maxf(24.0, radius * 2.0))
		var bar_h := 5.0 if big else 2.8
		if visual_slice:
			top_y = (54.0 if e.kind in ["wolf", "runner", "hound"] else 83.0) * pass_projection.size_at(e.pos)
		_bar(_stage_point(e.pos) + Vector2(0, -top_y), bar_w, float(e.hp) / maxf(1.0, e.max_hp), rim, bar_h)

func _draw_thunder(p: Vector2, to: Vector2, remain: float) -> bool:
	if reduced_effects:
		return false
	var arc := art.sample("vfx_thunder_arc", "arc", false, 0.0, 1.0 - remain)
	var hit := art.sample("vfx_thunder_hit", "hit", false, 0.0, 1.0 - remain)
	if arc.is_empty() or hit.is_empty():
		return false
	var delta := to - p
	if delta != Vector2.ZERO:
		# 1. Soft additive violet-white aura along the bolt
		_world_transform()
		var mid := (p + to) * 0.5
		_draw_glow(p, 16.0 * remain, Color(0.75, 0.62, 1.0, 0.45 * remain))
		_draw_glow(mid, 22.0 * remain, Color(0.68, 0.52, 1.0, 0.35 * remain))
		# 2. Sprite arc sheet
		var arc_scale := Vector2(delta.length() / (arc.end.x - arc.anchor.x), 1.35 / arc.density) * field_scale
		draw_set_transform_matrix(ArtAssets.anchored_transform(_origin() + p * field_scale, arc.anchor, arc_scale, delta.angle()))
		var source: Rect2 = arc.rect
		draw_texture_rect_region(arc.texture, Rect2(Vector2.ZERO, source.size), source, Color(1.2, 1.15, 1.4, minf(1.0, remain * 1.5)))
		# 3. Crisp jagged branching white-hot electric filament on top for live crackle
		_world_transform()
		var ortho := delta.normalized().orthogonal()
		var segs := 6
		var pts := PackedVector2Array()
		pts.append(p)
		var seed_phase := floorf(clock * 28.0) + p.x * 0.13 + to.y * 0.17
		for i in range(1, segs):
			var frac := float(i) / float(segs)
			var jitter := sin(seed_phase * 3.7 + float(i) * 4.9) * minf(14.0, delta.length() * 0.12)
			pts.append(p.lerp(to, frac) + ortho * jitter)
		pts.append(to)
		draw_polyline(pts, Color(0.72, 0.55, 1.0, 0.72 * remain), 4.2 * remain, true)
		draw_polyline(pts, Color(0.98, 0.97, 1.0, 0.96 * remain), 1.8 * remain, true)
	# 4. Impact hit spark sprite + bright starburst glow
	ArtAssets.draw_frame(self, hit, _origin() + to * field_scale, field_scale * 1.25)
	_world_transform()
	_draw_glow(to, 28.0 * (0.4 + 0.6 * remain), Color(0.84, 0.72, 1.0, 0.68 * remain))
	for i in 5:
		var ang := i * TAU / 5.0 + clock * 9.0
		var r1 := 3.0
		var r2 := 8.0 + (1.0 - remain) * 18.0
		draw_line(to + Vector2.from_angle(ang) * r1, to + Vector2.from_angle(ang) * r2, Color(0.95, 0.92, 1.0, remain * 0.9), 1.6, true)
	return true

func _effect(e: Dictionary) -> void:
	if visual_slice and PassArt.draw_ground_effect(self, e):
		return
	var p: Vector2 = e.get("pos", Vector2.ZERO)
	var to: Vector2 = e.get("to", p)
	var kind: String = e.get("kind", "ring")
	var color: Color = e.get("color", JADE)
	var r := maxf(2.0, float(e.get("radius", 14.0)))
	var life := float(e.get("life", 1.0))
	var max_life := maxf(0.01, float(e.get("max_life", 1.0)))
	var remain := clampf(life / max_life, 0.0, 1.0) if is_finite(max_life) else 1.0
	if visual_slice:
		if kind == "shot" and e.get("source", "") in ["swordlance", "spirit", "blades"]:
			var heading := Vector2(e.velocity).normalized()
			if e.source == "swordlance":
				PassArt.draw_sword(self, p, heading, r, remain)
			else:
				PassArt.draw_flying_blade(self, p, heading, r, remain)
			return
		r *= pass_projection.size_at(p)
		if kind == "shot":
			to = p + Vector2(e.get("velocity", to - p))
		p = _stage_point(p)
		to = _stage_point(to)
		if kind in ["gem", "orb", "chest"]:
			p.y -= 5.0
	match kind:
		"line":
			if e.get("visual", "") == "thunder" and _draw_thunder(p, to, remain):
				return
			var dir: Vector2 = (to - p).normalized()
			if dir == Vector2.ZERO:
				return
			var ortho := dir.orthogonal()
			var mid := p.lerp(to, 0.65)
			var w := 3.2 + remain * 3.4
			if not reduced_effects:
				_draw_glow(to, 20.0 * remain, Color(color.r, color.g, color.b, 0.55 * remain))
				draw_colored_polygon(PackedVector2Array([p, mid + ortho * (w * 2.0), to, mid - ortho * (w * 1.2)]), Color(color, 0.22 * remain))
			draw_colored_polygon(PackedVector2Array([p, mid + ortho * w, to, mid - ortho * w * 0.65]), Color(color, 0.48 + remain * 0.42))
			draw_line(p, to, Color(color.lightened(0.75), 0.72 + remain * 0.28), 1.6 + remain * 1.4, true)
			if not reduced_effects:
				for i in 5:
					var ray := Vector2.from_angle(i * TAU / 5.0 + clock * 4.0)
					draw_line(to + ray * 3.0, to + ray * (6.0 + (1.0 - remain) * 14.0), Color(color.lightened(0.5), remain), 1.6, true)
		"warn":
			var pulse := 0.55 + 0.45 * sin(clock * 10.0)
			var progress := 1.0 - remain
			# Soft crimson/warning interior gradient + expanding charge fill
			if not reduced_effects:
				_draw_glow(p, r * 1.12, Color(color.r, color.g, color.b, 0.22 + 0.14 * pulse))
			draw_circle(p, r, Color(color, 0.12 + 0.09 * pulse), true, -1, true)
			draw_circle(p, maxf(1.0, r * progress), Color(color, 0.16 + 0.14 * progress), true, -1, true)
			draw_arc(p, r, 0.0, TAU, 80, Color(color.lightened(0.25), 0.95), 2.6, true)
			draw_arc(p, maxf(1.0, r * progress), 0.0, TAU, 64, Color(color.lightened(0.55), 0.85), 1.6, true)
			var spin := clock * 1.6
			for i in 8:
				var ray := Vector2.from_angle(spin + i * TAU / 8.0)
				draw_line(p + ray * r, p + ray * maxf(2.0, r - 8.0), Color(color.lightened(0.45), 0.9), 1.6, true)
			# Center danger exclamation mark
			draw_line(p + Vector2(0, -8), p + Vector2(0, 1), Color("#fff2d6", 0.95), 2.4, true)
			draw_circle(p + Vector2(0, 5.5), 1.8, Color("#fff2d6", 0.95), true, -1, true)
		"ring", "wave", "safe", "pool":
			if reduced_effects and kind == "ring":
				draw_arc(p, r, 0.0, TAU, 28, Color(color, remain * 0.65), 1.2, true)
				return
			if kind == "pool" and e.get("friendly", false):
				# Friendly elemental aura: glowing rim + dancing sparks, leaving center readable
				if not reduced_effects:
					_draw_glow(p, r * 1.08, Color(color.r, color.g, color.b, 0.16))
				draw_arc(p, r, 0.0, TAU, 64, Color(color, 0.28), 2.8, true)
				for i in 6:
					var arc_start := i * TAU / 6.0 + clock * 0.45
					draw_arc(p, r, arc_start, arc_start + 0.56, 20, Color(color.lightened(0.3), 0.72), 2.0, true)
					var ember := Vector2.from_angle(arc_start * 1.3 + i) * r * (0.68 + 0.14 * sin(clock * 3.0 + i))
					var lift := fposmod(clock * 14.0 + i * 3.7, 10.0)
					draw_circle(p + ember + Vector2(0, -lift), 2.0, Color(color.lightened(0.55), 0.82 * (1.0 - lift / 10.0)), true, -1, true)
				return
			if kind == "wave":
				r = maxf(2.0, r * (1.0 - remain))
			var edge := 0.56 + remain * 0.42
			if not reduced_effects:
				_draw_glow(p, r * 1.12, Color(color.r, color.g, color.b, 0.18 + remain * 0.16))
			if kind != "ring":
				draw_circle(p, r, Color(color, 0.08 + remain * 0.08), true, -1, true)
			draw_arc(p, r, 0.0, TAU, 76, Color(color.lightened(0.35), edge), 3.0 if kind == "wave" else 2.2, true)
			draw_arc(p, maxf(1.0, r - 5.5), 0.0, TAU, 76, Color(color, 0.42 * remain), 1.2, true)
			if kind == "pool":
				for i in 5:
					var bubble := p + Vector2.from_angle(i * 1.9 + clock * 0.35) * r * (0.22 + 0.13 * i)
					draw_circle(bubble, 3.0 + sin(clock * 3.5 + i), Color(color.lightened(0.4), edge * 0.65), true, -1, true)
			elif kind == "safe":
				var sigil := PackedVector2Array([p + Vector2(0, -12), p + Vector2(9, -8), p + Vector2(8, 2), p + Vector2(0, 11), p + Vector2(-8, 2), p + Vector2(-9, -8), p + Vector2(0, -12)])
				draw_colored_polygon(sigil, Color(color, 0.25))
				draw_polyline(sigil, Color("#e8fff7"), 2.0, true)
			for i in 6:
				var ray := Vector2.from_angle(i * TAU / 6.0 + clock * 0.45)
				draw_line(p + ray * (r - 4.0), p + ray * (r + 4.5), Color(color.lightened(0.4), edge), 1.6, true)
		"chest":
			var pulse := 0.85 + 0.15 * sin(clock * 4.2)
			if not reduced_effects:
				_draw_glow(p + Vector2(0, -2), 34.0 * pulse, Color(GOLD.r, GOLD.g, GOLD.b, 0.38))
				# Radiant vertical treasure light pillar
				draw_polygon(PackedVector2Array([p + Vector2(-8, 0), p + Vector2(8, 0), p + Vector2(14, -42 * pulse), p + Vector2(-14, -42 * pulse)]),
					PackedColorArray([Color(GOLD, 0.26), Color(GOLD, 0.26), Color(GOLD, 0.0), Color(GOLD, 0.0)]))
			draw_arc(p, 18.0 * pulse, clock * 0.9, clock * 0.9 + TAU - 0.3, 42, Color(GOLD, 0.72), 1.4, true)
			draw_colored_polygon(PackedVector2Array([p + Vector2(-11, -1), p + Vector2(-8, -9), p + Vector2(8, -9), p + Vector2(11, -1)]), GOLD)
			draw_rect(Rect2(p + Vector2(-11, 0), Vector2(22, 10)), Color("#8a5d2e"))
			draw_rect(Rect2(p + Vector2(-11, 0), Vector2(22, 10)), Color("#2b190d"), false, 1.2)
			draw_line(p + Vector2(-11, 1), p + Vector2(11, 1), Color("#fff0b3"), 1.6, true)
			draw_rect(Rect2(p + Vector2(-2.4, -2), Vector2(4.8, 6.5)), Color("#fff6cc"))
		"gem", "orb", "shrine":
			var bob := sin(clock * 3.6 + p.x * 0.1) * 2.2
			var middle := p + Vector2(0, bob)
			var h := 8.0 if kind == "gem" else (12.0 if kind == "orb" else 22.0)
			if not reduced_effects:
				_draw_glow(middle, h * 2.6, Color(color.r, color.g, color.b, 0.36 if kind != "gem" else 0.26))
			if kind == "shrine":
				# Ominous towering blood-crimson demon stele
				draw_arc(p, r, clock * 0.5, clock * 0.5 + TAU - 0.2, 60, Color(color, 0.65), 1.8, true)
				var stele := PackedVector2Array([p + Vector2(-10, 8), p + Vector2(-13, -18), p + Vector2(0, -34), p + Vector2(13, -18), p + Vector2(10, 8)])
				draw_colored_polygon(stele, Color("#2b121b"))
				draw_polyline(PackedVector2Array([p + Vector2(-10, 8), p + Vector2(-13, -18), p + Vector2(0, -34), p + Vector2(13, -18), p + Vector2(10, 8), p + Vector2(-10, 8)]), Color(color, 0.9), 2.0, true)
				draw_line(p + Vector2(0, -24), p + Vector2(0, -2), Color(color.lightened(0.4), 0.95), 2.6, true)
				draw_circle(p + Vector2(0, -14), 4.5 + sin(clock * 6.0), Color("#ffe6a3"), true, -1, true)
			else:
				draw_colored_polygon(PackedVector2Array([middle + Vector2(0, -h), middle + Vector2(h * 0.68, 0), middle + Vector2(0, h), middle + Vector2(-h * 0.68, 0)]), color.darkened(0.25))
				draw_colored_polygon(PackedVector2Array([middle + Vector2(0, -h), middle + Vector2(0, h * 0.32), middle + Vector2(-h * 0.68, 0)]), color.lightened(0.55))
				draw_circle(middle + Vector2(-h * 0.15, -h * 0.35), maxf(1.2, h * 0.18), Color("#ffffff", 0.9), true, -1, true)
				if kind != "gem":
					draw_arc(middle, h + 5.0, clock * 1.4, clock * 1.4 + TAU - 0.6, 40, Color(color.lightened(0.4), 0.85), 1.6, true)
		"shot":
			var dir: Vector2 = (to - p) if visual_slice else e.get("velocity", to - p)
			dir = dir.normalized()
			if dir == Vector2.ZERO:
				dir = Vector2.RIGHT
			if visual_slice and e.get("friendly", false):
				color = color.lerp(PassArt.SWORD_BLUE, 0.62)
			var tail := p - dir * (r * 2.4 + 10.0)
			if not reduced_effects:
				_draw_glow(p, r * 2.5, Color(color.r, color.g, color.b, 0.45))
			draw_colored_polygon(PackedVector2Array([p + dir * (r * 1.25), p + dir.orthogonal() * (r * 0.72), tail, p - dir.orthogonal() * (r * 0.72)]), Color(color, 0.92))
			draw_circle(p + dir * (r * 0.2), maxf(2.0, r * 0.52), Color("#ffffff", 0.95), true, -1, true)
		_:
			if not reduced_effects:
				_draw_glow(p, r * 1.2, Color(color.r, color.g, color.b, 0.22 * remain))
			draw_arc(p, r, 0.0, TAU, 36, Color(color.lightened(0.3), remain), 2.2, true)
func _draw_fortress_actor(world: Vector2, ratio: int, major: bool, frame: Dictionary,
		enemy: Dictionary, pace: float) -> void:
	var height := space_stage.actor_height(world, ratio, major) * field_scale
	var tint: Color = frame.get("tint", Color.WHITE)
	var moving: bool = still_time < 0.16 if ratio > 0 else enemy.get("mode", "chase") == "chase"
	var stride := pace if ratio > 0 else sin(clock * 10.0 + int(enemy.id) * 0.39)
	var lean := stride * 0.027 if moving else 0.0
	var breath := 1.0 + sin(clock * 3.2) * 0.007
	if ratio > 0:
		tint = Color("#e3edeb").lerp(Color("#ff9e83"), clampf(pass_art.hit_left / 0.16, 0.0, 1.0) * 0.55)
	elif enemy.kind in ["wolf", "runner", "hound"]:
		height *= 0.64
	elif major and frame.get("bracing", false):
		tint = Color("#ffd5b0")
	if float(enemy.get("flash", 0.0)) > 0.0:
		tint = tint.lightened(0.25)
	var scale_factor := height * float(frame.density) / maxf(1.0, frame.anchor.y)
	_draw_tinted_frame(frame, _screen_foot(world), scale_factor, Vector2(breath, 1.0 - absf(lean) * 0.45), lean, tint)
	_world_transform()
