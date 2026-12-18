extends Button

const Catalog = preload("res://domain/catalog.gd")
const UI = preload("res://interface/atelier.gd")
const ELEMENTS := {"wind":"疾风","fire":"烈焰","frost":"寒冰","thunder":"雷霆","holy":"圣光","earth":"大地","blood":"血煞"}
const PALETTE := {"wind":"#8adbbf","fire":"#f0a073","frost":"#95d9ec","thunder":"#c6a2ed","holy":"#edcf85","earth":"#dfb98c","blood":"#ed97a1","common":"#76caa6","rare":"#85c9ee","epic":"#c59af2","legend":"#eab879"}
var ink := Color("#10222a")
var accent := UI.GOLD
var rim := UI.GOLD
var emblem := "seal"
var tall := false
var display_height := 0
var title_text := ""
var note := ""
var kind_text := ""
var number := ""

func setup(action:Dictionary, campaign, callback:Callable, serif:Font) -> Button:
	var id:=str(action.id)
	var path:=id.split("/")
	title_text=str(action.label)
	note=str(action.get("detail",""))
	disabled=not action.get("enabled",true)
	tooltip_text=title_text+"\n"+note
	accessibility_name=title_text
	accessibility_description=note
	set_meta("action_id",id)
	size_flags_horizontal=Control.SIZE_EXPAND_FILL
	mouse_default_cursor_shape=Control.CURSOR_ARROW if disabled else Control.CURSOR_POINTING_HAND
	focus_mode=Control.FOCUS_ALL
	flat=true
	for style in ["normal","hover","pressed","disabled","focus","hover_pressed"]:
		add_theme_stylebox_override(style,StyleBoxEmpty.new())
	var item:Dictionary={}
	match path[0]:
		"pick":
			var picked=campaign.offers[int(path[2])]
			if campaign.choice in ["starter","skill","w10"]:
				tall=true
				emblem=str(picked)
				var route:Dictionary=Catalog.BUILD_ROUTES[Catalog.SKILL_BUILD_KEYS[picked]]
				var skill:Dictionary=Catalog.HERO_SKILLS[picked]
				accent=Color(PALETTE.get(route.elem,"#edcf85"))
				rim=accent
				kind_text=route.name
				number=title_text.get_slice(" · ",1)
				title_text=skill.name
				note=str(skill.descriptions[clampi(number.trim_prefix("Lv.").to_int(),1,5)-1]).replace("（当前 "+number+"）","").replace("（"+number+"）","")
			elif picked is Dictionary and picked.has("type"):
				item=picked
		"buy":
			display_height=62
			for offer:Dictionary in campaign.shop:
				if str(offer.uid)==path[1]:
					item=offer.item
					number="已购" if offer.bought else "%d 金" % offer.cost
					break
		"inspect","transfer":
			var pool:Array=campaign.get(path[1])
			item=pool[int(path[2])]
			kind_text={"gear":"已装备","bag":"背包","stash":"暂存"}.get(path[1],"")
		"refresh","redraw": emblem="refresh"
		"bet": emblem="chest"
	if not item.is_empty():
		_item_look(item)
		if path[0] in ["buy","pick","inspect"]:
			tall=true
			title_text=str(item.name)
			if int(item.get("enhanceLv",0))>0: title_text+=" +%d"%item.enhanceLv
	if campaign.choice=="inventory" and not campaign.selected_item.is_empty() and path[0]!="cancel":
		_item_look(campaign.selected_item)
	if path[0]=="pay" and campaign.buy_index>=0:
		_item_look(campaign.shop[campaign.buy_index].item)
	if disabled:
		accent=accent.lerp(Color("#667779"),0.48)
		rim=rim.lerp(Color("#647274"),0.56)
	custom_minimum_size=Vector2(0,222+display_height if tall else (80 if path[0] in ["refresh","cancel"] else 126))
	_labels(serif)
	pressed.connect(callback)
	mouse_entered.connect(queue_redraw)
	mouse_exited.connect(queue_redraw)
	focus_entered.connect(queue_redraw)
	focus_exited.connect(queue_redraw)
	return self

func _item_look(item:Dictionary) -> void:
	var elem:=str(item.get("elem",""))
	var rarity:=str(item.get("rarity",""))
	var item_type:=str(item.get("type",""))
	emblem=elem if not elem.is_empty() else ("pill" if item_type=="pill" else "chest")
	if item_type=="gear":
		var key:=str(item.get("key",""))
		emblem="pendant"
		if key.contains("sword") or key.contains("edge") or key.contains("needle") or key.contains("rod"): emblem="swordlance"
		elif key.contains("maul"): emblem="stomp"
		elif key.contains("cord") or key.contains("tassel"): emblem="cord"
		elif key.contains("mirror") or key.contains("disc") or key.contains("bead"): emblem="mirror"
		elif key.contains("bracer") or key.contains("mail") or key.contains("guard"): emblem="guard"
		elif key.contains("bow"): emblem="bow"
		elif key.contains("fan"): emblem="fan"
	accent=Color(PALETTE.get(elem,"#e3c58a"))
	rim=Color(PALETTE[rarity]) if PALETTE.has(rarity) else accent
	var grades:=PackedStringArray()
	if not kind_text.is_empty(): grades.append(kind_text)
	if Catalog.GEAR_RARITY_LABELS.has(rarity): grades.append(Catalog.GEAR_RARITY_LABELS[rarity])
	if ELEMENTS.has(elem): grades.append(ELEMENTS[elem])
	if item_type=="seal": grades.append("%d 星灵印"%int(item.get("star",1)))
	elif item_type=="gear": grades.append("构装")
	elif item_type=="pill": grades.append("丹药")
	kind_text=" · ".join(grades)

