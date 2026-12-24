extends Node3D

const MODEL = preload("res://wardrobe/Jianxiu.glb")
const INK = preload("res://wardrobe/ink.gdshader")

var joints := {}
var outfits := [[], []]
var weapon := 0
var drawn := false
var hems := []

func _ready() -> void:
	var model = MODEL.instantiate()
	add_child(model)
	var paint := ShaderMaterial.new()
	paint.shader = INK
	for node in model.find_children("*", "Node3D", true, false):
		joints[node.name] = node
		if node is MeshInstance3D:
			node.material_override = paint
			if node.name.ends_with("Robe"):
				node.material_override = paint.duplicate()
				hems.append(node.material_override)
			if node.name.begins_with("Snow"):
				outfits[0].append(node)
			elif node.name.begins_with("Night"):
				outfits[1].append(node)
	equip(0, 0)
	pose(0.0, 0.0, 0.0)

func equip(robe: int, blade: int) -> void:
	for i in outfits.size():
		for piece in outfits[i]:
			piece.visible = i == robe
	weapon = blade
	set_drawn(drawn)

# The closed hand, sword and scabbard hilt switch together. Rest and
# running preserve the open hands of the model sheet.
func set_drawn(value: bool) -> void:
	drawn = value
	joints.Fist.visible = drawn
	joints.OpenPalm.visible = not drawn
	for i in 2:
		var key: String = ["Jade", "Iron"][i]
		joints[key].visible = weapon == i and drawn
		joints[key+"Sheath"].visible = weapon == i
		joints[key+"Hilt"].visible = weapon == i and not drawn

# All actions are sampled from rest, so changing a costume never resets a pose.
func pose(t: float, run: float, cut: float) -> void:
	# Fast close, short hold and gentler release. Both costumes share the same lids.
	var phase := fposmod(t, 4.75)
	var blink := smoothstep(2.65, 2.74, phase) * (1.0 - smoothstep(2.77, 2.92, phase))
	joints.Eyelids.set_blend_shape_value(0, blink)
	var gait := sin(t * 9.0) * run
	var breath := sin(t * 2.4)
	var draw := smoothstep(0.0, 0.30, cut) - smoothstep(0.30, 0.58, cut)
	var swing := smoothstep(0.28, 0.58, cut) - smoothstep(0.66, 1.0, cut)
	joints.Hips.position.y = 1.2852 + 0.029*abs(gait) - 0.056*swing
	joints.Spine.rotation = Vector3(0.17*run + 0.17*swing, 0.12*gait - 0.68*draw + 1.18*swing, 0.0)
	joints.Head.rotation = Vector3(-0.12*run, -0.16*gait + 0.48*draw - 0.74*swing, 0.008*breath)
	joints.Ponytail.rotation = Vector3(run*0.31 + 0.021*breath, -0.45*swing, 0.038*sin(t*2.4) + 0.22*gait)
	joints.ArmR.rotation = Vector3(-0.38*gait - 1.25*draw - 1.04*swing, -0.3*draw, -0.16*float(drawn) - 0.68*draw + 0.89*swing)
	joints.ArmL.rotation = Vector3(0.40*gait + 0.51*swing, 0, 0.19*run + 0.33*draw + 0.47*swing)
	joints.ElbowR.rotation.x = -0.12*float(drawn) - 0.28*draw - 0.25*run
	joints.ElbowL.rotation.x = -0.35*run
	# Steer the blade with the wrist, independent of the elbow bend.
	# The grip remains fixed in the palm throughout the forward sweep.
	var guard := Vector3(-0.84, -0.52, 0.17).normalized()
	var raised := Vector3(-0.79, 0.55, 0.25).normalized()
	var follow := Vector3(0.83, -0.47, 0.29).normalized()
	var direction := guard.slerp(raised, draw).slerp(follow, swing)
	var edge := direction.cross(Vector3.BACK).normalized()
	var blade := Basis(edge, direction, edge.cross(direction))
	joints.Grip.global_basis = global_basis * blade
	for side in ["R", "L"]:
		var stride: float = gait if side == "R" else -gait
		var sign_x := -1.0 if side == "R" else 1.0
		joints["Thigh"+side].rotation = Vector3(0.49*stride + sign_x*0.27*swing, 0, sign_x*(0.04*run + 0.10*swing))
		joints["Knee"+side].rotation.x = 0.68*max(0.0, -cos(t*9.0)*sign_x)*run + 0.09*swing
	for robe in [joints.SnowRobe, joints.NightRobe]:
		robe.rotation = Vector3(0.012*breath + 0.05*run, 0.07*gait - 0.15*swing, -0.01*breath)
	for mat in hems:
		mat.set_shader_parameter("stride", gait + 0.55*swing)
