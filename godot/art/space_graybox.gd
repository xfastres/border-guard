extends RefCounted
## Untextured battlefield geometry and foot-anchored block figures.

const Camera := preload("res://art/space_projection.gd")
const Battle := preload("res://combat/battle.gd")

const SKY := Color("#49515b")
const STONE := Color("#74797c")
const GRID := Color("#a2adb1")
const HERO := Color("#a8cdcc")
const ENEMY := Color("#969c97")
const BOSS := Color("#b28576")
const OCCLUDED_EDGE := Color("#c1fff0")
const HERO_CONTACT := 0.75 * Battle.UNIT
const RATIOS := [20, 22, 25]
const DEFAULT_RATIO := 22
const GROUND := Rect2(-3200, -2180, 7360, 3030)
const FAR_GROUND := Color("#606970")
const NEAR_GROUND := Color("#697277")

const PARTS := [
	Rect2(-0.171, -0.44, 0.129, 0.44), Rect2(0.030, -0.44, 0.129, 0.44),
	Rect2(-0.263, -0.708, 0.096, 0.36), Rect2(0.167, -0.708, 0.096, 0.36),
	Rect2(-0.174, -0.756, 0.348, 0.356), Rect2(-0.103, -1.0, 0.206, 0.20),
]
const LIMB_SHADES := [0.32, 0.23, 0.24, 0.15, 0.0, 0.0]
const TORSO := 4
const HEAD := 5
const SIDE_SHADE := 0.24
const TOP_LIGHT := 0.14

var camera: Camera
var guides: bool

func _init(pitch := 0, show_guides := false, framing := Camera.DEFAULT_FRAMING) -> void:
	camera = Camera.new(pitch, framing)
	guides = show_guides

func actor_height(world: Vector2, hero_ratio: int, major: bool) -> float:
	var scale_at_feet := camera.size_at(world)
	if hero_ratio > 0:
		return Camera.VIEW.y * hero_ratio / 100.0 * scale_at_feet / camera.hero_anchor_scale
	if major:
		return Camera.VIEW.y * 0.40 * scale_at_feet / camera.boss_anchor_scale
	return 105.0 * scale_at_feet / camera.size_at(Camera.LOOK_AT)

func draw_stage(canvas: CanvasItem) -> void:
	canvas.draw_rect(Rect2(Vector2.ZERO, Camera.VIEW).grow(24.0), SKY)
	var corners := _surface(GROUND, 0.0)
	canvas.draw_polygon(corners, PackedColorArray([FAR_GROUND, FAR_GROUND, NEAR_GROUND, NEAR_GROUND]))

	_ridge(canvas, -1450.0, [
		Vector2(-2500, 330), Vector2(-1180, 538), Vector2(-690, 358), Vector2(-240, 575),
		Vector2(150, 331), Vector2(554, 398), Vector2(1010, 304), Vector2(1620, 484),
		Vector2(2260, 363), Vector2(3490, 559)
	], Color("#535d66"))
	_pavilion(canvas, Vector2(1180, -1170), 155.0, Color("#5b636a"))
	_ridge(canvas, -790.0, [
		Vector2(-1900, 269), Vector2(-870, 397), Vector2(-550, 281), Vector2(-237, 318),
		Vector2(76, 143), Vector2(477, 203), Vector2(746, 127), Vector2(1200, 233),
		Vector2(1520, 181), Vector2(2410, 357)
	], Color("#5d666d"))
	_pavilion(canvas, Vector2(888, -723), 146.0, Color("#62696e"))
	_pavilion(canvas, Vector2(1367, -659), 124.0, Color("#61696f"))
	_ridge(canvas, -475.0, [
		Vector2(-1310, 60), Vector2(-340, 91), Vector2(250, 68), Vector2(533, 107),
		Vector2(892, 83), Vector2(1284, 111), Vector2(1690, 92), Vector2(2150, 119)
	], Color("#626a71"))

	_draw_ramparts(canvas)
	if guides:
		_draw_guides(canvas)

func _ridge(canvas: CanvasItem, depth: float, peaks: Array[Vector2], color: Color) -> void:
	var ridge := PackedVector2Array()
	ridge.append(camera.point(Vector2(peaks.front().x, depth)))
	for peak in peaks:
		ridge.append(camera.point(Vector2(peak.x, depth), peak.y))
	ridge.append(camera.point(Vector2(peaks.back().x, depth)))
	canvas.draw_colored_polygon(ridge, color)

