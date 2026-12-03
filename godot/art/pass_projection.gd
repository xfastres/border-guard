extends RefCounted
## Slanted 2D camera. Battle positions stay on the original 960 × 600 plane.

const FIELD := Vector2(960.0, 600.0)
const VIEW := Vector2(1240.0, 766.0)
const CENTER := Vector2(480.0, 374.0)
const GROUND_TOP := 164.0
const GROUND_HEIGHT := 494.0
const FAR := 1.28
const NEAR := 0.83

static func depth(y: float) -> float:
	return lerpf(FAR, NEAR, y / FIELD.y)

static func point(world: Vector2) -> Vector2:
	var t := world.y / FIELD.y
	var d := depth(world.y)
	return Vector2(CENTER.x + (world.x - CENTER.x) / d,
		GROUND_TOP + GROUND_HEIGHT * t * NEAR / d)

static func unproject(view: Vector2) -> Vector2:
	var ratio := (view.y - GROUND_TOP) / GROUND_HEIGHT
	var t := ratio * FAR / maxf(0.01, NEAR + ratio * (FAR - NEAR))
	var y := t * FIELD.y
	return Vector2(CENTER.x + (view.x - CENTER.x) * depth(y), y)

static func size_at(world: Vector2) -> float:
	return 1.0 / depth(world.y)

static func direction(world: Vector2, heading: Vector2) -> Vector2:
	return (point(world + heading) - point(world)).normalized()

static func fan(center: Vector2, radius: float, start: float, span: float, sides: int,
		project := Callable()) -> PackedVector2Array:
	var arc := PackedVector2Array()
	arc.resize(sides + 1)
	if not project.is_valid():
		project = point
	for i in range(sides + 1):
		var angle := start + span * float(i) / sides
		arc[i] = project.call(center + Vector2.from_angle(angle) * radius)
	return arc
