extends Node3D

const Hero = preload("res://wardrobe/swordswoman.gd")
const TITLE = preload("res://assets/ui/ink_title_font.tres")
const TEXT = preload("res://assets/ui/ink_body_font.tres")
const GOLD = Color("eec88a")
const PAPER = Color("f7ecd3")
const MUTED = Color("a2bcbd")
const GROUPS = [["白衣远山", "玄青劲装"], ["青玉细剑", "玄铁阔剑"], ["待机", "奔跑", "挥剑"]]
const STAGE = preload("res://wardrobe/stage.gdshader")

var hero := Hero.new()
var other := Hero.new()
var camera := Camera3D.new()
var bg := Control.new()
var ui := Control.new()
var panel := Control.new()
var compare := Button.new()
var overhead := Button.new()
var spin := Button.new()
var controls := []
var selection := [0,0,0]
var t := 0.0
var yaw := 0.0
var drag := false
var paired := false
var high := false
var rotating := false
var demo := false
var previous_beat := -1

func _ready() -> void:
	physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
	# Composite the orthographic model over the 2D court, as in Arena.
	var stage := SubViewportContainer.new()
	stage.mouse_filter = Control.MOUSE_FILTER_IGNORE
	stage.stretch = true
	add_child(stage)
	stage.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var world := SubViewport.new()
	world.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
	world.transparent_bg = true
	world.msaa_3d = Viewport.MSAA_2X
	stage.add_child(world)
	world.add_child(hero)
	world.add_child(other)
	world.add_child(camera)
	camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	layer(-1, bg)
	layer(1, ui)
	bg.draw.connect(draw_stage)
	panel.position = Vector2(1110, 171)
	panel.size = Vector2(410, 563)
	ui.add_child(panel)
	panel.draw.connect(draw_panel)
	build_ui()
	demo = "--atelier-film" in OS.get_cmdline_user_args()
	refresh()

func layer(index: int, node: Control) -> void:
	var canvas := CanvasLayer.new()
	canvas.layer = index
	add_child(canvas)
	canvas.add_child(node)
	node.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	node.mouse_filter = Control.MOUSE_FILTER_IGNORE
	if index < 0:
		var court := TextureRect.new()
		canvas.add_child(court)
		canvas.move_child(court, 0)
		court.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		court.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		court.texture = preload("res://assets/env/ground_court.png")
		court.mouse_filter = Control.MOUSE_FILTER_IGNORE
		var shader := ShaderMaterial.new()
		shader.shader = STAGE
		court.material = shader
		for side in [0,1]:
			var sprite := Sprite2D.new()
			canvas.add_child(sprite)
			canvas.move_child(sprite,1)
			sprite.texture = preload("res://assets/env/pine.png") if side == 0 else preload("res://assets/env/lantern.png")
			sprite.position = Vector2(0,353) if side == 0 else Vector2(1578,350)
			sprite.scale = Vector2.ONE * (1.05 if side == 0 else 0.94)
			sprite.modulate = Color(0.52,0.63,0.65,0.68)

func draw_stage() -> void:
	for model in [hero, other]:
		if not model.visible:
			continue
		var center := camera.unproject_position(model.position)
		var scale_y := 0.54 if high else 0.105
		var radius := 248.0 if high else 266.0
		bg.draw_set_transform(center, 0, Vector2(1,scale_y))
		for r in [radius, radius-12, radius-45]:
			bg.draw_arc(Vector2.ZERO,r,0,TAU,144,Color(0.95,0.81,0.55,0.42),2.0,true)
		for i in 48:
			var axis := Vector2.RIGHT.rotated(i*TAU/48.0)
			bg.draw_line(axis*(radius-20),axis*(radius-30 if i%6 else radius-42),Color(1,0.9,0.65,0.68),3.0,true)
		for k in 18:
			bg.draw_circle(Vector2(10,-9), 90+k*8,Color(0.01,0.02,0.05,0.052))
	bg.draw_set_transform(Vector2.ZERO,0,Vector2.ONE)

func draw_panel() -> void:
	panel.draw_rect(Rect2(Vector2.ZERO,panel.size),Color("102029ed"))
	panel.draw_rect(Rect2(Vector2(6,6),panel.size-Vector2(12,12)),Color("947850"),false,1)
	for y in [180,335,475]:
		panel.draw_line(Vector2(32,y),Vector2(378,y),Color("41545b"))

func label(parent: Control, words: String, x: int, y: int, size: int, color: Color, title := false) -> void:
	var line := Label.new()
	parent.add_child(line)
	line.text = words
	line.position = Vector2(x,y)
	line.mouse_filter = Control.MOUSE_FILTER_IGNORE
	line.add_theme_font_override("font", TITLE if title else TEXT)
	line.add_theme_font_size_override("font_size",size)
	line.add_theme_color_override("font_color",color)
	line.add_theme_color_override("font_shadow_color", Color("0d1829aa"))
	line.add_theme_constant_override("shadow_offset_y",2)