func _pavilion(canvas: CanvasItem, middle: Vector2, height: float, tint: Color) -> void:
	var base := Rect2(middle - Vector2(50, 32), Vector2(100, 64))
	_box(canvas, base, 0.0, height, tint)
	_box(canvas, base.grow(19), height, height + 17.0, tint.lightened(0.06))
	_box(canvas, base.grow(-13), height + 17.0, height + 40.0, tint)
	_box(canvas, base.grow(-25), height + 40.0, height + 52.0, tint.lightened(0.05))

func _draw_ramparts(canvas: CanvasItem) -> void:
	# The tower sits behind the returned wall. The steps and footings end outside the combat field.
	var tower := STONE.darkened(0.06)
	_box(canvas, Rect2(1007, -419, 145, 124), 0.0, 150.0, tower)
	_box(canvas, Rect2(990, -436, 179, 145), 150.0, 173.0, tower.lightened(0.07))
	_box(canvas, Rect2(1026, -418, 106, 104), 173.0, 204.0, tower)
	_box(canvas, Rect2(1010, -429, 138, 125), 204.0, 222.0, tower.lightened(0.07))
	_box(canvas, Rect2(828, -367, 790, 119), 0.0, 101.0, STONE.darkened(0.11))
	for x in range(849, 1540, 83):
		_box(canvas, Rect2(x, -284, 28, 36), 101.0, 123.0, tower)

	_box(canvas, Rect2(790, -264, 49, 117), 0.0, 102.0, STONE.darkened(0.08))
	_box(canvas, Rect2(507, Camera.CENTER_WALL_FOOT_Y - 111.0, 312, 111), 0.0, 104.0, STONE)
	for x in range(520, 808, 68):
		_box(canvas, Rect2(x, Camera.CENTER_WALL_FOOT_Y - 37.0, 28, 37), 104.0, 125.0, STONE.lightened(0.03))
	_box(canvas, Rect2(-590, -232, 687, 123), 0.0, 107.0, STONE.darkened(0.06))
	for x in range(-500, 91, 79):
		_box(canvas, Rect2(x, -146, 29, 37), 107.0, 130.0, STONE)

	_box(canvas, Rect2(318, -340, 187, 65), 0.0, 72.0, STONE.darkened(0.04))
	for step in range(7, -1, -1):
		var front := -40.0 - step * 29.5
		_box(canvas, Rect2(326, front - 29.5, 170, 29.5), 0.0, 9.0 * (step + 1), STONE.lightened(0.06))
	for step in range(3, -1, -1):
		var front := -85.0 - step * 26.0
		_box(canvas, Rect2(102, front - 26.0, 169, 26), 0.0, 8.5 * (step + 1), STONE)
	for x in [102.0, 240.0]:
		_box(canvas, Rect2(x - 6.0, -213, 43, 53), 0.0, 49.0, STONE.darkened(0.07))
		_box(canvas, Rect2(x, -211, 29, 44), 49.0, 207.0, STONE.lightened(0.10))
	_box(canvas, Rect2(86, -221, 203, 62), 193.0, 224.0, STONE.lightened(0.06))
	_box(canvas, Rect2(68, -231, 240, 83), 224.0, 243.0, STONE)
	_box(canvas, Rect2(96, -221, 183, 63), 243.0, 261.0, STONE.lightened(0.04))

func _draw_guides(canvas: CanvasItem) -> void:
	for x in range(0, int(Battle.SIZE.x) + 1, 120):
		_ground_line(canvas, Vector2(x, 0), Vector2(x, Battle.SIZE.y), Color(GRID, 0.46))
	for y in range(0, int(Battle.SIZE.y) + 1, 100):
		_ground_line(canvas, Vector2(0, y), Vector2(Battle.SIZE.x, y), Color(GRID, 0.46))
	var border := _surface(Rect2(Vector2.ZERO, Battle.SIZE), 0.0)
	border.append(border[0])
	canvas.draw_polyline(border, Color(GRID, 0.88), 1.7, true)

func _ground_line(canvas: CanvasItem, a: Vector2, b: Vector2, tint: Color) -> void:
	canvas.draw_line(camera.point(a), camera.point(b), tint, 1.25, true)

func _surface(footprint: Rect2, elevation: float) -> PackedVector2Array:
	var nw := footprint.position
	var ne := Vector2(footprint.end.x, footprint.position.y)
	var se := footprint.end
	var sw := Vector2(footprint.position.x, footprint.end.y)
	return PackedVector2Array([camera.point(nw, elevation), camera.point(ne, elevation),
		camera.point(se, elevation), camera.point(sw, elevation)])

