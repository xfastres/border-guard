extends RefCounted
## Pose selection, hit feedback and spatial VFX driven by the live W5 Battle.

const Camera := preload("res://art/pass_projection.gd")
const WOLF_ATLAS := preload("res://assets/visual_slice/actors.png")
const PORTRAIT := preload("res://assets/night_pass/hero_portrait.png")
const SWORD_BLUE := Color("#62b8fc")
const SWORD_WHITE := Color("#edfbff")
const CARMINE := Color("#ff575d")
const SWING_TIME := 0.19
const DEATH_TIME := 0.32
const POSES := {
	"idle": [preload("res://assets/night_pass/hero_idle.png"), Vector2(141, 430), 4.57],
	"move": [preload("res://assets/night_pass/hero_run.png"), Vector2(138, 341), 4.53],
	"swing": [preload("res://assets/night_pass/hero_slash.png"), Vector2(170, 326), 4.33],
	"dash": [preload("res://assets/night_pass/hero_dash.png"), Vector2(173, 299), 4.45],
	"soldier": [preload("res://assets/night_pass/soldier.png"), Vector2(113, 368), 4.74],
	"strike": [preload("res://assets/night_pass/soldier_strike.png"), Vector2(173, 314), 4.63],
	"general": [preload("res://assets/night_pass/general.png"), Vector2(174, 434), 2.93],
	"windup": [preload("res://assets/night_pass/general_windup.png"), Vector2(260, 387), 2.93],
}

var dash_left := 0.0
var swing_left := 0.0
var hit_left := 0.0
var burst_left := 0.0
var sword_direction := Vector2.RIGHT
var hit_pause_left := 0.0
var hit_pause_gap := 0.0
var fallen: Array[Dictionary] = []
var _last_cast := -1.0

func reset() -> void:
	dash_left = 0.0
	swing_left = 0.0
	hit_left = 0.0
	burst_left = 0.0
	sword_direction = Vector2.RIGHT
	hit_pause_left = 0.0
	hit_pause_gap = 0.0
	_last_cast = -1.0
	fallen.clear()

func observe(arena, delta: float) -> void:
	dash_left = maxf(0.0, dash_left - delta)
	swing_left = maxf(0.0, swing_left - delta)
	hit_left = maxf(0.0, hit_left - delta)
	burst_left = maxf(0.0, burst_left - delta)
	hit_pause_left = maxf(0.0, hit_pause_left - delta)
	hit_pause_gap = maxf(0.0, hit_pause_gap - delta)
	for i in range(fallen.size() - 1, -1, -1):
		fallen[i].time -= delta
		if fallen[i].time <= 0.0:
			fallen.remove_at(i)
	var battle = arena.battle
	if float(battle.dash_cd) > arena.last_dash_cd + 0.2:
		dash_left = 0.15
	if float(battle.ult_cd) > arena.last_ult_cd + 0.5:
		burst_left = 0.23
	if float(battle.hp) < float(arena.previous_hp.get(-1, battle.hp)) - 0.5:
		hit_left = 0.16
	for fx: Dictionary in battle.effects:
		if fx.kind != "shot" or fx.get("source", "") != "swordlance":
			continue
		var age: float = fx.max_life - fx.life
		var cast_time: float = battle.elapsed - age
		if age > SWING_TIME or cast_time <= _last_cast + 0.025:
			continue
		_last_cast = cast_time
		sword_direction = Vector2(fx.velocity).normalized()
		swing_left = maxf(0.0, SWING_TIME - age)

func mark_heavy_hit(arena) -> void:
	if hit_pause_gap > 0.0 or arena.reduced_effects:
		return
	hit_pause_left = 0.040
	hit_pause_gap = 0.26
	arena.shake_mag = maxf(arena.shake_mag, 4.5)

func hero_pose(moving: bool) -> String:
	if dash_left > 0.0:
		return "dash"
	if swing_left > 0.0 or burst_left > 0.0:
		return "swing"
	return "move" if moving else "idle"

static func frame(pose: String, left: bool) -> Dictionary:
	if pose == "wolf":
		return {"texture": WOLF_ATLAS, "rect": Rect2(326, 641, 352, 267),
			"anchor": Vector2(212, 236), "density": 5.35, "mirror": left}
	var entry: Array = POSES[pose]
	var texture: Texture2D = entry[0]
	return {"texture": texture, "rect": Rect2(Vector2.ZERO, texture.get_size()),
		"anchor": entry[1], "density": entry[2], "mirror": left}

func remember_death(enemy: Dictionary, left: bool) -> void:
	if fallen.size() >= 16:
		fallen.pop_front()
	var pose := "general" if enemy.boss else ("wolf" if enemy.kind in ["wolf", "runner", "hound"] else "soldier")
	fallen.append({"frame": frame(pose, left), "pos": enemy.pos, "time": DEATH_TIME, "left": left})

