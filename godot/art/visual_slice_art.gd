extends RefCounted
## Painted textures and presentation-only timing for the W5 visual sample.

const BACKDROP := preload("res://assets/visual_slice/moonpass.png")
const ACTORS := preload("res://assets/visual_slice/actors.png")
const PORTRAIT := Rect2(108, 90, 123, 123)
const SWORD_BLUE := Color("#68c7ff")
const SWORD_WHITE := Color("#e9faff")
const CARMINE := Color("#ff4e54")
const SHADOW := Color("#160d16")
# Rectangles and foot anchors are measured on the original 1536 x 1024 atlas.
# Paired boots share a central ground point even when the stance changes.
const POSES := {
	"idle": [Rect2(60, 80, 194, 368), Vector2(168, 417), 4.05],
	"move": [Rect2(362, 109, 299, 313), Vector2(512, 388), 4.05],
	"swing": [Rect2(749, 109, 409, 321), Vector2(922, 407), 4.05],
	"dash": [Rect2(1165, 140, 324, 259), Vector2(1310, 369), 4.05],
	"soldier": [Rect2(17, 567, 244, 385), Vector2(151, 916), 4.85],
	"wolf": [Rect2(326, 641, 352, 267), Vector2(538, 877), 5.35],
	"general": [Rect2(716, 532, 362, 426), Vector2(863, 931), 2.80],
	"windup": [Rect2(1084, 568, 439, 371), Vector2(1327, 920), 2.80],
}
const LAMPS := [Vector2(0.106, 0.147), Vector2(0.882, 0.148),
	Vector2(0.037, 0.274), Vector2(0.982, 0.362)]

var dash_left := 0.0
var swing_left := 0.0
var sword_direction := Vector2.RIGHT
var hit_pause_left := 0.0
var hit_pause_gap := 0.0
var _last_cast := -1.0

func reset() -> void:
	dash_left = 0.0
	swing_left = 0.0
	sword_direction = Vector2.RIGHT
	hit_pause_left = 0.0
	hit_pause_gap = 0.0
	_last_cast = -1.0

func observe(arena, delta: float) -> void:
	dash_left = maxf(0.0, dash_left - delta)
	swing_left = maxf(0.0, swing_left - delta)
	hit_pause_left = maxf(0.0, hit_pause_left - delta)
	hit_pause_gap = maxf(0.0, hit_pause_gap - delta)
	var battle = arena.battle
	if float(battle.dash_cd) > arena.last_dash_cd + 0.2:
		dash_left = 0.15
	for fx: Dictionary in battle.effects:
		if fx.kind != "shot" or fx.get("source", "") != "swordlance":
			continue
		var age: float = fx.max_life - fx.life
		var cast_time: float = battle.elapsed - age
		if age > 0.17 or cast_time <= _last_cast + 0.025:
			continue
		_last_cast = cast_time
		sword_direction = Vector2(fx.velocity).normalized()
		swing_left = maxf(0.0, 0.17 - age)

func mark_heavy_hit(arena) -> void:
	if hit_pause_gap > 0.0 or arena.reduced_effects:
		return
	hit_pause_left = 0.040
	hit_pause_gap = 0.26
	arena.shake_mag = maxf(arena.shake_mag, 4.5)

func hero_pose(moving: bool) -> String:
	if dash_left > 0.0:
		return "dash"
	if swing_left > 0.0:
		return "swing"
	return "move" if moving else "idle"

static func frame(pose: String, left: bool) -> Dictionary:
	var entry: Array = POSES[pose]
	var rect: Rect2 = entry[0]
	var foot: Vector2 = entry[1]
	return {"texture": ACTORS, "rect": rect, "anchor": foot - rect.position,
		"density": entry[2], "mirror": left}

static func portrait() -> AtlasTexture:
	var texture := AtlasTexture.new()
	texture.atlas = ACTORS
	texture.region = PORTRAIT
	texture.filter_clip = true
	return texture