func style(fill: Color, border: Color) -> StyleBoxFlat:
	var box := StyleBoxFlat.new()
	box.bg_color = fill
	box.border_color = border
	box.set_border_width_all(1)
	return box

func button(parent: Control, b: Button, words: String, x: int, y: int, w: int, callback: Callable) -> void:
	parent.add_child(b)
	b.text = words
	b.position = Vector2(x,y)
	b.size = Vector2(w,58)
	b.focus_mode = Control.FOCUS_NONE
	b.add_theme_font_override("font",TEXT)
	b.add_theme_font_size_override("font_size",22)
	b.add_theme_stylebox_override("hover",style(Color("34484b"),GOLD))
	b.add_theme_color_override("font_hover_color",PAPER)
	b.pressed.connect(callback)

func mark(b: Button, active: bool) -> void:
	b.add_theme_stylebox_override("normal",style(Color("ebcb94") if active else Color("152933ed"),
		GOLD if active else Color("5c7171")))
	b.add_theme_color_override("font_color",Color("192835") if active else PAPER)

func build_ui() -> void:
	label(ui,"失落灵关",73,39,44,PAPER,true)
	label(ui,"剑 修 试 衣 间",77,111,20,GOLD)
	for i in 3:
		var buttons := []
		var y: int = [30,191,346][i]
		var width := 164 if i<2 else 106
		label(panel,["壹    衣装", "贰    佩剑", "叁    试招"][i],32,y,26,GOLD,true)
		for j in GROUPS[i].size():
			var b := Button.new()
			button(panel,b,GROUPS[i][j],32+j*(width+14),y+62,width,choose.bind(i,j))
			buttons.append(b)
		controls.append(buttons)
	label(panel,"同一套动作   ·   外观自由搭配",44,496,21,MUTED)
	button(ui,compare,"双人对照",1340,60,180,toggle_pair)
	button(ui,overhead,"俯视",1170,60,145,toggle_view)
	button(ui,spin,"自转",1000,60,145,toggle_spin)
	label(ui,"拖动旋转   /   F 正面   S 侧面   B 背面   /   1 换装   2 换剑   3 试招",75,823,21,PAPER)

func choose(group: int, value: int) -> void:
	selection[group] = value
	refresh()

func toggle_pair() -> void:
	paired = !paired
	refresh()

func toggle_view() -> void:
	high = !high
	refresh()

func toggle_spin() -> void:
	rotating = !rotating
	refresh()

func refresh() -> void:
	hero.set_drawn(selection[2] == 2)
	other.set_drawn(selection[2] == 2)
	hero.equip(selection[0],selection[1])
	other.equip(1-selection[0],1-selection[1])
	other.visible = paired
	panel.visible = not paired
	camera.size = (3.86 if paired else 3.32) if selection[2] == 2 else (3.25 if paired else 2.92)
	camera.position = Vector3(0,6.7 if high else 1.05,6)
	camera.look_at(Vector3(0,1.05,0))
	hero.position.x = -1.03 if paired else -0.52
	other.position.x = 1.05
	for i in 3:
		for j in controls[i].size():
			mark(controls[i][j],selection[i]==j)
	mark(compare,paired)
	mark(overhead,high)
	mark(spin,rotating)
	bg.queue_redraw()

func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		drag = event.pressed
	if event is InputEventMouseMotion and drag:
		yaw += 0.009 * event.relative.x
	if event is InputEventKey and event.pressed and not event.echo:
		match event.keycode:
			KEY_1, KEY_2, KEY_3:
				var i: int = event.keycode-KEY_1
				choose(i,(selection[i]+1)%GROUPS[i].size())
			KEY_F, KEY_S, KEY_B:
				rotating = false
				high = false
				selection[2] = 0
				yaw = {KEY_F: 0.0, KEY_S: -PI/2.0, KEY_B: PI}[event.keycode]
				refresh()
			KEY_V: toggle_view()
			KEY_C: toggle_pair()
			KEY_R: toggle_spin()

func _process(delta: float) -> void:
	t += delta
	if demo:
		film()
	elif rotating:
		yaw += delta * 0.9
	if not Input.is_mouse_button_pressed(MOUSE_BUTTON_LEFT):
		drag = false
	var run := 1.0 if selection[2]==1 else 0.0
	var cut := fmod(t,1.2)/1.2 if selection[2]==2 else 0.0
	for model in [hero,other]:
		model.rotation.y = yaw
		model.pose(t,run,cut)

func film() -> void:
	var beat := mini(int(t/1.5),7)
	if beat != previous_beat:
		previous_beat = beat
		paired = beat >= 4
		high = beat == 6
		selection = [0, 0, {5: 1, 6: 2}.get(beat, 0)]
		refresh()
	yaw = -PI/2*smoothstep(0.8,1.75,t) - PI/2*smoothstep(2.35,3.45,t) - PI*smoothstep(4.2,5.95,t) + 0.26*sin(maxf(t-6.0,0.0))
