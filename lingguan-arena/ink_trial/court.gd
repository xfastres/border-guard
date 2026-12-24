extends Node3D
## Hand-painted frame registration on a perspective 3D court.
const UNIT := 0.004
const LOOKS := [preload("art/snow.png"), preload("art/crane.png")]
const RUN := [1, 2, 3, 2]
const POSES = preload("poses.json")
const MOTION = preload("motion.json")
const STANCES = preload("art/stances.png")
const ARM = preload("art/arm.png")
var slow := false
var swing_weapon := 0
var camera := Camera3D.new()
var actors: Array[Node3D] = []
var origin := Vector3.ZERO
var pair := false
var far := false
var look := 0
var weapon := 0
var facing := 1
var phase := 0.0
var swing := 0.0
var period := 0.49
var dodge := 0.0
var cooldown := 0.0
var velocity := Vector3.ZERO
var blades: Array[ArrayMesh] = []

func _ready() -> void:
	var env := Environment.new()
	env.background_mode = Environment.BG_CANVAS
	env.background_canvas_max_layer = -1
	var world_env := WorldEnvironment.new()
	world_env.environment = env
	add_child(world_env)
	camera.fov = 31
	add_child(camera)
	var behind := CanvasLayer.new()
	behind.layer = -2
	add_child(behind)
	var sky := TextureRect.new()
	sky.texture = preload("art/clouds.png")
	sky.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	sky.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	behind.add_child(sky)
	sky.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var floor_mat := surface(Color.WHITE)
	floor_mat.albedo_texture = preload("../assets/env/ground_court.png")
	var floor_plane := PlaneMesh.new()
	floor_plane.size = Vector2(26,9)
	floor_mat.uv1_scale = Vector3(2,1,1)
	floor_mat.uv1_offset = Vector3(.5,0,0)
	var court := MeshInstance3D.new()
	court.mesh = floor_plane
	court.material_override = floor_mat
	court.position.z = 1.0
	add_child(court)
	var stone := surface(Color("536067"))
	var top := surface(Color("aaa99c"))
	var plinth := surface(Color("364650"))
	box(Vector3(0,.045,-3.38),Vector3(30,.09,.25),plinth)
	box(Vector3(0,.27,-3.38),Vector3(30,.018,.09),top)
	box(Vector3(0,.23,-3.38),Vector3(30,.06,.08),stone)
	for i in range(-10,11):
		box(Vector3(i*1.42,.18,-3.38),Vector3(.14,.36,.16),stone)
		box(Vector3(i*1.42,.32,-3.38),Vector3(.185,.05,.21),plinth)
		box(Vector3(i*1.42,.37,-3.38),Vector3(.21,.05,.21),top)
	for i in [-2,-1,1,2]:
		var lamp := Sprite3D.new()
		lamp.texture = preload("../assets/env/lantern.png")
		lamp.pixel_size = .0026
		lamp.flip_h = i > 0
		lamp.position = Vector3(3.8*i,.65,-3.15)
		add_child(lamp)
	blades = [make_blade(false),make_blade(true)]
	for i in 2:
		var anchor := Node3D.new()
		add_child(anchor)
		actors.append(anchor)
		var figure := Sprite3D.new()
		figure.name = "Figure"
		figure.pixel_size = UNIT
		figure.region_enabled = true
		figure.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
		anchor.add_child(figure)
		for key in ["Upper","Lower","Grip"]:
			var piece := Sprite3D.new()
			piece.name = key
			piece.region_enabled = true
			piece.texture = ARM
			piece.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
			anchor.add_child(piece)
		var sword := MeshInstance3D.new()
		sword.name = "Jian"
		anchor.add_child(sword)
		var shade := Sprite3D.new()
		shade.name = "Shade"
		var fade := GradientTexture2D.new()
		fade.gradient = Gradient.new()
		fade.gradient.colors = PackedColorArray([Color(0.03,0.07,0.1,.63),Color.TRANSPARENT])
		fade.fill = GradientTexture2D.FILL_RADIAL
		fade.fill_from = Vector2(.5,.5)
		fade.fill_to = Vector2(.5,0)
		shade.texture = fade
		shade.pixel_size = .022
		shade.scale.y = .44
		shade.position.y = .008
		anchor.add_child(shade)
	var hud := CanvasLayer.new()
	add_child(hud)
	var hint := Label.new()
	hint.text = "云岫试剑     WASD 移动     J 出剑     Space 闪避     1 换装     2 换剑     C 对照     V 远近     T 慢放"
	hint.add_theme_font_override("font", preload("../assets/ui/ink_title_font.tres"))
	hint.add_theme_font_size_override("font_size",23)
	hint.add_theme_constant_override("outline_size",7)
	hint.add_theme_color_override("font_outline_color", Color("172937"))
	var bar := ColorRect.new()
	bar.color = Color("132432d8")
	bar.size = Vector2(1600,66)
	hud.add_child(bar)
	hint.position = Vector2(34,13)
	hud.add_child(hint)
	refresh(0)

