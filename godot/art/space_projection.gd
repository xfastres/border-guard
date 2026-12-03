extends RefCounted
## Pinhole projection for a 2D stage. The ground remains in Battle coordinates.

const PassCamera := preload("res://art/pass_projection.gd")

const VIEW := Vector2(1600.0, 900.0)
const ANGLES := [25, 30, 35]
const DEFAULT_ANGLE := 25
const DISTANCE := 1050.0
const FOCAL_LENGTH := 1240.0
const LOOK_AT := PassCamera.FIELD * 0.5
const LENS_CENTER := Vector2(800.0, 546.0)
const HERO_FEET := Vector2(0.35, 0.75) * VIEW
const BOSS_FEET := Vector2(0.78, 0.67) * VIEW

var angle: int
var pitch_sin: float
var pitch_cos: float
var hero_start: Vector2
var boss_start: Vector2
var hero_anchor_scale: float
var boss_anchor_scale: float

func _init(degrees := DEFAULT_ANGLE) -> void:
	angle = degrees if degrees in ANGLES else DEFAULT_ANGLE
	var pitch := deg_to_rad(angle)
	pitch_sin = sin(pitch)
	pitch_cos = cos(pitch)
	hero_start = unproject(HERO_FEET)
	boss_start = unproject(BOSS_FEET)
	hero_anchor_scale = size_at(hero_start)
	boss_anchor_scale = size_at(boss_start)

func point(world: Vector2, elevation := 0.0) -> Vector2:
	var offset := world - LOOK_AT
	var depth := DISTANCE - offset.y * pitch_cos - elevation * pitch_sin
	var camera_plane := Vector2(offset.x, offset.y * pitch_sin - elevation * pitch_cos)
	return LENS_CENTER + camera_plane * (FOCAL_LENGTH / maxf(depth, DISTANCE * 0.1))

func unproject(view: Vector2) -> Vector2:
	var ray := (view - LENS_CENTER) / FOCAL_LENGTH
	var y := ray.y * DISTANCE / maxf(0.001, pitch_sin + ray.y * pitch_cos)
	return LOOK_AT + Vector2(ray.x * (DISTANCE - y * pitch_cos), y)

func size_at(world: Vector2) -> float:
	return FOCAL_LENGTH / (DISTANCE - (world.y - LOOK_AT.y) * pitch_cos)

func direction(world: Vector2, heading: Vector2) -> Vector2:
	return (point(world + heading) - point(world)).normalized()

func fan(center: Vector2, radius: float, start: float, span: float, sides: int) -> PackedVector2Array:
	return PassCamera.fan(center, radius, start, span, sides, point)