func _box(canvas: CanvasItem, footprint: Rect2, low: float, high: float, tint: Color) -> void:
	var base := _surface(footprint, low)
	var top := _surface(footprint, high)
	_quad(canvas, top[3], top[2], base[2], base[3], tint.darkened(0.21))
	if footprint.end.x <= Camera.LOOK_AT.x:
		_quad(canvas, top[2], top[1], base[1], base[2], tint.darkened(0.31))
	elif footprint.position.x >= Camera.LOOK_AT.x:
		_quad(canvas, top[0], top[3], base[3], base[0], tint.darkened(0.31))
	canvas.draw_colored_polygon(top, tint)

func draw_contact(canvas: CanvasItem, world: Vector2, radius: float, tint: Color) -> void:
	var rim := camera.fan(world, radius, 0.0, TAU, 24)
	canvas.draw_colored_polygon(rim.slice(0, rim.size() - 1), Color("#323a40", 0.66))
	if guides:
		canvas.draw_polyline(rim, Color(tint, 0.75), 1.3, true)

func _body_depth(foot: Vector2, height: float) -> Vector2:
	var lateral := (camera.lens_center.x - foot.x) / Camera.VIEW.x
	return Vector2(height * (0.075 + lateral * 0.10), -height * (0.20 * camera.pitch_sin))

func _part_at(index: int, foot: Vector2, height: float, width: float, depth: Vector2) -> Rect2:
	var part: Rect2 = PARTS[index]
	var scale := Vector2(height * width, height)
	var front := Rect2(foot + part.position * scale, part.size * scale)
	if index == HEAD:
		front.position.y -= depth.y
	return front

static func part_color(tint: Color, part: int) -> Color:
	return tint.lightened(0.105) if part == HEAD else tint.darkened(LIMB_SHADES[part])

func draw_actor(canvas: CanvasItem, world: Vector2, hero_ratio: int, major: bool) -> void:
	var height := actor_height(world, hero_ratio, major)
	var foot := camera.point(world)
	var tint := BOSS if major else (HERO if hero_ratio > 0 else ENEMY)
	var width := 1.15 if major else 1.0
	var depth := _body_depth(foot, height)
	for i in PARTS.size():
		var step := depth if i == TORSO else depth * 0.61
		var front := _part_at(i, foot, height, width, step)
		var paint := part_color(tint, i)
		var tr := Vector2(front.end.x, front.position.y)
		var bl := Vector2(front.position.x, front.end.y)
		_quad(canvas, tr, tr + step, front.end + step, front.end, paint.darkened(SIDE_SHADE))
		_quad(canvas, front.position, front.position + step, tr + step, tr, paint.lightened(TOP_LIGHT))
		_quad(canvas, front.position, tr, front.end, bl, paint)

func hero_core(world: Vector2, ratio: int) -> Rect2:
	var height := actor_height(world, ratio, false)
	var foot := camera.point(world)
	return Rect2(foot + Vector2(-0.17, -0.94) * height, Vector2(0.34, 0.52) * height)

func occludes(core: Rect2, world: Vector2, major: bool) -> bool:
	var foot := camera.point(world)
	var height := actor_height(world, 0, major)
	var half_width := height * (0.302 if major else 0.263)
	var screen_body := Rect2(foot - Vector2(half_width, height),
		Vector2(half_width * 2.0 + _body_depth(foot, height).x, height))
	return core.intersection(screen_body).get_area() > core.get_area() * 0.23

func draw_occluded_hero(canvas: CanvasItem, world: Vector2, ratio: int) -> void:
	var foot := camera.point(world)
	var height := actor_height(world, ratio, false)
	var depth := _body_depth(foot, height)
	for part in [HEAD, TORSO]:
		var front := _part_at(part, foot, height, 1.0, depth * 0.61)
		canvas.draw_rect(front, OCCLUDED_EDGE, false, 2.0)
	canvas.draw_line(foot - Vector2(9.0, 0.0), foot + Vector2(9.0, 0.0), OCCLUDED_EDGE, 2.0, true)

func _quad(canvas: CanvasItem, a: Vector2, b: Vector2, c: Vector2, d: Vector2, tint: Color) -> void:
	canvas.draw_colored_polygon(PackedVector2Array([a, b, c, d]), tint)