func draw_fallen(arena) -> void:
	for entry in fallen:
		var progress := 1.0 - float(entry.time) / DEATH_TIME
		var angle := progress * 0.86 * (1.0 if entry.left else -1.0)
		var foot: Vector2 = arena._screen_foot(entry.pos)
		var base: Color = arena.night_pass.light_at(Camera.point(entry.pos))
		arena._draw_tinted_frame(entry.frame, foot, arena._body_scale(entry.pos),
			Vector2(1.0, 1.0 - progress * 0.58), angle, Color(base.darkened(progress * 0.42), 0.80 * (1.0 - progress)))

static func draw_ground_effect(arena, fx: Dictionary) -> bool:
	var kind: String = fx.kind
	if fx.has("sweep_direction"):
		_draw_warning(arena, fx, fx.sweep_direction.angle() - fx.sweep_half_angle, fx.sweep_half_angle * 2.0)
		return true
	if kind == "warn":
		_draw_warning(arena, fx, 0.0, TAU)
		return true
	if kind not in ["ring", "wave", "safe", "pool"]:
		return false
	var remain := _remaining(fx)
	var radius := maxf(2.0, float(fx.radius))
	if kind == "wave":
		radius *= maxf(0.01, 1.0 - remain)
	var tint: Color = fx.color
	var edge: PackedVector2Array = arena.pass_projection.fan(fx.pos, radius, 0.0, TAU, 42)
	if kind != "ring":
		arena.draw_colored_polygon(_without_duplicate_end(edge), Color(tint, 0.09 + remain * 0.06))
	arena.draw_polyline(edge, Color(tint.lightened(0.22), 0.28 + remain * 0.55), 1.5 if kind == "ring" else 2.4, true)
	if not arena.reduced_effects and kind != "ring":
		for i in 5:
			var start: float = i * TAU / 5.0 + arena.clock * 0.38
			var accent: PackedVector2Array = arena.pass_projection.fan(fx.pos, radius * 0.90, start, 0.42, 6)
			arena.draw_polyline(accent, Color(tint.lightened(0.53), 0.58), 1.2, true)
	return true

static func _remaining(fx: Dictionary) -> float:
	var total := maxf(0.01, float(fx.max_life))
	return clampf(float(fx.life) / total, 0.0, 1.0) if is_finite(total) else 1.0

static func _without_duplicate_end(curve: PackedVector2Array) -> PackedVector2Array:
	return curve.slice(0, curve.size() - 1)

static func _sector(center: Vector2, curve: PackedVector2Array, circular: bool) -> PackedVector2Array:
	if circular:
		return _without_duplicate_end(curve)
	var polygon := PackedVector2Array([center])
	polygon.append_array(curve)
	return polygon

static func _draw_warning(arena, fx: Dictionary, start: float, span: float) -> void:
	var circular := span >= TAU - 0.001
	var center: Vector2 = arena.pass_projection.point(fx.pos)
	var radius: float = fx.radius
	var progress := 1.0 - _remaining(fx)
	var impact: bool = fx.kind == "ring"
	var count := 56 if circular else 30
	var arc: PackedVector2Array = arena.pass_projection.fan(fx.pos, radius, start, span, count)
	var fill := _sector(center, arc, circular)
	var strength := 1.0 - progress if impact else 1.0
	arena.draw_colored_polygon(fill, Color(0.48, 0.018, 0.055, 0.40 * strength))
	if not impact:
		var progress_arc: PackedVector2Array = arena.pass_projection.fan(
			fx.pos, radius * lerpf(0.10, 1.0, progress), start, span, count)
		arena.draw_colored_polygon(_sector(center, progress_arc, circular), Color(0.97, 0.052, 0.109, 0.22 + progress * 0.21))
		arena.draw_polyline(progress_arc, Color("#ffba92", 0.54 + progress * 0.29), 1.6, true)
		for i in (12 if circular else 7):
			var direction := Vector2.from_angle(start + float(i) / (12.0 if circular else 6.0) * span)
			var notch: Vector2 = arena.pass_projection.point(Vector2(fx.pos) + direction * (radius - 7.0))
			var tip: Vector2 = arena.pass_projection.point(Vector2(fx.pos) + direction * radius)
			arena.draw_line(notch, tip, Color("#ffd4b7", 0.77), 1.35, true)
	var edge := arc
	if not circular:
		edge = fill.duplicate()
		edge.append(center)
	arena.draw_polyline(edge, Color("#270e19", strength * 0.93), 5.8, true)
	if not arena.reduced_effects:
		arena.draw_polyline(edge, Color(CARMINE, strength * 0.26), 8.4, true)
	arena.draw_polyline(edge, Color(CARMINE.lightened(progress * 0.28), strength * 0.98), 2.5 if not impact else 3.8, true)

