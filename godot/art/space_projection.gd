extends RefCounted
## Pinhole projection for a 2D stage. The ground remains in Battle coordinates.

const PassCamera := preload("res://art/pass_projection.gd")

const VIEW := Vector2(1600.0, 900.0)
const PITCH := deg_to_rad(30.0)
const PITCH_SIN := sin(PITCH)
const PITCH_COS := cos(PITCH)
const DISTANCE := 990.0
const FOCAL_LENGTH := 1170.0
const LOOK_AT := PassCamera.FIELD * 0.5
const LENS_CENTER := Vector2(800.0, 540.0)
const HERO_FEET := Vector2(0.36, 0.75) * VIEW
const BOSS_FEET := Vector2(0.76, 0.66) * VIEW

static func point(world: Vector2, elevation := 0.0) -> Vector2:
	var offset := world - LOOK_AT
	var depth := DISTANCE - offset.y * PITCH_COS - elevation * PITCH_SIN
	var camera_plane := Vector2(offset.x, offset.y * PITCH_SIN - elevation * PITCH_COS)
	return LENS_CENTER + camera_plane * (FOCAL_LENGTH / maxf(depth, DISTANCE * 0.1))

static func unproject(view: Vector2) -> Vector2:
	var ray := (view - LENS_CENTER) / FOCAL_LENGTH
	var y := ray.y * DISTANCE / (PITCH_SIN + ray.y * PITCH_COS)
	return LOOK_AT + Vector2(ray.x * (DISTANCE - y * PITCH_COS), y)

static func size_at(world: Vector2) -> float:
	return FOCAL_LENGTH / (DISTANCE - (world.y - LOOK_AT.y) * PITCH_COS)

static func direction(world: Vector2, heading: Vector2) -> Vector2:
	return (point(world + heading) - point(world)).normalized()

static func fan(center: Vector2, radius: float, start: float, span: float, sides: int) -> PackedVector2Array:
	return PassCamera.fan(center, radius, start, span, sides, point)
