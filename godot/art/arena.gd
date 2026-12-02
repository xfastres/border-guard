extends Control

const Scenery = preload("res://art/scenery.gd")
const FoeAtlas := preload("res://art/foe_atlas.gd")
const ArtAssets := preload("res://art/art_assets.gd")
var art := ArtAssets.new()
var foe_texture: ViewportTexture
const REFERENCE := Vector2(960, 600)
const JADE := Color("#89e4c5")
const GOLD := Color("#e9c980")
const RUBY := Color("#f18077")
const INK := Color("#10232a")
var battle: RefCounted
var scenery := Scenery.new()
var landscape := SubViewport.new()
var landscape_display := TextureRect.new()
var clock := 0.0
var field_scale := 1.0
var field_origin := Vector2.ZERO
var previous_battle:RefCounted
var previous_hp := {}
var feedback:Array[Dictionary] = []
var trails:=PackedVector2Array()
var trail_delay := 0.0
var last_hero := Vector2.ZERO
var travel := 0.0
var art_travel_origin := 0.0
var still_time := 0.0
var is_boss := false
var reduced_effects := false

func _ready() -> void:
	mouse_filter=Control.MOUSE_FILTER_IGNORE
	clip_contents=true
	art.load_manifest()
	var atlas_view := SubViewport.new()
	atlas_view.disable_3d = true
	atlas_view.transparent_bg = true
	atlas_view.size = Vector2i(FoeAtlas.KINDS.size(),1)*FoeAtlas.ZOOM*FoeAtlas.CELL
	atlas_view.render_target_update_mode = SubViewport.UPDATE_ONCE
	add_child(atlas_view)
	atlas_view.add_child(FoeAtlas.new())
	foe_texture = atlas_view.get_texture()
	# The mountains retain thousands of small ink strokes. Rasterize them when
	# the backdrop changes so dense combat only composites one texture per frame.
	landscape.disable_3d = true
	landscape.size = Vector2i(1440,900)
	landscape.render_target_update_mode = SubViewport.UPDATE_ONCE
	add_child(landscape)
	landscape.add_child(scenery)
	scenery.scale = Vector2(1.5,1.5)
	landscape_display.texture = landscape.get_texture()
	landscape_display.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	landscape_display.mouse_filter = Control.MOUSE_FILTER_IGNORE
	landscape_display.show_behind_parent = true
	add_child(landscape_display)
	resized.connect(_layout)
	_layout()

func _layout() -> void:
	if size.x<=0 or size.y<=0: return
	var sky_scale:=minf(size.x/REFERENCE.x,size.y/REFERENCE.y)
	landscape_display.size = REFERENCE*sky_scale
	landscape_display.position = (size-landscape_display.size)*0.5
	field_scale=minf(size.x/REFERENCE.x,(size.y-120.0*sky_scale)/REFERENCE.y)
	field_origin=(size-REFERENCE*field_scale)*0.5

func arena_point(local_point:Vector2) -> Vector2:
	return ((local_point-field_origin)/maxf(0.001,field_scale)).clamp(Vector2.ZERO,REFERENCE)

func _process(delta:float) -> void:
	clock+=delta
	if previous_battle != battle:
		previous_battle=battle
		previous_hp.clear()
		feedback.clear()
		trails.clear()
		art_travel_origin=travel
		if battle: last_hero=battle.hero_pos
		scenery.in_battle=battle!=null
		scenery.queue_redraw()
		landscape.render_target_update_mode = SubViewport.UPDATE_ONCE
	if battle:
		var far := art.still("env_far")
		var has_floor := art.still("env_floor") != null
		if scenery.far_texture != far or scenery.has_floor != has_floor:
			scenery.far_texture = far
			scenery.has_floor = has_floor
			scenery.queue_redraw()
			landscape.render_target_update_mode = SubViewport.UPDATE_ONCE
		var next_boss:=false
		for enemy:Dictionary in battle.enemies:
			next_boss=next_boss or _major(enemy)
		if is_boss!=next_boss:
			is_boss=next_boss
			scenery.late_wave=is_boss
			scenery.queue_redraw()
			landscape.render_target_update_mode = SubViewport.UPDATE_ONCE
		_update_feedback(delta)
	elif is_boss:
		is_boss=false
		scenery.late_wave=false
		scenery.queue_redraw()
		landscape.render_target_update_mode = SubViewport.UPDATE_ONCE
	queue_redraw()

