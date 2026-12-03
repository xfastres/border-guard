extends Node2D
## A rear panorama, projected flagstone, editable scenery sprites and foreground occluders.

const Camera := preload("res://art/pass_projection.gd")
const MOON_FOG := Color("#8eacc7")
const AMBER := Color("#f3ae61")
const LAMP_RADIUS := 202.0
# The rock margins sit outside the original playable inset.
const RIM := [
	Vector2(-24, -24), Vector2(984, -24), Vector2(980, 72), Vector2(1001, 121),
	Vector2(983, 218), Vector2(1010, 314), Vector2(981, 420), Vector2(1001, 488),
	Vector2(988, 535), Vector2(1015, 602), Vector2(970, 633), Vector2(755, 617),
	Vector2(624, 634), Vector2(475, 613), Vector2(263, 630), Vector2(124, 621),
	Vector2(-22, 633), Vector2(-50, 594), Vector2(-32, 529), Vector2(-57, 466),
	Vector2(-30, 404), Vector2(-48, 340), Vector2(-23, 267), Vector2(-47, 177),
	Vector2(-20, 113), Vector2(-32, 56),
]

@onready var sky: Sprite2D = $Sky
@onready var floor_surface: Polygon2D = $Flagstone
@onready var lamps := [$Lights/West, $Lights/East, $Lights/Near] as Array[Node2D]
@onready var near_props: Node2D = $Foreground
@onready var platform_edge: Polygon2D = $PlatformEdge
var glow: Texture2D
var _time := 0.0
var _reduced := false
var _display_size := Vector2.ZERO
var _lamp_points := PackedVector2Array()

func _ready() -> void:
	var rim := PackedVector2Array()
	for point in RIM:
		rim.append(Camera.point(point))
	floor_surface.polygon = rim
	var fascia := PackedVector2Array()
	var uv := PackedVector2Array()
	for i in range(10, 17):
		fascia.append(rim[i])
		uv.append(Vector2(float(i - 10) * 159.0, 12.0))
	for i in range(16, 9, -1):
		fascia.append(rim[i] + Vector2((13.0 - i) * 6.0, 96.0 + 16.0 * sin(i * 1.7)))
		uv.append(Vector2(float(i - 10) * 159.0, 222.0))
	platform_edge.polygon = fascia
	platform_edge.uv = uv
	for lamp in lamps:
		_lamp_points.append(lamp.position)
	var stone: ShaderMaterial = floor_surface.material
	stone.set_shader_parameter("field_size", Camera.FIELD)
	stone.set_shader_parameter("camera_geometry", Vector4(Camera.GROUND_TOP, Camera.GROUND_HEIGHT, Camera.FAR, Camera.NEAR))
	stone.set_shader_parameter("west_lamp", _lamp_points[0] + Vector2(4.0, 39.0))
	stone.set_shader_parameter("east_lamp", _lamp_points[1] + Vector2(-13.0, 38.0))
	stone.set_shader_parameter("near_lamp", _lamp_points[2] + Vector2(-16.0, 44.0))

func lamp(index: int) -> Vector2:
	return _lamp_points[index]

func light_at(view_point: Vector2) -> Color:
	var cold := Color(0.76, 0.86, 1.0).lerp(Color(0.92, 0.96, 1.0),
		smoothstep(Camera.GROUND_TOP, Camera.GROUND_TOP + Camera.GROUND_HEIGHT, view_point.y))
	var warmth := 0.0
	for light in _lamp_points:
		var d := (view_point - light) * Vector2(1.0, 1.22)
		warmth = maxf(warmth, 1.0 - smoothstep(16.0, LAMP_RADIUS, d.length()))
	return cold.lerp(Color(1.18, 0.99, 0.78), warmth * 0.73)

func present(display_size: Vector2, origin: Vector2, zoom: float, subjects: PackedVector2Array,
		clock: float, delta: float, reduced: bool) -> void:
	position = origin
	scale = Vector2.ONE * zoom
	var viewport := display_size / zoom
	if display_size != _display_size:
		_display_size = display_size
		var texture_size := sky.texture.get_size()
		var cover := maxf(viewport.x / texture_size.x, viewport.y / texture_size.y) * 1.04
		sky.scale = Vector2.ONE * cover
		sky.position = Camera.CENTER
	_time = clock
	_reduced = reduced
	for sprite: Sprite2D in near_props.get_children():
		var alpha := 1.0
		var rect := sprite.get_transform() * sprite.get_rect()
		for feet in subjects:
			# Leave silhouettes readable when they pass behind a foreground prop.
			if rect.grow(14.0).intersects(Rect2(feet - Vector2(18.0, 94.0), Vector2(36.0, 98.0))):
				alpha = 0.23
				break
		sprite.self_modulate.a = move_toward(sprite.self_modulate.a, alpha, delta * 8.0)
	queue_redraw()

func _draw() -> void:
	if glow == null:
		return
	for i in _lamp_points.size():
		var position_on_stage := _lamp_points[i]
		var flicker := 0.89 if _reduced else 0.89 + sin(_time * 7.0 + i * 1.8) * 0.10
		_soft_light(position_on_stage, Vector2(143.0, 136.0), Color(AMBER, 0.25 * flicker))
		_soft_light(position_on_stage + Vector2(0.0, -47.0), Vector2(39.0, 38.0), Color(AMBER, 0.20 * flicker))
	if not _reduced:
		for i in 3:
			var x := fposmod(_time * (7.0 + i * 2.0) + 367.0 * i, 1490.0) - 250.0
			var y := 699.0 if i < 2 else 153.0
			_soft_light(Vector2(x, y), Vector2(615.0, 81.0 if i < 2 else 74.0), Color(MOON_FOG, 0.18))
		var bank := 18.0 * sin(_time * 0.22)
		_soft_light(Vector2(-31.0, 588.0 + bank), Vector2(245.0, 416.0), Color(MOON_FOG, 0.24))
		_soft_light(Vector2(1063.0, 424.0 - bank), Vector2(196.0, 338.0), Color(MOON_FOG, 0.26))

func _soft_light(center: Vector2, extent: Vector2, tint: Color) -> void:
	draw_texture_rect(glow, Rect2(center - extent * 0.5, extent), false, tint)