func _label(value:String,pixels:int,color:Color,left:float,top:float,right:float,height:float,alignment:HorizontalAlignment=HORIZONTAL_ALIGNMENT_LEFT) -> Label:
	var node:=UI.label(value,pixels,color)
	node.horizontal_alignment=alignment
	node.vertical_alignment=VERTICAL_ALIGNMENT_CENTER
	node.anchor_right=1.0
	node.offset_left=left
	node.offset_right=-right
	node.offset_top=top
	node.offset_bottom=top+height
	node.text_overrun_behavior=TextServer.OVERRUN_TRIM_ELLIPSIS
	node.clip_text=true
	add_child(node)
	return node

func _labels(serif:Font) -> void:
	var title_col:=UI.PALE if disabled else Color("#f2e8cd")
	if tall:
		_label(kind_text,14,rim.lightened(0.12),16,8,59,21)
		_label(number,16,UI.GOLD if not disabled else UI.PALE,0,8,15,21,HORIZONTAL_ALIGNMENT_RIGHT)
		var name_tag:=_label(title_text,26,title_col,10,91+display_height*0.62,10,38,HORIZONTAL_ALIGNMENT_CENTER)
		name_tag.add_theme_font_override("font",serif)
		var desc:=_label(note,16,Color("#bed0c9"),17,139+display_height*0.62,17,80+display_height*0.32)
		desc.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
		desc.vertical_alignment=VERTICAL_ALIGNMENT_TOP
		desc.max_lines_visible=4 if display_height>0 else 3
	else:
		var y:=12.0 if kind_text.is_empty() else 30.0
		if not kind_text.is_empty(): _label(kind_text,14,rim,57,7,13,20)
		var name_tag:=_label(title_text,21,title_col,57,y,12,28)
		name_tag.add_theme_font_override("font",serif)
		var desc:=_label(note,15,UI.PALE,57,y+30,15,custom_minimum_size.y-y-36)
		desc.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
		desc.max_lines_visible=3
		desc.vertical_alignment=VERTICAL_ALIGNMENT_TOP

func _draw() -> void:
	var w:=size.x
	var h:=size.y
	var cut:=10.0 if tall else 7.0
	var hot:=not disabled and (is_hovered() or has_focus())
	var fill:=ink.lerp(accent,0.13 if hot else 0.05)
	if button_pressed: fill=fill.lightened(0.08)
	var edges:=PackedVector2Array([Vector2(0,cut),Vector2(cut,0),Vector2(w-1,0),Vector2(w-1,h-cut),Vector2(w-cut,h-1),Vector2(0,h-1)])
	draw_polygon(edges,PackedColorArray([fill.lerp(accent,0.08),fill.lerp(accent,0.10),fill,ink,ink,fill]))
	var outline:=edges.duplicate()
	outline.append(edges[0])
	draw_polyline(outline,rim if hot else Color(rim,0.48),2.0 if has_focus() else 1.0,true)
	draw_line(Vector2(cut,1.5),Vector2(w*0.69,1.5),Color(rim,0.9),2.2,true)
	if tall:
		var center:=Vector2(w*0.50,62+display_height*0.39)
		var radius:=24.0+display_height*0.22
		draw_line(Vector2(17,center.y),center-Vector2(35,0),Color(accent,0.25),0.8,true)
		draw_line(center+Vector2(35,0),Vector2(w-17,center.y),Color(accent,0.25),0.8,true)
		for signum in [-1,1]:
			var mark:=center+Vector2(signum*(radius+9),0)
			draw_colored_polygon(PackedVector2Array([mark+Vector2(0,-2),mark+Vector2(2,0),mark+Vector2(0,2),mark+Vector2(-2,0)]),accent)
		draw_line(Vector2(16,133+display_height*0.62),Vector2(w-16,133+display_height*0.62),Color(rim,0.24),0.75,true)
		_medallion(center,1.03+display_height*0.007)
	else:
		_medallion(Vector2(28,31),0.60)
	draw_set_transform(Vector2.ZERO,0,Vector2.ONE)