func _major(enemy:Dictionary) -> bool:
	return bool(enemy.get("boss",false)) or str(enemy.get("kind","")).begins_with("boss")

func _update_feedback(delta:float) -> void:
	var current:Vector2=battle.hero_pos
	var moved:=current.distance_to(last_hero)
	still_time=0.0 if moved>0.15 else still_time+delta
	travel+=minf(moved,30)
	trail_delay+=delta
	if trail_delay>0.038:
		trail_delay=0.0
		trails.append(current)
		if trails.size()>7: trails.remove_at(0)
	last_hero=current
	var alive:={}
	for enemy:Dictionary in battle.enemies:
		var id:int=enemy.get("id",0)
		var hp:float=enemy.hp
		alive[id]=hp
		if previous_hp.has(id) and hp<float(previous_hp[id])-0.5 and feedback.size()<18:
			_pop(enemy.pos,str(roundi(float(previous_hp[id])-hp)),GOLD,id)
	if previous_hp.has(-1) and battle.hp<float(previous_hp[-1])-0.5:
		_pop(current,"−"+str(roundi(float(previous_hp[-1])-battle.hp)),RUBY,0)
	alive[-1]=battle.hp
	previous_hp=alive
	for i in range(feedback.size()-1,-1,-1):
		feedback[i].life-=delta
		if feedback[i].life<=0.0: feedback.remove_at(i)

func _pop(p:Vector2,value:String,col:Color,id:int) -> void:
	feedback.append({"pos":p+Vector2((id%3-1)*6,-22),"label":value,"color":col,"life":0.64})

func _draw() -> void:
	if size.x<=0 or size.y<=0: return
	if not battle:
		var stage_scale:=landscape_display.size.x/REFERENCE.x
		var p:Vector2=landscape_display.position+Vector2(664,397)*stage_scale
		var s := stage_scale*1.75
		var frame := _hero_frame(1.0)
		if not frame.is_empty():
			_contact_shadow(p, s, 17)
		_hero(p,s,1.0,0,false,frame)
		draw_set_transform(Vector2.ZERO,0,Vector2.ONE)
		return
	_world_transform()
	var floor_texture := art.still("env_floor")
	if floor_texture != null:
		draw_texture_rect(floor_texture, Rect2(Vector2.ZERO, REFERENCE), false)
	var p:Vector2=battle.hero_pos
	var drawn_fields: Array[Dictionary] = []
	for fx:Dictionary in battle.effects:
		if fx.kind!="pool" or not fx.get("friendly",false): continue
		var overlap := false
		for prior in drawn_fields:
			if prior.source==fx.source and absf(prior.radius-fx.radius)<8 and prior.pos.distance_squared_to(fx.pos)<pow(fx.radius*.32,2):
				overlap=true
				break
		if not overlap:
			drawn_fields.append(fx)
			_effect(fx)
	for fx:Dictionary in battle.effects:
		if str(fx.kind) in ["warn","wave","safe","pool","shrine","gem","orb","chest","ring"]:
			if fx.kind=="pool" and fx.get("friendly",false): continue
			_effect(fx)
	if trails.size()>1 and not reduced_effects:
		for i in range(1,trails.size()):
			if trails[i].distance_to(trails[i-1])<90:
				draw_line(trails[i-1],trails[i],Color(JADE,0.028+i*0.018),1.2+i*0.8,true)
	var facing:Vector2=battle.facing
	var side := -1.0 if facing.x < -0.12 else 1.0
	var hero_frame := _hero_frame(side)
	var enemy_frames := {}
	var art_enemies: Array[Dictionary] = []
	if art.has("chr_wolf") or art.has("chr_boss1"):
		for enemy:Dictionary in battle.enemies:
			var frame := _enemy_frame(enemy)
			if not frame.is_empty():
				enemy_frames[enemy.id] = frame
				art_enemies.append(enemy)
				_enemy_windup(enemy)
	for enemy in art_enemies:
		_contact_shadow(field_origin+enemy.pos*field_scale, field_scale, _visual_radius(enemy)*13.0/12.0)
	if not hero_frame.is_empty():
		_contact_shadow(field_origin+p*field_scale, field_scale, 17)
	if enemy_frames.is_empty():
		for enemy:Dictionary in battle.enemies:
			_enemy(enemy)
	else:
		for enemy:Dictionary in battle.enemies:
			_enemy(enemy,enemy_frames.get(enemy.id,{}))
	var pace:=sin(travel*0.10) if still_time<0.16 else 0.0
	_hero(field_origin+p*field_scale,field_scale,side,pace,battle.shield>0,hero_frame)
	_world_transform()
	if hero_frame.is_empty():
		_bar(p+Vector2(0,19),36,battle.hp/maxf(1.0,battle.max_hp),JADE)
	for fx:Dictionary in battle.effects:
		if str(fx.kind) not in ["warn","wave","safe","pool","shrine","gem","orb","chest","ring"]:
			_effect(fx)
	for enemy in art_enemies:
		_enemy_art_status(enemy)
	if not hero_frame.is_empty():
		if battle.shield>0:
			draw_set_transform(field_origin+p*field_scale,0,Vector2(side,1)*field_scale)
			_hero_shield()
		_world_transform()
		_bar(p+Vector2(0,19),36,battle.hp/maxf(1.0,battle.max_hp),JADE)
	elif not art_enemies.is_empty():
		_world_transform()
	for f in feedback:
		var t:float=1.0-f.life/0.64
		var loc:Vector2=f.pos+Vector2(0,-t*23)
		var col:Color=f.color
		col.a=minf(1.0,f.life*5.0)
		var label:String=f.label
		draw_string_outline(ThemeDB.fallback_font,loc+Vector2(-18,0),label,HORIZONTAL_ALIGNMENT_CENTER,36,14,3,Color(0.04,0.08,0.11,col.a))
		draw_string(ThemeDB.fallback_font,loc+Vector2(-18,0),label,HORIZONTAL_ALIGNMENT_CENTER,36,14,col)
	draw_set_transform(Vector2.ZERO,0,Vector2.ONE)