func surface(tint:Color) -> StandardMaterial3D:
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.albedo_color = tint
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	return mat

func box(at:Vector3, dimensions:Vector3, mat:Material) -> void:
	var block := MeshInstance3D.new()
	var mesh := BoxMesh.new()
	mesh.size = dimensions
	block.mesh = mesh
	block.position = at
	block.material_override = mat
	add_child(block)

func face(st:SurfaceTool, points:Array, tint:String) -> void:
	for i in [0,1,2,0,2,3]:
		st.set_color(Color(tint))
		st.add_vertex(Vector3(points[i].x,points[i].y,0)*UNIT)

func make_blade(heavy:bool) -> ArrayMesh:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var mat := surface(Color.WHITE)
	mat.vertex_color_use_as_albedo = true
	mat.vertex_color_is_srgb = true
	st.set_material(mat)
	var r := 14 if heavy else 6
	var l:float = MOTION.data.lengths[int(heavy)]
	face(st,[Vector2(15,0),Vector2(24,r+14),Vector2(35,0),Vector2(24,-r-14)],"be8845")
	face(st,[Vector2(29,0),Vector2(29,r),Vector2(l-25,r*.7),Vector2(l,0)],"5f3541" if heavy else "c4f5f4")
	face(st,[Vector2(29,0),Vector2(29,-r),Vector2(l-25,-r*.7),Vector2(l,0)],"e78956" if heavy else "49717c")
	return st.commit()

func _unhandled_key_input(event: InputEvent) -> void:
	if not event.pressed or event.echo:
		return
	match event.keycode:
		KEY_T: slow = not slow
		KEY_C: pair = not pair
		KEY_V: far = not far
		KEY_1: look = 1-look
		KEY_2: weapon = 1-weapon
		KEY_SPACE:
			if cooldown<=0:
				dodge = .19
				cooldown = .69
				swing = 0
				velocity = direction()
				if velocity == Vector3.ZERO:
					velocity.x = facing

func direction() -> Vector3:
	return Vector3(int(Input.is_key_pressed(KEY_D))-int(Input.is_key_pressed(KEY_A)),0,
			int(Input.is_key_pressed(KEY_S))-int(Input.is_key_pressed(KEY_W))).normalized()

func _process(delta:float) -> void:
	if slow:
		delta *= .25
	dodge = maxf(0,dodge-delta)
	cooldown = maxf(0,cooldown-delta)
	swing = maxf(0,swing-delta)
	var move := velocity if dodge>0 else direction()
	if move.x!=0 and swing<=0:
		facing = 1 if move.x>0 else -1
	if dodge<=0 and swing<=0 and (Input.is_key_pressed(KEY_J) or Input.is_mouse_button_pressed(MOUSE_BUTTON_LEFT)):
		swing_weapon = weapon
		period = .78 if weapon else .62
		swing = period
	origin += move*delta*(8.1 if dodge>0 else 2.16)
	origin.x = clampf(origin.x,-5,5)
	origin.z = clampf(origin.z,-1.8,1.65)
	var frame := 4
	if move!=Vector3.ZERO:
		phase += delta*9.5
		frame = RUN[int(phase)%4]
	if dodge>0:
		frame = 7
	elif swing>0:
		frame = 4
	refresh(frame, 1.0-swing/period if swing>0 else 0.0)

