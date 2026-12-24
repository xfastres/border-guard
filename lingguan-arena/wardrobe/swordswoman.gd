extends Node3D

const MODEL = preload("res://wardrobe/Jianxiu.glb")
const INK = preload("res://wardrobe/ink.gdshader")

var joints := {}
var outfits := [[], []]

func _ready() -> void:
	var model = MODEL.instantiate()
	add_child(model)
	var paint := ShaderMaterial.new()
	paint.shader = INK
	for node in model.find_children("*", "Node3D", true, false):
		joints[node.name] = node
		if node is MeshInstance3D:
			node.material_override = paint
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
	joints.Jade.visible = blade == 0
	joints.Iron.visible = blade == 1

# All actions are sampled from rest, so changing a costume never resets a pose.
func pose(t: float, run: float, cut: float) -> void:
	var gait := sin(t * 9.0) * run
	var breath := sin(t * 2.4)
	var draw := smoothstep(0.0, 0.30, cut) - smoothstep(0.30, 0.58, cut)
	var swing := smoothstep(0.28, 0.58, cut) - smoothstep(0.66, 1.0, cut)
	joints.Hips.position.y = 0.92 + 0.009*breath + 0.032*abs(gait) - 0.065*swing
	joints.Spine.rotation = Vector3(0.17*run + 0.17*swing, 0.12*gait - 0.68*draw + 1.18*swing, 0.0)
	joints.Head.rotation = Vector3(-0.055 - 0.12*run, -0.16*gait + 0.48*draw - 0.74*swing, 0.028*breath)
	joints.Ponytail.rotation = Vector3(run*0.45 + 0.06*breath, -0.45*swing, 0.12*sin(t*3.0) + 0.22*gait)
	joints.ArmR.rotation = Vector3(0.38*gait - 1.55*draw - 1.1*swing, -0.3*draw, -0.11 - 0.85*draw + 0.85*swing)
	joints.ArmL.rotation = Vector3(-0.45*gait + 0.7*swing, 0, 0.12 + 0.35*draw + 0.47*swing)
	joints.ElbowR.rotation.x = -0.1 - 0.25*draw
	joints.ElbowL.rotation.x = -0.12 - 0.28*run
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
		joints["Thigh"+side].rotation = Vector3(0.65*stride + sign_x*(0.1+0.3*swing), 0, sign_x*0.09)
		joints["Knee"+side].rotation.x = 0.64*max(0.0, cos(t*9.0)*sign_x)*run + 0.09*swing
	for robe in [joints.SnowRobe, joints.NightRobe]:
		robe.rotation = Vector3(0.03*breath + 0.08*run, 0.38*gait - 0.27*swing, -0.042*breath)
