extends SceneTree

const SpaceCamera := preload("res://art/space_projection.gd")
const SCRIPT := "res://managed/FortressProjection.cs"

var configured := false

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	if not ClassDB.class_exists("CSharpScript"):
		push_error("This test requires the Godot .NET editor.")
		quit(2)
		return
	var script: Script = load(SCRIPT)
	if script == null or not script.can_instantiate():
		push_error("Build BorderGuard.csproj before running this test.")
		quit(2)
		return
	var node := Node.new()
	node.set_script(script)
	root.add_child(node)
	node.connect("ProjectionConfigured", func(): configured = true)
	for framing in [57, 65, 70]:
		var reference := SpaceCamera.new(0, framing)
		configured = false
		node.call("Configure", reference.lens_center, reference.pitch_sin, reference.pitch_cos)
		if not configured:
			_fail("Managed node signal was not emitted")
			return
		for world in [Vector2.ZERO, reference.hero_start, reference.boss_start, Vector2(960, 600), Vector2(-400, -800)]:
			for height in [0.0, 9.5, 180.0]:
				var projected: Vector2 = node.call("Project", world, height)
				if projected.distance_to(reference.point(world, height)) > 0.002:
					_fail("Projection differs at %s, %s, %s" % [framing, world, height])
					return
			var view := reference.point(world)
			var unprojected: Vector2 = node.call("Unproject", view)
			var scale: float = node.call("ScaleAt", world)
			if unprojected.distance_to(reference.unproject(view)) > 0.002 or absf(scale - reference.size_at(world)) > 0.000001:
				_fail("Ground pick or actor scale differs at %s, %s" % [framing, world])
				return
	print("PASS managed projection: node binding, signal and R3 camera parity.")
	quit()

func _fail(message: String) -> void:
	push_error(message)
	quit(1)