# Shared with the canvas player. Local space is in painted pixels, Y down.
func arm_at(t:float) -> Dictionary:
	var keys:Array = MOTION.data.keys
	var index := 1
	while index < keys.size()-1 and t>keys[index][0]:
		index+=1
	var a:Array = keys[index-1]
	var b:Array = keys[index]
	var u := clampf(inverse_lerp(a[0],b[0],t),0.0,1.0)
	var shoulder := Vector2(lerpf(a[1],b[1],u),lerpf(a[2],b[2],u))
	var upper := lerpf(a[3],b[3],u)
	var lower := lerpf(a[4],b[4],u)
	var angle := lerpf(a[5],b[5],u)
	var bones:Array = MOTION.data.bones
	var elbow := shoulder + Vector2(bones[0],0).rotated(deg_to_rad(upper))
	var wrist := elbow + Vector2(bones[1],0).rotated(deg_to_rad(lower))
	var grip := wrist + Vector2(bones[2],bones[3]).rotated(deg_to_rad(angle+90))
	var stance := 0
	for step in MOTION.data.steps:
		if t>=step[0]:
			stance = int(step[1])
	return { "shoulder":shoulder, "elbow":elbow, "wrist":wrist, "grip":grip,
			"upper":upper, "lower":lower, "angle":angle, "stance":stance }

func place_part(node:Sprite3D, key:String, point:Vector2, angle:float, layer:int) -> void:
	var part:Array = MOTION.data.parts[key]
	node.region_rect = Rect2(part[0],part[1],part[2],part[3])
	node.pixel_size = part[6]*UNIT
	node.offset = Vector2((part[0]+part[2]*.5-part[4])*facing,part[5]-part[1]-part[3]*.5)
	node.flip_h = facing<0
	node.rotation.z = deg_to_rad(-angle*facing)
	node.position = Vector3(point.x*facing,-point.y,layer)*UNIT

func refresh(frame:int,progress:=0.0) -> void:
	var r := arm_at(progress)
	var jointed := frame==4
	var row:Array = MOTION.data.stances[r.stance] if jointed else POSES.data[frame]
	var grip:Vector2 = r.grip if jointed else Vector2(row[6]-row[4],row[7]-row[5])
	var angle:float = r.angle if jointed else row[8]
	var target := origin+Vector3.UP*(.67 if far else 1.22)
	var pitch := .68 if far else .31
	var distance := 11.2 if far else (8.0 if pair else 6.7)
	camera.position = target+Vector3(0,sin(pitch),cos(pitch))*distance
	camera.look_at(target)
	for i in 2:
		var pivot := actors[i]
		pivot.visible = i==0 or pair
		pivot.position = origin+Vector3((i*2-1)*1.35 if pair else 0.0,0,0)
		pivot.rotation.x = -pitch
		pivot.get_node("Shade").rotation.x = pitch-PI/2
		var figure:Sprite3D = pivot.get_node("Figure")
		var suit := look^i
		figure.texture = STANCES if jointed else LOOKS[suit]
		var sy:float = row[1]+suit*MOTION.data.rowStride if jointed else row[1]
		figure.region_rect = Rect2(row[0],sy,row[2],row[3])
		figure.flip_h = facing<0
		figure.position = Vector3((row[0]+row[2]*.5-row[4])*facing,row[5]-row[1]-row[3]*.5,0)*UNIT
		var upper:Sprite3D = pivot.get_node("Upper")
		var lower:Sprite3D = pivot.get_node("Lower")
		upper.visible = jointed
		lower.visible = jointed
		if jointed:
			place_part(upper,"crane" if suit else "snow",r.shoulder,r.upper,1)
			place_part(lower,"bracer",r.elbow,r.lower,2)
		place_part(pivot.get_node("Grip"),"grip",grip,angle+(-90 if frame<4 else 90),3)
		var sword:MeshInstance3D = pivot.get_node("Jian")
		sword.mesh = blades[swing_weapon if swing>0 else weapon]
		sword.position = Vector3(facing*grip.x,-grip.y,4)*UNIT
		sword.rotation.z = deg_to_rad(-angle if facing>0 else angle-180)
