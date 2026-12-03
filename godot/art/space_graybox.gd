extends RefCounted
## Flat geometry for reviewing framing, relative scale and ground contact.

const Camera := preload("res://art/space_projection.gd")
const Battle := preload("res://combat/battle.gd")

const SKY := Color("#323940")
const FAR_RIDGE := Color("#3c454d")
const NEAR_RIDGE := Color("#454e56")
const STONE := Color("#626a70")
const FLOOR := Color("#565f65")
const GRID := Color("#748088")
const HERO := Color("#b5d5d5")
const ENEMY := Color("#929d9c")
const BOSS := Color("#a87970")
const HERO_CONTACT := 0.75 * Battle.UNIT

static func hero_start() -> Vector2:
	return Camera.unproject(Camera.HERO_FEET)

static func actor_height(world: Vector2, hero_ratio: int, major: bool) -> float:
	if hero_ratio > 0:
		return Camera.VIEW.y * hero_ratio / 100.0 * Camera.size_at(world) / Camera.size_at(hero_start())
	if major:
		return Camera.VIEW.y * 0.40 * Camera.size_at(world) / Camera.size_at(Camera.unproject(Camera.BOSS_FEET))
	return 100.0 * Camera.size_at(world) / Camera.size_at(Camera.LOOK_AT)

static func draw_stage(canvas: CanvasItem) -> void:
	canvas.draw_rect(Rect2(Vector2.ZERO, Camera.VIEW).grow(24.0), SKY)
	_polygon(canvas, [Vector2(0, 212), Vector2(163, 158), Vector2(239, 188), Vector2(412, 108),
		Vector2(580, 226), Vector2(732, 175), Vector2(921, 244), Vector2(1114, 159),
		Vector2(1260, 197), Vector2(1416, 125), Vector2(1600, 219), Vector2(1600, 528),
		Vector2(0, 528)], FAR_RIDGE)
	_polygon(canvas, [Vector2(0, 273), Vector2(166, 254), Vector2(252, 299), Vector2(385, 246),
		Vector2(535, 361), Vector2(807, 294), Vector2(995, 348), Vector2(1177, 255),
		Vector2(1323, 318), Vector2(1491, 238), Vector2(1600, 270), Vector2(1600, 547),
		Vector2(0, 547)], NEAR_RIDGE)
	# The fascia makes the lower edge of the court read as a raised platform.
	_box(canvas, Rect2(Vector2.ZERO, Battle.SIZE), -140.0, 0.0, FLOOR)
	var width: float = Battle.SIZE.x
	var depth: float = Battle.SIZE.y
	for x in range(0, int(width) + 1, 120):
		_ground_line(canvas, Vector2(x, 0), Vector2(x, depth))
	for y in range(0, int(depth) + 1, 100):
		_ground_line(canvas, Vector2(0, y), Vector2(width, y))
	_draw_ramparts(canvas)

static func _draw_ramparts(canvas: CanvasItem) -> void:
	# Raised footprints end before the original walkable inset.
	_box(canvas, Rect2(-150, -60, 252, 58), 0.0, 106.0, STONE.darkened(0.15))
	_box(canvas, Rect2(331, -65, 316, 63), 0.0, 99.0, STONE.darkened(0.10))
	_box(canvas, Rect2(647, -75, 386, 65), 0.0, 79.0, STONE.darkened(0.18))
	for x in [-116, -57, 2, 61, 356, 420, 484, 548, 612]:
		var lip: float = 106.0 if x < 100 else 99.0
		_box(canvas, Rect2(x, -28, 23, 26), lip, lip + 23.0, STONE)
	for step in range(3, -1, -1):
		var y := 17.0 - step * 23.0
		_box(canvas, Rect2(124, y - 24.0, 180, 24), 0.0, 7.0 * (step + 1), STONE.lightened(0.06))
	for x in [125.0, 273.0]:
		_box(canvas, Rect2(x - 5.0, -43, 39, 53), 0.0, 35.0, STONE.darkened(0.10))
		_box(canvas, Rect2(x, -46, 29, 46), 35.0, 223.0, STONE.lightened(0.08))
	_box(canvas, Rect2(108, -57, 211, 60), 210.0, 239.0, STONE.lightened(0.04))
	_box(canvas, Rect2(94, -68, 238, 76), 239.0, 254.0, STONE)
	_box(canvas, Rect2(126, -60, 174, 62), 254.0, 269.0, STONE)

