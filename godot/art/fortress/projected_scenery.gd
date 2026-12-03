extends RefCounted
## Projects static editor meshes into the original 2D battlefield canvas.

const Camera := preload("res://art/space_projection.gd")
const LIGHT := Vector3(-0.40, 0.85, 0.34)
const MATERIAL_TILE := preload("res://assets/fortress/worn_pavers.png")

class Face:
	var depth: float
	var points: PackedVector2Array
	var paint: Color
	var uv: PackedVector2Array
	var bounds: Rect2
	var inverse_plane: Vector3

var _mesh: ArrayMesh

var _painted: bool

func _init(layout: Node3D, camera: Camera, painted := false) -> void:
	_painted = painted
	var faces: Array[Face] = []
	_collect(layout, Transform3D.IDENTITY, camera, faces)
	faces.sort_custom(func(a: Face, b: Face) -> bool: return a.depth > b.depth)
	# Compile one canvas mesh. The camera is fixed, so drawing never rebuilds the geometry.
	var positions := PackedVector2Array()
	var colors := PackedColorArray()
	var texcoords := PackedVector2Array()
	for index in _paint_order(faces):
		var face := faces[index]
		positions.append_array(face.points)
		if _painted:
			texcoords.append_array(face.uv)
		for _corner in 3:
			colors.append(face.paint)
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = positions
	arrays[Mesh.ARRAY_COLOR] = colors
	if _painted:
		arrays[Mesh.ARRAY_TEX_UV] = texcoords
	_mesh = ArrayMesh.new()
	_mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays, [], {}, Mesh.ARRAY_FLAG_USE_2D_VERTICES)

func draw(canvas: CanvasItem) -> void:
	canvas.draw_mesh(_mesh, MATERIAL_TILE if _painted else null)

func _paint_order(faces: Array[Face]) -> Array[int]:
	var nearer: Array[Array] = []
	var waiting := PackedInt32Array()
	waiting.resize(faces.size())
	for _index in faces.size():
		nearer.append([])
	for left in faces.size():
		var a := faces[left]
		for right in range(left + 1, faces.size()):
			var b := faces[right]
			if not a.bounds.intersects(b.bounds):
				continue
			var overlap := Geometry2D.intersect_polygons(a.points, b.points)
			if overlap.is_empty() or overlap[0].size() < 3:
				continue
			var center := Vector2.ZERO
			for point in overlap[0]:
				center += point
			center /= overlap[0].size()
			var ray := Vector3(center.x, center.y, 1.0)
			var depth_delta := (a.inverse_plane - b.inverse_plane).dot(ray)
			if absf(depth_delta) < 0.00000002:
				continue
			var far := right if depth_delta > 0 else left
			var close := left if depth_delta > 0 else right
			nearer[far].append(close)
			waiting[close] += 1
	var ready: Array[int] = []
	var order: Array[int] = []
	for index in faces.size():
		if waiting[index] == 0:
			ready.append(index)
	while order.size() < faces.size():
		if ready.is_empty():
			# Intersecting planes can form a cycle. Draw its farthest remaining face first.
			for index in faces.size():
				if waiting[index] >= 0:
					ready.append(index)
					break
		var index: int = ready.pop_back()
		waiting[index] = -1
		order.append(index)
		for close: int in nearer[index]:
			if waiting[close] > 0:
				waiting[close] -= 1
				if waiting[close] == 0:
					ready.append(close)
	return order

func _collect(node: Node3D, parent: Transform3D, camera: Camera, faces: Array[Face]) -> void:
	var world := parent * node.transform
	if node is MeshInstance3D:
		_add_mesh(node, world, camera, faces)
	for child in node.get_children():
		if child is Node3D and child.visible:
			_collect(child, world, camera, faces)

