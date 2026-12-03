extends "res://art/fortress/fortress_graybox.gd"
## Art pass for the same Stage 2 footprint and R3 projection.

const PAVERS := preload("res://assets/fortress/worn_pavers.png")
const FOG := Color("#647b80")
const NIGHT := Color("#263737")
const TILE_SIZE := Vector2(396.0, 342.0)
const CONTACTS := [
	[Vector2(-50, -125), Vector2(184, 53)],
	[Vector2(430, -49), Vector2(120, 50)],
	[Vector2(792, -44), Vector2(172, 46)],
	[Vector2(-276, -75), Vector2(267, 49)],
	[Vector2(1070, -130), Vector2(265, 67)],
]

var _floor := ArrayMesh.new()
var _contact_shades: Array[PackedVector2Array] = []

func _init(show_guides := false) -> void:
	super(show_guides, true)
	_build_floor()
	for contact: Array in CONTACTS:
		for layer in range(3):
			var ring := PackedVector2Array()
			var spread := 1.0 - layer * 0.21
			for i in range(20):
				ring.append(camera.point(contact[0] + Vector2.from_angle(TAU * i / 20.0) * contact[1] * spread))
			_contact_shades.append(ring)

func draw_stage(canvas: CanvasItem) -> void:
	var sky := PackedVector2Array([Vector2(-24, -24), Vector2(1624, -24),
		Vector2(1624, 300), Vector2(-24, 300)])
	canvas.draw_polygon(sky, PackedColorArray([NIGHT, NIGHT, FOG, FOG]))
	canvas.draw_mesh(_floor, PAVERS)
	for i in _contact_shades.size():
		canvas.draw_colored_polygon(_contact_shades[i], Color(0.035, 0.075, 0.08, 0.12 + (i % 3) * 0.08))
	_scenery.draw(canvas)
	if guides:
		_draw_guides(canvas)

func draw_occluded_hero(canvas: CanvasItem, world: Vector2, ratio: int) -> void:
	var foot := camera.point(world)
	var height := actor_height(world, ratio, false)
	var cross := foot - Vector2(0.0, height * 0.54)
	canvas.draw_arc(cross, height * 0.13, 0.0, TAU, 20, Color("#a9eee8", 0.63), 1.5, true)
	canvas.draw_line(foot - Vector2(10.0, 0.0), foot + Vector2(10.0, 0.0), Color("#c1fff0"), 2.0, true)

func draw_actor_shadow(canvas: CanvasItem, world: Vector2, radius: float, major: bool, falloff: Texture2D) -> void:
	var foot := camera.point(world)
	var projected_radius := radius * camera.size_at(world)
	var offset := camera.point(world + Vector2(0.76, -0.47) * radius) - foot
	var width := projected_radius * (2.85 if major else 1.6)
	var depth := projected_radius * (0.70 if major else 0.54)
	var soft := Vector2(width, depth)
	canvas.draw_texture_rect(falloff, Rect2(foot + offset - soft * 0.5, soft), false, Color(0.04, 0.06, 0.07, 0.47))
	var contact := Vector2(width * 0.83, depth * 0.79)
	canvas.draw_texture_rect(falloff, Rect2(foot - contact * 0.5, contact), false, Color(0.02, 0.034, 0.04, 0.64))

func _build_floor() -> void:
	# The grid carries perspective-correct paver scale across the visible ground.
	# It is built once from the same inverse projection as cursor movement.
	var positions := PackedVector2Array()
	var uv := PackedVector2Array()
	var colors := PackedColorArray()
	var indices := PackedInt32Array()
	const COLUMNS := 24
	const ROWS := 32
	for y in range(ROWS + 1):
		for x in range(COLUMNS + 1):
			var point := Vector2(lerpf(-26.0, Camera.VIEW.x + 26.0, float(x) / COLUMNS),
				lerpf(204.0, Camera.VIEW.y + 26.0, float(y) / ROWS))
			var world := camera.unproject(point)
			positions.append(point)
			uv.append(world / TILE_SIZE)
			var light := exp(-pow((world.x - 100.0) / 680.0, 2.0) - pow((world.y - 110.0) / 720.0, 2.0))
			var perimeter := smoothstep(340.0, 1100.0, absf(world.x - 480.0))
			var paint := Color("#547276").lerp(Color("#a9a596"), light * 0.78)
			colors.append(paint.darkened(0.11 + perimeter * 0.22 + smoothstep(415.0, 690.0, world.y) * 0.18))
			if x < COLUMNS and y < ROWS:
				var a := y * (COLUMNS + 1) + x
				var b := a + COLUMNS + 1
				indices.append_array(PackedInt32Array([a, a + 1, b, a + 1, b + 1, b]))
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = positions
	arrays[Mesh.ARRAY_TEX_UV] = uv
	arrays[Mesh.ARRAY_COLOR] = colors
	arrays[Mesh.ARRAY_INDEX] = indices
	_floor.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays, [], {}, Mesh.ARRAY_FLAG_USE_2D_VERTICES)