static func draw_sword(arena, world: Vector2, heading: Vector2, radius: float, remain: float) -> void:
	var zoom: float = arena.pass_projection.size_at(world)
	var ground: Vector2 = arena.pass_projection.point(world)
	var point := ground - Vector2(0.0, 27.0 * zoom)
	var forward: Vector2 = arena.pass_projection.direction(world, heading)
	var across := forward.orthogonal()
	var edge := PackedVector2Array()
	var wake := PackedVector2Array()
	var width := radius * 2.08 * zoom
	var length := (26.0 + radius * 1.35) * zoom
	var fade := 0.64 + remain * 0.36
	for i in 25:
		var t := float(i) / 12.0 - 1.0
		var curve := 1.0 - t * t
		var leading := point + across * (t * width) + forward * ((curve * 25.0 - 9.0) * zoom)
		edge.append(leading)
		wake.append(leading - forward * (curve * length))
	if not arena.reduced_effects:
		var extent := Vector2(width * 3.25, width * 1.14)
		arena.draw_texture_rect(arena.glow_texture, Rect2(ground - extent * 0.5, extent), false, Color(SWORD_BLUE, 0.24 * fade))
		arena._draw_glow(point, width * 2.25, Color(SWORD_BLUE, 0.39 * fade))
		for i in 4:
			var t := float(i) / 3.0 - 0.5
			var start := point + across * (t * width * 1.75) - forward * length
			var trail := start - forward * (21.0 + (i % 2) * 16.0) * zoom
			arena.draw_line(start, trail, Color(SWORD_BLUE, 0.38 * fade), 1.4, true)
	wake.reverse()
	var ribbon := edge.duplicate()
	ribbon.append_array(wake.slice(1, wake.size() - 1))
	arena.draw_colored_polygon(ribbon, Color("#2679c4", 0.58 * fade))
	arena.draw_polyline(edge, Color(SWORD_BLUE, fade * 0.70), 6.5 * zoom, true)
	arena.draw_polyline(edge, Color(SWORD_WHITE, fade), 3.1 * zoom, true)

static func draw_flying_blade(arena, world: Vector2, heading: Vector2, radius: float, remain: float) -> void:
	var zoom: float = arena.pass_projection.size_at(world)
	var point: Vector2 = arena.pass_projection.point(world) - Vector2(0.0, 23.0 * zoom)
	var forward: Vector2 = arena.pass_projection.direction(world, heading)
	var across := forward.orthogonal()
	var length := (14.0 + radius) * zoom
	var tip := point + forward * length
	var guard := point - forward * length * 0.45
	var edge := across * (3.2 * zoom)
	var strength := 0.65 + 0.35 * remain
	if not arena.reduced_effects:
		arena.draw_polygon(PackedVector2Array([guard - edge, guard + edge, guard - forward * length * 1.7]),
			PackedColorArray([Color(SWORD_BLUE, 0.58), Color(SWORD_BLUE, 0.58), Color(SWORD_BLUE, 0.0)]))
	arena.draw_colored_polygon(PackedVector2Array([tip, guard + edge, guard - forward * 3.0, guard - edge]),
		Color(SWORD_BLUE, strength))
	arena.draw_line(guard, tip, Color(SWORD_WHITE, strength), 1.4 * zoom, true)
	arena.draw_line(guard - edge * 1.46, guard + edge * 1.46, Color("#a5d6fa", strength), 1.7 * zoom, true)

func draw_swing(arena, world: Vector2) -> void:
	if swing_left <= 0.0 or dash_left > 0.0:
		return
	var fade := swing_left / SWING_TIME
	var s: float = arena.pass_projection.size_at(world)
	var direction: Vector2 = arena.pass_projection.direction(world, sword_direction)
	var center: Vector2 = arena.pass_projection.point(world) - Vector2(0.0, 39.0 * s) + direction * 6.0
	var angle := direction.angle()
	var edge := PackedVector2Array()
	var wake := PackedVector2Array()
	for i in 24:
		var t := float(i) / 23.0
		var blade := Vector2.from_angle(angle - 1.43 + t * 2.31 + (1.0 - fade) * 0.54)
		var radius := (31.0 + 43.0 * t) * s
		edge.append(center + blade * radius)
		wake.append(center + blade * (radius - sin(t * PI) * 14.0 * s))
	wake.reverse()
	var ribbon := edge.duplicate()
	ribbon.append_array(wake.slice(1, wake.size() - 1))
	arena.draw_colored_polygon(ribbon, Color(SWORD_BLUE, 0.43 * fade))
	if not arena.reduced_effects:
		arena.draw_polyline(edge, Color(SWORD_BLUE, 0.35 * fade), 9.0 * s, true)
	arena.draw_polyline(edge, Color(SWORD_WHITE, 0.96 * fade), 2.3 * s, true)