static func draw_backdrop(arena) -> void:
	var size: Vector2 = arena.size
	var offset: Vector2 = arena.shake_offset
	arena.draw_set_transform(offset)
	arena.draw_texture_rect(BACKDROP, Rect2(Vector2.ZERO, size).grow(12.0), false)
	if not arena.reduced_effects:
		for i in LAMPS.size():
			var flame: Vector2 = LAMPS[i] * size
			var flicker := 0.75 + 0.25 * sin(arena.clock * 10.0 + i * 2.0)
			arena._draw_glow(flame, 54.0, Color(1.0, 0.48, 0.18, 0.34 * flicker))
			arena._draw_glow(flame - Vector2(0.0, 2.0), 12.0,
				Color(1.0, 0.76, 0.39, 0.56 * flicker))
		for i in 4:
			var x := fposmod(i * 0.29 + arena.clock * 0.008, 1.2) - 0.1
			var fog_pos := Vector2(x * size.x, size.y * (0.13 if i % 2 == 0 else 0.92))
			var fog_size := Vector2(size.x * 0.52, size.y * 0.17)
			arena.draw_texture_rect(arena.glow_texture, Rect2(fog_pos - fog_size * 0.5, fog_size),
				false, Color(0.43, 0.59, 0.73, 0.24))
	arena._world_transform()
	# Dim bronze corners mark the same 1.2-unit inset as the player's movement clamp.
	var margin := 38.4
	var boundary: Vector2 = arena.REFERENCE - Vector2.ONE * margin * 2.0
	for axis in [Vector2(1, 1), Vector2(-1, 1), Vector2(-1, -1), Vector2(1, -1)]:
		var point: Vector2 = arena.REFERENCE * 0.5 - boundary * axis * 0.5
		arena.draw_polyline(PackedVector2Array([point + Vector2(axis.x * 19.0, 0), point,
			point + Vector2(0, axis.y * 19.0)]), Color(0.76, 0.62, 0.46, 0.42), 1.4, true)

static func draw_sweep(arena, fx: Dictionary) -> void:
	var center: Vector2 = fx.pos
	var aim: Vector2 = fx.sweep_direction
	var half: float = fx.sweep_half_angle
	var radius: float = fx.radius
	var progress := clampf(1.0 - float(fx.life) / float(fx.max_life), 0.0, 1.0)
	var is_impact: bool = fx.kind == "ring"
	var points := PackedVector2Array([center])
	var interior := PackedVector2Array([center])
	for i in 37:
		var offset := aim.rotated(lerpf(-half, half, float(i) / 36.0)) * radius
		points.append(center + offset)
		interior.append(center + offset * (0.13 + progress * 0.87))
	arena.draw_colored_polygon(points, Color(0.69, 0.043, 0.078, 0.31 if not is_impact else 0.47 * (1.0 - progress)))
	if not is_impact:
		arena.draw_colored_polygon(interior, Color(1.0, 0.13, 0.19, 0.15 + progress * 0.18))
		arena.draw_line(center, center + aim * radius, Color(CARMINE, 0.39), 1.2, true)
		for i in 7:
			var d := aim.rotated(lerpf(-half, half, float(i) / 6.0))
			arena.draw_line(center + d * (radius - 6.0), center + d * radius,
				Color("#ffd2b8", 0.83), 1.4, true)
	points.append(center)
	arena.draw_polyline(points, Color(SHADOW, 0.87), 5.0, true)
	arena.draw_polyline(points, Color(CARMINE, 0.92 if not is_impact else 1.0 - progress),
		2.5 if not is_impact else 4.5, true)

static func draw_sword(arena, point: Vector2, forward: Vector2, radius: float) -> void:
	var across := forward.orthogonal()
	var edge := PackedVector2Array()
	var inner := PackedVector2Array()
	var arc_width := radius * 1.65
	for i in 23:
		var along := float(i) / 11.0 - 1.0
		var curve := 1.0 - along * along
		var p := point + across * (along * arc_width) + forward * (curve * 23.0 - 21.0)
		edge.append(p)
		inner.append(p - forward * (curve * 15.0))
	var body := edge.duplicate()
	inner.reverse()
	body.append_array(inner)
	if not arena.reduced_effects:
		arena._draw_glow(point, arc_width * 2.25, Color(SWORD_BLUE, 0.57))
		for i in 4:
			var tail := float(i) / 3.0 - 0.5
			var tip := point + across * (tail * arc_width * 1.75) - forward * (6.0 + i * 4.0)
			arena.draw_line(tip - forward * (22.0 + (i % 2) * 20.0), tip,
				Color(SWORD_BLUE, 0.34), 1.1 + float(i % 2), true)
	arena.draw_polyline(edge, Color(SWORD_BLUE, 0.58), 7.0, true)
	arena.draw_colored_polygon(body, Color("#5bc2ff", 0.73))
	arena.draw_polyline(edge, SWORD_WHITE, 2.6, true)

func draw_swing(arena, foot: Vector2) -> void:
	if swing_left <= 0.0 or dash_left > 0.0:
		return
	var fade := clampf(swing_left / 0.17, 0.0, 1.0)
	var center := foot + Vector2(0.0, -38.0) + sword_direction * 7.0
	var angle := sword_direction.angle()
	var sweep := PackedVector2Array()
	for i in 24:
		var t := float(i) / 23.0
		var dir := Vector2.from_angle(angle - 1.46 + t * 2.25 + (1.0 - fade) * 0.48)
		sweep.append(center + dir * (30.0 + t * 19.0 * (1.0 - fade * 0.3)))
	if not arena.reduced_effects:
		arena.draw_polyline(sweep, Color(SWORD_BLUE, 0.36 * fade), 8.0, true)
	arena.draw_polyline(sweep, Color(SWORD_WHITE, fade * 0.92), 2.1, true)