func _world_transform() -> void:
	draw_set_transform(field_origin,0,Vector2.ONE*field_scale)

func _shape(coords:Array,color:Color) -> void:
	var points:=PackedVector2Array()
	points.resize(coords.size()>>1)
	for i in points.size():
		points[i]=Vector2(coords[i*2],coords[i*2+1])
	draw_colored_polygon(points,color)

func _hero_frame(side: float) -> Dictionary:
	if battle and still_time < 0.16:
		var moving := art.sample("chr_hero", "move", side < 0, (travel-art_travel_origin)/120.0)
		if not moving.is_empty():
			return moving
	return art.sample("chr_hero", "idle", side < 0, battle.elapsed if battle else clock)

func _enemy_frame(e: Dictionary) -> Dictionary:
	var id := ""
	if e.kind == "wolf" and not _major(e):
		id = "chr_wolf"
	elif e.kind == "boss1" and _major(e):
		id = "chr_boss1"
	if id.is_empty():
		return {}
	var mode: String = e.get("mode", "chase")
	var left: bool = battle.hero_pos.x < e.pos.x
	var time: float = battle.elapsed
	if mode == "windup":
		# Pose playback follows the existing windup countdown.
		time = maxf(0.0, (0.36 if id == "chr_wolf" else 0.55) - float(e.get("mode_time", 0.0)))
	return art.sample(id, "move" if mode == "chase" else mode, left, time)

func _contact_shadow(p: Vector2, scale: float, radius: float) -> void:
	draw_set_transform(p, 0, Vector2(1, 0.45)*scale)
	draw_circle(Vector2.ZERO, radius, Color("#030d12ab"), true, -1, true)

