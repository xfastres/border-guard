extends Control
## Connects the north edge of one arena to the south edge of the next.

signal arrived(next_position: Vector2)

const Battle := preload("res://combat/battle.gd")
const Camera := preload("res://art/space_projection.gd")
const Actors := preload("res://art/visual_slice_art.gd")
const PAVERS := preload("res://assets/fortress/worn_pavers.png")
const LENGTH := 320.0
const HALF_WIDTH := 83.0
const ARRIVAL_DEPTH := 46.0
const DOOR_TIME := 0.60
const CENTER := Battle.SIZE.x * 0.5

var feet := Vector2.ZERO
var speed := 0.0
var entered := false
var gate_closed := false
var _door_left := DOOR_TIME
var _delivered := false
var _direction := Vector2.ZERO
var _left := false
var _camera := Camera.new()

func open(from_position: Vector2, move_speed: float) -> void:
	feet = from_position
	speed = move_speed
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	queue_redraw()

func advance(delta: float, direction: Vector2) -> void:
	if _delivered:
		return
	_direction = direction.limit_length()
	if not is_zero_approx(_direction.x):
		_left = _direction.x < 0.0
	if gate_closed:
		_door_left -= delta
		if _door_left <= 0.0:
			_delivered = true
			arrived.emit(Vector2(feet.x, Battle.SIZE.y + feet.y + LENGTH))
		return
	var next := feet + _direction * speed * delta
	if next.y < 0.0 and not entered and absf(next.x - CENTER) > HALF_WIDTH:
		next.y = 0.0
	if next.y < 0.0:
		entered = true
	if entered:
		next.x = clampf(next.x, CENTER - HALF_WIDTH, CENTER + HALF_WIDTH)
		next.y = minf(next.y, 0.0)
	else:
		next = next.clamp(Vector2.ZERO, Battle.SIZE)
	if next.y <= -LENGTH - ARRIVAL_DEPTH:
		next.y = -LENGTH - ARRIVAL_DEPTH
		gate_closed = true
	feet = next
	queue_redraw()

func _draw() -> void:
	draw_rect(Rect2(Vector2.ZERO, size), Color("#263637"))
	var scale_factor := minf(size.x / Camera.VIEW.x, size.y / Camera.VIEW.y)
	if scale_factor <= 0.0:
		return
	var origin := (size - Camera.VIEW * scale_factor) * 0.5
	draw_set_transform(origin, 0.0, Vector2.ONE * scale_factor)
	var left := CENTER - HALF_WIDTH - 12.0
	var right := CENTER + HALF_WIDTH + 12.0
	_ground(Rect2(0.0, 0.0, Battle.SIZE.x, Battle.SIZE.y + 140.0), Color("#788f87"))
	_ground(Rect2(left, -LENGTH, right - left, LENGTH), Color("#a2a098"))
	_ground(Rect2(0.0, -LENGTH - Battle.SIZE.y, Battle.SIZE.x, Battle.SIZE.y), Color("#85908d"))
	_wall(Rect2(left - 16.0, -LENGTH, 16.0, LENGTH), 31.0)
	_wall(Rect2(right, -LENGTH, 16.0, LENGTH), 31.0)
	_wall(Rect2(0.0, -25.0, left, 25.0), 59.0)
	_wall(Rect2(right, -25.0, Battle.SIZE.x - right, 25.0), 59.0)
	_draw_gate(left, right)
	var foot := _point(feet)
	var pose := "idle" if _direction.is_zero_approx() or gate_closed else "move"
	var frame := Actors.frame(pose, _left)
	draw_set_transform(origin + foot * scale_factor, 0.0, Vector2(scale_factor * 1.9, scale_factor * 0.65))
	draw_circle(Vector2.ZERO, 17.0, Color(0.025, 0.045, 0.05, 0.59), true, -1, true)
	var actor_scale := scale_factor * 150.0 / float(frame.anchor.y)
	var stretch := Vector2(-actor_scale if frame.mirror else actor_scale, actor_scale)
	var top_left := origin + foot * scale_factor - Vector2(frame.anchor) * stretch
	draw_set_transform(top_left, 0.0, stretch)
	draw_texture_rect_region(frame.texture, Rect2(Vector2.ZERO, frame.rect.size), frame.rect)

func _point(world: Vector2, height := 0.0) -> Vector2:
	return _camera.point(world - feet + Vector2(CENTER, 425.0), height)

func _corners(rect: Rect2, height: float) -> PackedVector2Array:
	return PackedVector2Array([_point(rect.position, height),
		_point(Vector2(rect.end.x, rect.position.y), height),
		_point(rect.end, height), _point(Vector2(rect.position.x, rect.end.y), height)])

func _ground(rect: Rect2, paint: Color) -> void:
	# Clip the floor in world space before perspective projection.
	var visible := rect.intersection(Rect2(feet - Vector2(1200.0, 1300.0), Vector2(2400.0, 1580.0)))
	if not visible.has_area():
		return
	var step := 50.0
	var y := visible.position.y
	while y < visible.end.y:
		var strip := Rect2(visible.position.x, y, visible.size.x, minf(step, visible.end.y - y))
		var uv := PackedVector2Array([strip.position, Vector2(strip.end.x, strip.position.y),
			strip.end, Vector2(strip.position.x, strip.end.y)])
		for i in uv.size():
			uv[i] /= Vector2(396.0, 342.0)
		draw_polygon(_corners(strip, 0.0), PackedColorArray([paint, paint, paint, paint]), uv, PAVERS)
		y += step

func _wall(rect: Rect2, height: float) -> void:
	var base := _corners(rect, 0.0)
	var top := _corners(rect, height)
	draw_colored_polygon(PackedVector2Array([top[3], top[2], base[2], base[3]]), Color("#39464a"))
	if rect.get_center().x < feet.x:
		draw_colored_polygon(PackedVector2Array([top[1], top[2], base[2], base[1]]), Color("#485758"))
	else:
		draw_colored_polygon(PackedVector2Array([top[0], top[3], base[3], base[0]]), Color("#485758"))
	draw_colored_polygon(top, Color("#696e68"))

func _draw_gate(left: float, right: float) -> void:
	if absf(feet.y + LENGTH) > 455.0:
		return
	var left_post := Rect2(left - 15.0, -LENGTH - 15.0, 28.0, 24.0)
	var right_post := Rect2(right - 13.0, -LENGTH - 15.0, 28.0, 24.0)
	_wall(left_post, 111.0)
	_wall(right_post, 111.0)
	var roof := Rect2(left - 23.0, -LENGTH - 26.0, right - left + 46.0, 45.0)
	draw_colored_polygon(_corners(roof, 121.0), Color("#547678"))
	if gate_closed:
		var door := Rect2(left + 13.0, -LENGTH - 7.0, right - left - 26.0, 12.0)
		_wall(door, 103.0)
