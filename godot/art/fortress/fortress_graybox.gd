extends "res://art/space_graybox.gd"
## Stage 2 scenery uses the same projection and actor drawing as the R3 graybox.

const Layout := preload("res://art/fortress/fortress.tscn")
const ProjectedScenery := preload("res://art/fortress/projected_scenery.gd")

var _scenery: ProjectedScenery

func _init(show_guides := false, painted := false) -> void:
	super(0, show_guides, Camera.DEFAULT_FRAMING)
	var layout := Layout.instantiate() as Node3D
	_scenery = ProjectedScenery.new(layout, camera, painted)
	layout.free()

func draw_stage(canvas: CanvasItem) -> void:
	canvas.draw_rect(Rect2(Vector2.ZERO, Camera.VIEW).grow(24.0), SKY)
	var corners := _surface(GROUND, 0.0)
	canvas.draw_polygon(corners, PackedColorArray([FAR_GROUND, FAR_GROUND, NEAR_GROUND, NEAR_GROUND]))
	_scenery.draw(canvas)
	if guides:
		_draw_guides(canvas)