func _hero(p:Vector2,s:float,side:float,pace:float,shielded:bool,frame:Dictionary={}) -> void:
	draw_set_transform(p,0,Vector2(s,s*0.45))
	if frame.is_empty():
		draw_circle(Vector2(0,9),17,Color("#031014b9"),true,-1,true)
	draw_arc(Vector2(0,5),22,0.12,2.8,32,Color(JADE,0.52),1.0,true)
	draw_arc(Vector2(0,5),22,3.25,5.8,32,Color(GOLD,0.50),1.0,true)
	if not frame.is_empty():
		ArtAssets.draw_frame(self, frame, p, s)
		return
	draw_set_transform(p+Vector2(0,(sin(clock*2.4)*0.6-absf(pace)*1.3)*s),0,Vector2(side*s,s))
	if shielded:
		_hero_shield()
	var flutter:=sin(clock*4.2)*1.6+pace*2.2
	# Tips of the two silk streamers follow the step.
	_shape([-3,-12,-12,-8,-21, -11+flutter,-30,-9+flutter,-20,-7+flutter,-12,-4,1,-8],Color("#529b94"))
	_shape([-4,-9,-14,-3,-22,-4+flutter,-27,-1+flutter,-19,-2+flutter,-9,1,1,-7],Color("#e2b779"))
	# Greaves, layered cloak, folded ivory lapel, jade sash.
	_shape([-5,4,0,4,-2+pace*2,11,-8+pace*2,14,-9+pace*2,12],INK)
	_shape([0,4,5,3,6-pace*2,10,10-pace*2,12,10-pace*2,14,2-pace*2,13],INK)
	_shape([-2,-16,-10,-11,-11,-4,-17,6,-11,5,-16,12,-7,9,-6,12,1,8,7,9,5,0,4,-12],Color("#254952"))
	_shape([-8,-9,-9,-1,-16,9,-8,6,0,-7],Color("#437572"))
	_shape([-4,-14,3,-12,6,-4,4,-1,8,7,2,5,-1,8,-7,6,-4,0,-6,-5],Color("#c3d9c3"))
	_shape([-6,-13,-2,-9,2,-11,-2,-4,-5,-5],Color("#f0e9cc"))
	_shape([-6,-3,4,-4,5,-1,-5,0],Color("#518f83"))
	_shape([-1,-3,2,-3,2,-1,-1,0],GOLD)
	# Sword held low, with a narrow highlight and bronze guard.
	_shape([4,-7,8,-3,11,-3,10,0,6,1,2,-3],Color("#91b5a4"))
	_shape([11,-3,28,-11,24,-7,12,-1],Color("#c7ecdf"))
	draw_line(Vector2(14,-4),Vector2(27,-10),Color("#f4f1c6"),0.85,true)
	draw_line(Vector2(9,-5),Vector2(12,0),GOLD,1.35,true)
	draw_line(Vector2(7,0),Vector2(11,-3),INK,1.4,true)
	# Ink-black topknot, face in the shadow of a broad bamboo hat.
	_shape([-5,-18,1,-21,6,-17,4,-12,1,-10,-3,-13],Color("#b8a07c"))
	_shape([-6,-19,2,-20,6,-18,3,-16,-2,-15,-3,-11,-7,-13],INK)
	_shape([-14,-17,-6,-21,-1,-26,4,-23,8,-19,15,-16,6,-15,-6,-16],Color("#dcc798"))
	_shape([-14,-17,-4,-19,1,-24,0,-18,8,-17,15,-16,4,-16,-4,-15],Color("#839b8c"))
	draw_line(Vector2(-13,-17),Vector2(12,-16),Color("#f4db9c"),1.05,true)
	draw_line(Vector2(-1,-25),Vector2(7,-19),Color("#fff1cd"),0.8,true)

func _hero_shield() -> void:
	draw_arc(Vector2(0,-5),25,clock*0.4,clock*0.4+TAU-0.12,54,Color(JADE,0.78),1.5,true)
	draw_circle(Vector2(0,-5),24,Color(JADE,0.07),true,-1,true)

func _bar(p:Vector2,w:float,ratio:float,col:Color) -> void:
	draw_rect(Rect2(p.x-w*0.5-1,p.y-1,w+2,4),Color("#071318d9"))
	draw_rect(Rect2(p.x-w*0.5,p.y,w*clampf(ratio,0,1),2),col)

