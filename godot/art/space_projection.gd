extends RefCounted
## Pinhole projection for a 2D stage. The ground remains in Battle coordinates.

const PassCamera := preload("res://art/pass_projection.gd")

const VIEW := Vector2(1600.0, 900.0)
const ANGLES := [25, 30, 33, 35]
const CURRENT_FRAMING := 57
const DEFAULT_FRAMING := 65
const FRAMING_PITCH := {CURRENT_FRAMING: 25, 65: 30, 70: 33}
const DISTANCE := 1050.0
const FOCAL_LENGTH := 1240.0
const LOOK_AT := PassCamera.FIELD * 0.5
const R2_LENS_CENTER := Vector2(800.0, 546.0)
const R2_HERO_FEET := Vector2(0.35, 0.75) * VIEW
const R2_BOSS_FEET := Vector2(0.78, 0.67) * VIEW
const STAGE_HERO_FEET := Vector2(0.38, 0.75) * VIEW
const STAGE_BOSS_FEET := Vector2(0.78, 0.68) * VIEW
const CENTER_WALL_FOOT_Y := -145.0

const R2_PITCH_SIN := sin(deg_to_rad(25.0))
const R2_PITCH_COS := cos(deg_to_rad(25.0))

var angle: int
var framing: int
var lens_center := R2_LENS_CENTER
var pitch_sin: float
var pitch_cos: float
var hero_start: Vector2
var boss_start: Vector2
var hero_anchor_scale: float
var boss_anchor_scale: float
var managed_projection: Node

func _init(degrees := 0, ground_share := DEFAULT_FRAMING) -> void:
	framing = ground_share if FRAMING_PITCH.has(ground_share) else DEFAULT_FRAMING
	angle = degrees if degrees in ANGLES else FRAMING_PITCH[framing]
	var pitch := deg_to_rad(angle)
	pitch_sin = sin(pitch)
	pitch_cos = cos(pitch)
	if framing != CURRENT_FRAMING:
		var wall_offset := CENTER_WALL_FOOT_Y - LOOK_AT.y
		var wall_view_y := VIEW.y * (1.0 - framing / 100.0)
		lens_center.y = wall_view_y - wall_offset * pitch_sin * size_at(Vector2(LOOK_AT.x, CENTER_WALL_FOOT_Y))
	# Keep the W5 start and the original figures' size in world units across framings.
	hero_start = _ground_from_ray((R2_HERO_FEET - R2_LENS_CENTER) / FOCAL_LENGTH, R2_PITCH_SIN, R2_PITCH_COS)
	var boss_reference := _ground_from_ray((R2_BOSS_FEET - R2_LENS_CENTER) / FOCAL_LENGTH, R2_PITCH_SIN, R2_PITCH_COS)
	boss_start = unproject(STAGE_BOSS_FEET)
	hero_anchor_scale = FOCAL_LENGTH / (DISTANCE - (hero_start.y - LOOK_AT.y) * R2_PITCH_COS)
	boss_anchor_scale = FOCAL_LENGTH / (DISTANCE - (boss_reference.y - LOOK_AT.y) * R2_PITCH_COS)

func point(world: Vector2, elevation := 0.0) -> Vector2:
	if managed_projection != null:
		return managed_projection.call("Project", world, elevation)
	var offset := world - LOOK_AT
	var depth := DISTANCE - offset.y * pitch_cos - elevation * pitch_sin
	var camera_plane := Vector2(offset.x, offset.y * pitch_sin - elevation * pitch_cos)
	return lens_center + camera_plane * (FOCAL_LENGTH / maxf(depth, DISTANCE * 0.1))

func unproject(view: Vector2) -> Vector2:
	if managed_projection != null:
		return managed_projection.call("Unproject", view)
	return _ground_from_ray((view - lens_center) / FOCAL_LENGTH, pitch_sin, pitch_cos)

static func _ground_from_ray(ray: Vector2, down: float, forward: float) -> Vector2:
	var y := ray.y * DISTANCE / maxf(0.001, down + ray.y * forward)
	return LOOK_AT + Vector2(ray.x * (DISTANCE - y * forward), y)

func size_at(world: Vector2) -> float:
	if managed_projection != null:
		return managed_projection.call("ScaleAt", world)
	return FOCAL_LENGTH / (DISTANCE - (world.y - LOOK_AT.y) * pitch_cos)

func direction(world: Vector2, heading: Vector2) -> Vector2:
	return (point(world + heading) - point(world)).normalized()

func fan(center: Vector2, radius: float, start: float, span: float, sides: int) -> PackedVector2Array:
	return PassCamera.fan(center, radius, start, span, sides, point)