func _medallion(center:Vector2,s:float) -> void:
	draw_set_transform(center,0,Vector2.ONE*s)
	for r in [28,23,18]:
		draw_circle(Vector2.ZERO,r,Color(accent,0.034),true,-1,true)
	draw_arc(Vector2.ZERO,25,-2.8,0.1,45,Color(accent,0.46),0.85,true)
	draw_arc(Vector2.ZERO,25,0.34,3.0,45,Color(accent,0.46),0.85,true)
	draw_arc(Vector2.ZERO,21,0,TAU,60,Color(accent,0.21),0.7,true)
	match emblem:
		"blades","wind":
			for i in 3:
				draw_set_transform(center,TAU*i/3,Vector2.ONE*s)
				_mark([-2,-3,0,-12,7,-18,5,-9,2,-4],true)
			draw_set_transform(center,0,Vector2.ONE*s)
			draw_circle(Vector2.ZERO,2.1,accent,true,-1,true)
		"firewave","fire":
			_mark([-11,10,-13,3,-8,-7,-6,0,1,-7,2,-18,10,-10,13,-3,11,7,5,13,-3,14,-9,10],false)
			_mark([-6,8,-1,3,2,-5,7,2,6,7,1,11],true)
		"nova","frost":
			for i in 6:
				draw_set_transform(center,i*TAU/6,Vector2.ONE*s)
				_mark([0,0,0,-16],false)
				_mark([-4,-10,0,-6,4,-10],false)
		"thunder":
			_mark([4,-17,-11,3,-1,2,-5,18,13,-6,3,-4],true)
		"berserk","blood":
			_mark([0,-16,11,-1,11,7,6,13,-1,15,-8,10,-11,3,-3,-6,0,-16],false)
			_mark([-4,6,0,1,2,-5,5,2,3,8,-1,10],true)
		"stomp","earth":
			_mark([-10,-10,1,-15,9,-7,-1,-1],true)
			_mark([2,-2,-8,11],false)
			_mark([-15,13,-6,11,-2,14,1,9,5,11,13,8],false)
		"swordlance":
			_mark([-5,5,6,-10,16,-16,11,-4,-2,8],true)
			_mark([-9,2,1,11],false)
			_mark([-5,7,-12,16],false)
			_mark([-14,-1,-6,-8],false)
		"sunward","holy":
			draw_arc(Vector2(0,-1),7,0,TAU,30,accent,1.7,true)
			for i in 8:
				var ray:=Vector2.from_angle(i*TAU/8)
				draw_line(ray*10,ray*(16 if i%2==0 else 13),accent,1.4,true)
		"refresh":
			draw_arc(Vector2.ZERO,12,-1.5,3.8,42,accent,2.1,true)
			_mark([-5,-14,2,-12,-2,-7],false)
		"cord":
			_mark([-15,-3,-9,-8,0,-7,9,-10,15,-7,7,-3,-1,-1,-10,1,-15,-3],false)
			_mark([-7,1,-3,4,-5,13,-1,10,1,3,6,2,11,9,14,9,9,0],false)
			draw_circle(Vector2(1,-4),2.4,accent,true,-1,true)
		"mirror":
			draw_arc(Vector2(0,-3),10,0,TAU,44,accent,1.8,true)
			draw_arc(Vector2(0,-3),7.3,-1.9,0.7,24,accent,0.9,true)
			_mark([-2,7,-4,15,0,17,3,7],true)
		"guard":
			_mark([0,-15,12,-9,10,3,6,9,0,15,-6,10,-10,4,-12,-9,0,-15],false)
			_mark([-6,-5,0,-8,6,-5,0,-1,-6,-5],true)
			_mark([0,-1,0,8],false)
		"pendant":
			_mark([-8,-14,0,-8,9,-15],false)
			_mark([0,-9,9,0,5,8,0,12,-7,7,-9,0,0,-9],false)
			_mark([0,-3,3,1,0,5,-3,1],true)
			_mark([0,12,0,17],false)
		"bow":
			_mark([-10,-13,-5,-14,5,-7,10,0,11,11,8,15,-10,-13],false)
			_mark([-13,10,8,-9,4,-8,8,-9,6,-4],false)
		"fan":
			_mark([0,14,-15,-4,-11,-10,-3,-13,6,-12,13,-8,16,-2,0,14],false)
			for x in [-10,-4,4,10]: draw_line(Vector2(0,12),Vector2(x,-9),accent,0.9,true)
		"pill":
			_mark([-5,-13,5,-13,5,-7,10,1,12,8,8,13,-8,13,-12,8,-10,1,-5,-7,-5,-13],false)
			_mark([-10,3,9,3],false)
		"chest":
			_mark([-14,-3,-10,-10,9,-10,14,-3,14,11,-14,11,-14,-3,14,-3],false)
			_mark([-3,-2,3,-2,3,3,-3,3],true)
		_:
			_mark([0,-14,13,0,0,14,-13,0,0,-14],false)
			_mark([0,-6,5,0,0,6,-5,0],true)

func _mark(coords:Array,filled:bool) -> void:
	var pts:=PackedVector2Array()
	for j in range(0,coords.size(),2): pts.append(Vector2(coords[j],coords[j+1]))
	if filled:
		draw_colored_polygon(pts,accent)
	else:
		draw_polyline(pts,accent,1.65,true)