func _enemy(e:Dictionary,frame:Dictionary={}) -> void:
	var p:Vector2=e.pos
	var base:=field_origin+p*field_scale
	if not frame.is_empty():
		ArtAssets.draw_frame(self, frame, base, field_scale)
		return
	var kind:String=str(e.kind)
	var big:=_major(e)
	var elite:=bool(e.get("elite",false))
	var radius:=_visual_radius(e)
	var s:=radius/12.0
	var step:=sin(clock*5.0+float(e.get("id",0))*1.91)
	var move_side:float=1 if battle.hero_pos.x>=p.x else -1
	var rim:=_enemy_rim(kind,big,elite)
	_enemy_windup(e)
	if big:
		draw_set_transform(base,0,Vector2(s,s*0.45)*field_scale)
		draw_circle(Vector2(0,8),13,Color("#030d12ab"),true,-1,true)
	draw_set_transform(base+Vector2(0,step*s*0.68)*field_scale,0,Vector2(move_side*s,s)*field_scale)
	if big:
		_boss_mark(rim)
		_shape([-15,-4,-20,-14,-13,-13,-10,-6,-8,-16,-3,-12,0,-18,3,-11,10,-16,10,-7,19,-14,17,-5,12,1,14,12,6,9,1,15,-5,10,-13,13,-11,4],rim.darkened(0.56))
		_shape([-12,-7,-7,-5,-5,-10,0,-7,5,-10,8,-5,13,-7,9,1,5,8,0,11,-7,6],rim.lerp(Color("#d0c7ac"),0.45))
		_shape([-9,-2,-3,-1,0,2,-5,2],Color("#471f35"))
		_shape([9,-2,3,-1,0,2,5,2],Color("#471f35"))
		_shape([-5,6,0,2,5,6,2,4,0,8,-2,4],Color("#593544"))
		draw_line(Vector2(-10,-7),Vector2(-17,-13),GOLD,1.0,true)
		draw_line(Vector2(10,-7),Vector2(17,-13),GOLD,1.0,true)
	else:
		var index := FoeAtlas.index_for(kind)
		var unit := FoeAtlas.CELL * FoeAtlas.ZOOM
		draw_texture_rect_region(foe_texture, Rect2(-24,-24,48,48), Rect2(index*unit,0,unit,unit))
	_enemy_status(e,radius,rim,big,elite)

func _visual_radius(e: Dictionary) -> float:
	return clampf(float(e.get("radius",12)),8,45)

func _enemy_rim(kind: String, big: bool, elite: bool) -> Color:
	if big:
		var colors := {"boss1":"#f39867","boss2":"#c594eb","boss3":"#e0c78b","boss4":"#ec8295","boss5":"#bd91de","boss6":"#f7778c"}
		return Color(colors.get(kind,"#f18077"))
	if elite: return Color("#c5a2ec")
	if kind in ["mage","shaman","totem","pillar"]: return Color("#cfaae7")
	if kind in ["wolf","runner","hound"]: return Color("#f6af84")
	if kind in ["brute","guard","tank"]: return Color("#d9b477")
	if kind=="bomber": return Color("#97dfaa")
	return Color("#ddb395")

func _enemy_windup(e: Dictionary) -> void:
	if str(e.get("mode",""))!="windup":
		return
	_world_transform()
	var p:Vector2=e.pos
	var charge_dir:Vector2=e.get("dir",Vector2.RIGHT)
	var end:=p+charge_dir*64
	draw_dashed_line(p,end,Color(GOLD,0.86),1.7,4.0,true,true)
	draw_line(end,end-charge_dir.rotated(0.48)*8,GOLD,1.5,true)
	draw_line(end,end-charge_dir.rotated(-0.48)*8,GOLD,1.5,true)

func _boss_mark(rim: Color) -> void:
	draw_arc(Vector2.ZERO,19.5,clock*0.45,clock*0.45+TAU-0.14,50,Color(rim,0.59),0.8,true)
	for i in 4:
		var dir:=Vector2.from_angle(clock*0.45+i*TAU/4)
		draw_line(dir*17.8,dir*21.0,rim,1,true)

func _enemy_art_status(e: Dictionary) -> void:
	var big:=_major(e)
	var elite:=bool(e.get("elite",false))
	var radius:=_visual_radius(e)
	var rim:=_enemy_rim(e.kind,big,elite)
	var s:=radius/12.0
	var side:=1.0 if battle.hero_pos.x>=e.pos.x else -1.0
	draw_set_transform(field_origin+e.pos*field_scale,0,Vector2(side*s,s)*field_scale)
	if big:
		_boss_mark(rim)
	_enemy_status(e,radius,rim,big,elite)