func _add_mesh(instance: MeshInstance3D, world: Transform3D, camera: Camera, faces: Array[Face]) -> void:
	var tint := (instance.material_override as StandardMaterial3D).albedo_color
	var paint := Color(instance.material_override.get_meta("fortress_paint", "#65706b"))
	var finish: String = instance.material_override.get_meta("fortress_surface", "")
	var towards_camera := Vector3(0.0, camera.pitch_sin, camera.pitch_cos)
	var eye := Vector3(Camera.LOOK_AT.x, 0.0, Camera.LOOK_AT.y) + towards_camera * Camera.DISTANCE
	for surface in instance.mesh.get_surface_count():
		var arrays := instance.mesh.surface_get_arrays(surface)
		var vertices: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
		var indices: PackedInt32Array = arrays[Mesh.ARRAY_INDEX] if arrays[Mesh.ARRAY_INDEX] != null else PackedInt32Array()
		var indexed := not indices.is_empty()
		var count := indices.size() if indexed else vertices.size()
		for index in range(0, count, 3):
			var a := world * vertices[indices[index] if indexed else index]
			var b := world * vertices[indices[index + 1] if indexed else index + 1]
			var c := world * vertices[indices[index + 2] if indexed else index + 2]
			var center := (a + b + c) / 3.0
			# Godot mesh fronts use clockwise winding.
			var normal := (c - a).cross(b - a).normalized()
			if normal.dot(eye - center) <= 0.0:
				continue
			var points := PackedVector2Array([
				camera.point(Vector2(a.x, a.z), a.y),
				camera.point(Vector2(b.x, b.z), b.y),
				camera.point(Vector2(c.x, c.z), c.y),
			])
			var edge_a := points[1] - points[0]
			var edge_b := points[2] - points[0]
			var area := edge_a.cross(edge_b)
			if absf(area) < 0.001:
				continue
			# Reciprocal depth varies linearly across the projected triangle. Compare it at
			# the overlap, where a shallow window inset cannot be sorted by its center alone.
			var qa := 1.0 / (eye - a).dot(towards_camera)
			var qb := 1.0 / (eye - b).dot(towards_camera) - qa
			var qc := 1.0 / (eye - c).dot(towards_camera) - qa
			var slope := Vector2(qb * edge_b.y - qc * edge_a.y, qc * edge_a.x - qb * edge_b.x) / area
			var face := Face.new()
			face.depth = (eye - center).dot(towards_camera)
			face.points = points
			if _painted:
				face.paint = _paint_surface(paint, tint, normal, center)
				for vertex: Vector3 in [a, b, c]:
					face.uv.append(_material_uv(finish, normal, vertex))
			else:
				face.paint = tint.darkened(0.2 * (1.0 - normal.dot(LIGHT)))
			face.bounds = Rect2(points[0], Vector2.ZERO).expand(points[1]).expand(points[2])
			face.inverse_plane = Vector3(slope.x, slope.y, qa - slope.dot(points[0]))
			faces.append(face)

func _paint_surface(paint: Color, base: Color, normal: Vector3, center: Vector3) -> Color:
	var day := clampf(normal.dot(Vector3(-0.52, 0.74, 0.42).normalized()), 0.0, 1.0)
	var ambient := Color("#768f97") * Color(paint.r, paint.g, paint.b, 1.0)
	var color := ambient.lerp(paint.lightened(0.15), 0.18 + day * 0.58)
	var foot_shade := 0.13 * (1.0 - smoothstep(0.0, 80.0, center.y))
	color = color.darkened(foot_shade + (0.50 - base.get_luminance()) * 0.14)
	var haze := smoothstep(-110.0, 1600.0, -center.z)
	return color.lerp(Color("#60767b"), haze * 0.75)

func _material_uv(finish: String, normal: Vector3, vertex: Vector3) -> Vector2:
	if finish == "roof":
		return Vector2(vertex.x / 122.0, vertex.z / 231.0 + 0.13)
	if finish == "stone":
		if absf(normal.y) > 0.75:
			return Vector2(vertex.x, vertex.z) / Vector2(238.0, 185.0) + Vector2(0.16, 0.19)
		var along := vertex.x if absf(normal.z) > absf(normal.x) else vertex.z
		return Vector2(along / 280.0, -vertex.y / 116.0 + 0.13)
	return Vector2(0.29, 0.33)