static func draw_foreground(canvas: CanvasItem) -> void:
	# These shoulders sit outside the pathable court and mask its two lower corners.
	var foreground := STONE.darkened(0.39)
	_box(canvas, Rect2(-93, 541, 109, 118), -15.0, 83.0, foreground)
	_box(canvas, Rect2(-78, 559, 95, 94), 83.0, 104.0, foreground)
	_box(canvas, Rect2(944, 557, 108, 102), -18.0, 105.0, foreground)
	_box(canvas, Rect2(944, 573, 94, 88), 105.0, 122.0, foreground)

static func draw_contact(canvas: CanvasItem, world: Vector2, radius: float, tint: Color) -> void:
	var rim := Camera.fan(world, radius, 0.0, TAU, 24)
	canvas.draw_colored_polygon(rim.slice(0, rim.size() - 1), Color("#282e32"))
	canvas.draw_polyline(rim, Color(tint, 0.66), 1.3, true)

static func draw_actor(canvas: CanvasItem, world: Vector2, hero_ratio: int, major: bool) -> void:
	var height := actor_height(world, hero_ratio, major)
	var foot := Camera.point(world)
	var tint := BOSS if major else (HERO if hero_ratio > 0 else ENEMY)
	var width := 1.19 if major else 1.0
	var left_leg := Rect2(-0.17 * width, -0.43, 0.13 * width, 0.43)
	var right_leg := Rect2(0.03 * width, -0.43, 0.13 * width, 0.43)
	_block(canvas, foot, height, left_leg, tint.darkened(0.34))
	_block(canvas, foot, height, right_leg, tint.darkened(0.22))
	_block(canvas, foot, height, Rect2(-0.28 * width, -0.72, 0.11 * width, 0.37), tint.darkened(0.20))
	_block(canvas, foot, height, Rect2(0.17 * width, -0.72, 0.11 * width, 0.37), tint.darkened(0.12))
	_block(canvas, foot, height, Rect2(-0.18 * width, -0.76, 0.36 * width, 0.36), tint)
	_block(canvas, foot, height, Rect2(-0.115 * width, -1.0, 0.23 * width, 0.24), tint.lightened(0.17))

static func _block(canvas: CanvasItem, foot: Vector2, height: float, parts: Rect2, tint: Color) -> void:
	var face := Rect2(foot + parts.position * height, parts.size * height)
	canvas.draw_rect(face, tint)
	var side := face.size.x * 0.29
	canvas.draw_rect(Rect2(face.end.x - side, face.position.y, side, face.size.y), tint.darkened(0.19))
	var top := minf(face.size.y, height * 0.024)
	canvas.draw_rect(Rect2(face.position, Vector2(face.size.x - side, top)), tint.lightened(0.13))

static func _ground_line(canvas: CanvasItem, a: Vector2, b: Vector2) -> void:
	canvas.draw_line(Camera.point(a), Camera.point(b), Color(GRID, 0.47), 1.2, true)

static func _box(canvas: CanvasItem, footprint: Rect2, low: float, high: float, tint: Color) -> void:
	var northwest := footprint.position
	var northeast := Vector2(footprint.end.x, footprint.position.y)
	var southeast := footprint.end
	var southwest := Vector2(footprint.position.x, footprint.end.y)
	var roof := [Camera.point(northwest, high), Camera.point(northeast, high),
		Camera.point(southeast, high), Camera.point(southwest, high)]
	var front := [roof[3], roof[2], Camera.point(southeast, low), Camera.point(southwest, low)]
	_polygon(canvas, front, tint.darkened(0.23))
	if footprint.end.x <= Camera.LOOK_AT.x:
		_polygon(canvas, [roof[2], roof[1], Camera.point(northeast, low), front[2]], tint.darkened(0.36))
	elif footprint.position.x >= Camera.LOOK_AT.x:
		_polygon(canvas, [roof[0], roof[3], front[3], Camera.point(northwest, low)], tint.darkened(0.36))
	_polygon(canvas, roof, tint)

static func _polygon(canvas: CanvasItem, vertices: Array, tint: Color) -> void:
	canvas.draw_colored_polygon(PackedVector2Array(vertices), tint)