func _enemy_status(e: Dictionary, radius: float, rim: Color, big: bool, elite: bool) -> void:
	if float(e.get("shield",0))>0:
		draw_arc(Vector2.ZERO,15,-2.6,2.6,30,Color(JADE,0.86),1.3,true)
	if float(e.get("freeze",0))>0:
		var frost:=PackedVector2Array()
		for i in 7: frost.append(Vector2.from_angle(i*TAU/6)*14)
		draw_polyline(frost,Color("#b0ecfb"),1.2,true)
	elif float(e.get("burn_time",0))>0:
		draw_arc(Vector2.ZERO,13,0.1,2.95,24,Color("#f6a174"),1.4,true)
	if float(e.get("flash",0))>0:
		draw_arc(Vector2.ZERO,12,-2.8,-0.55,16,Color("#fff3d1"),1.45,true)
	if big or elite or float(e.hp)<float(e.max_hp):
		_world_transform()
		_bar(e.pos+Vector2(0,-radius*1.45-4),maxf(20,radius*2.0),float(e.hp)/maxf(1.0,e.max_hp),rim)

func _draw_thunder(p: Vector2, to: Vector2, remain: float) -> bool:
	if reduced_effects:
		return false
	var arc := art.sample("vfx_thunder_arc", "arc", false, 0.0, 1.0-remain)
	var hit := art.sample("vfx_thunder_hit", "hit", false, 0.0, 1.0-remain)
	if arc.is_empty() or hit.is_empty():
		return false
	var delta := to - p
	if delta != Vector2.ZERO:
		var scale := Vector2(delta.length() / (arc.end.x-arc.anchor.x), 1.0 / arc.density) * field_scale
		draw_set_transform_matrix(ArtAssets.anchored_transform(field_origin+p*field_scale, arc.anchor, scale, delta.angle()))
		var source: Rect2 = arc.rect
		draw_texture_rect_region(arc.texture, Rect2(Vector2.ZERO, source.size), source)
	ArtAssets.draw_frame(self, hit, field_origin+to*field_scale, field_scale)
	_world_transform()
	return true

func _effect(e:Dictionary) -> void:
	var p:Vector2=e.get("pos",Vector2.ZERO)
	var to:Vector2=e.get("to",p)
	var kind:String=e.get("kind","ring")
	var color:Color=e.get("color",JADE)
	var r:=maxf(2.0,float(e.get("radius",14.0)))
	var life:=float(e.get("life",1))
	var max_life:=maxf(0.01,float(e.get("max_life",1)))
	var remain:=clampf(life/max_life,0,1) if is_finite(max_life) else 1.0
	match kind:
		"line":
			if e.get("visual", "") == "thunder" and _draw_thunder(p, to, remain):
				return
			var dir:Vector2=(to-p).normalized()
			if dir==Vector2.ZERO: return
			var mid:=p.lerp(to,0.68)
			var width:=2.3+remain*1.7
			draw_colored_polygon(PackedVector2Array([p,mid+dir.orthogonal()*width,to,mid-dir.orthogonal()*width*0.45]),Color(color,0.37+remain*0.36))
			draw_line(p,to,Color(color.lightened(0.65),0.52+remain*0.47),1.0+remain*0.7,true)
			if reduced_effects: return
			for i in 4:
				var ray:=Vector2.from_angle(i*TAU/4+0.5)
				draw_line(to+ray*3,to+ray*(4+(1-remain)*9),Color(color,remain),1.3,true)
		"warn":
			var pulse:float=0.58+0.42*sin(clock*7.0)
			draw_circle(p,r,Color(color,0.08+0.07*pulse),true,-1,true)
			draw_arc(p,r,0,TAU,80,Color(color,0.90),1.8,true)
			draw_arc(p,maxf(1,r*(1-remain)),0,TAU,64,Color(color,0.66),1,true)
			for i in 8:
				var ray:=Vector2.from_angle(i*TAU/8)
				draw_line(p+ray*r,p+ray*(r-5),color,1.2,true)
			draw_line(p+Vector2(0,-5),p, color,1.6,true)
			draw_circle(p+Vector2(0,3.5),1,color,true,-1,true)
		"ring","wave","safe","pool":
			if reduced_effects and kind=="ring":
				draw_arc(p,r,0,TAU,28,Color(color,remain*.65),1.0,true)
				return
			if kind=="pool" and e.get("friendly",false):
				# Friendly ground effects leave the centre clear for enemy attack tells.
				for i in 5:
					var arc_start:=i*TAU/5+clock*.18
					draw_arc(p,r,arc_start,arc_start+.46,18,Color(color,.36),1.4,true)
					var ember:=Vector2.from_angle(arc_start*1.4)*r*.73
					draw_line(p+ember,p+ember+Vector2(2,-4),Color(color,.66),1.2,true)
				return
			if kind=="wave": r=maxf(1,r*(1.0-remain))
			var edge:float=0.52+remain*0.45
			if kind!="ring": draw_circle(p,r,Color(color,0.05+remain*0.055),true,-1,true)
			draw_arc(p,r,0,TAU,76,Color(color,edge),2.0,true)
			draw_arc(p,maxf(1,r-4.5),0,TAU,76,Color(color,0.30),0.9,true)
			if kind=="pool":
				for i in 4:
					var bubble:=p+Vector2.from_angle(i*2.04)*r*(0.2+0.13*i)
					draw_arc(bubble,2.6+sin(clock*2+i),0,TAU,12,Color(color,edge),0.8,true)
			elif kind=="safe":
				var sigil:=PackedVector2Array([p+Vector2(0,-9),p+Vector2(7,-6),p+Vector2(6,1),p+Vector2(0,8),p+Vector2(-6,1),p+Vector2(-7,-6),p+Vector2(0,-9)])
				draw_polyline(sigil,color,1.6,true)
			for i in 6:
				var ray:=Vector2.from_angle(i*TAU/6+clock*0.2)
				draw_line(p+ray*(r-3),p+ray*(r+2.5),Color(color,edge),1.2,true)
		"chest":
			draw_circle(p,18,Color(GOLD,0.11),true,-1,true)
			draw_arc(p,16,0,TAU,42,Color(GOLD,0.53),0.9,true)
			draw_colored_polygon(PackedVector2Array([p+Vector2(-9,-1),p+Vector2(-6,-7),p+Vector2(6,-7),p+Vector2(9,-1)]),GOLD)
			draw_rect(Rect2(p+Vector2(-9,0),Vector2(18,8)),Color("#a47d4c"))
			draw_line(p+Vector2(-9,1),p+Vector2(9,1),GOLD,1.1,true)
			draw_rect(Rect2(p+Vector2(-1.7,-1),Vector2(3.4,5)),Color("#fff1b3"))
		"gem","orb","shrine":
			var y:=sin(clock*3+p.x)*1.5
			var middle:=p+Vector2(0,y)
			var h:=7.0 if kind=="gem" else (10.0 if kind=="orb" else 15.0)
			draw_circle(middle,h*1.45,Color(color,0.09),true,-1,true)
			draw_colored_polygon(PackedVector2Array([middle+Vector2(0,-h),middle+Vector2(h*0.65,0),middle+Vector2(0,h),middle+Vector2(-h*0.65,0)]),color.darkened(0.30))
			draw_colored_polygon(PackedVector2Array([middle+Vector2(0,-h),middle+Vector2(0,h*0.36),middle+Vector2(-h*0.65,0)]),color.lightened(0.43))
			if kind!="gem": draw_arc(middle,h+4,clock,clock+TAU-0.55,40,Color(color,0.7),1.2,true)
			if kind=="shrine": draw_arc(p,r,0,TAU,60,Color(color,0.48),1.0,true)
		"shot":
			var dir:Vector2=e.get("velocity",to-p)
			dir=dir.normalized()
			if dir==Vector2.ZERO: dir=Vector2.RIGHT
			var tail:=p-dir*(r+7)
			draw_colored_polygon(PackedVector2Array([p+dir*r, p+dir.orthogonal()*r*0.60, tail,p-dir.orthogonal()*r*0.60]),color)
			draw_circle(p,maxf(1.5,r*0.4),color.lightened(0.66),true,-1,true)
		_:
			draw_arc(p,r,0,TAU,32,Color(color,remain),1.6,true)
