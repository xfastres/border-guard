extends Node2D

var far_texture: Texture2D
var has_floor := false
## The fixed scenery is retained by Godot between repaints.
var in_battle := false
var late_wave := false
var ink := Color("#081c25")
var jade := Color("#80c5ad")
var brass := Color("#c9a86d")
var rng := RandomNumberGenerator.new()
var wash_texture:ImageTexture

func _ready() -> void:
	var noise:=FastNoiseLite.new()
	noise.seed=7241
	noise.frequency=0.027
	noise.fractal_octaves=4
	var wash:=Image.create(320,200,false,Image.FORMAT_RGBA8)
	for y in wash.get_height():
		for x in wash.get_width():
			var v:=noise.get_noise_2d(x,y*1.7)
			var dye:=Color("#c3dbbc") if v>0 else Color("#031119")
			dye.a=absf(v)*(0.18 if v>0 else 0.28)
			wash.set_pixel(x,y,dye)
	wash_texture=ImageTexture.create_from_image(wash)

func _draw() -> void:
	rng.seed = 72310
	if in_battle and far_texture != null:
		draw_texture_rect(far_texture, Rect2(0,0,960,600), false)
		if has_floor:
			return
	else:
		_draw_sky()
	if not in_battle or not has_floor:
		_draw_old_ground()
	if wash_texture: draw_texture_rect(wash_texture,Rect2(-4,-4,968,608),false)
	# A light dusting of broken print and dry-ink flecks ties the layers together.
	for i in 1700:
		var p := Vector2(rng.randf_range(-30,990),rng.randf_range(-20,620))
		draw_line(p,p+Vector2(rng.randf_range(0.4,2.7),0),Color(0.70,0.81,0.73,rng.randf_range(0.018,0.07)),0.7)

func _draw_sky() -> void:
	var sky := Color("#0b222c") if not late_wave else Color("#271b31")
	var haze := Color("#386164") if not late_wave else Color("#5c424c")
	var bounds := PackedVector2Array([Vector2(-1800,-1200), Vector2(2700,-1200),Vector2(2700,1200),Vector2(-1800,1200)])
	draw_colored_polygon(bounds, sky)
	_gradient_rect(Rect2(-800,-180,2560,930),sky,haze.darkened(0.36))
	_stars()
	var moon := Vector2(709,120) if not in_battle else Vector2(818,41)
	var radius := 51.0 if not in_battle else 36.0
	_moon(moon,radius)
	if not in_battle:
		_landscape(Vector2(0,0),1.0)
	else:
		_landscape(Vector2(0,-73),0.66)

func _draw_old_ground() -> void:
	var floor_y := 271 if not in_battle else 108
	_gradient_rect(Rect2(-800,floor_y,2560,620-floor_y),Color("#1d373900"), Color("#08191eff"))
	_stone()
	if in_battle:
		_astrarium(Vector2(480,302),241,0.50)
	else:
		_astrarium(Vector2(664,400),166,0.57)
	_front_islands()

func _gradient_rect(rect:Rect2, top:Color, bottom:Color) -> void:
	var a := rect.position
	var b := rect.end
	draw_polygon(PackedVector2Array([a,Vector2(b.x,a.y),b,Vector2(a.x,b.y)]),PackedColorArray([top,top,bottom,bottom]))

func _stars() -> void:
	for i in 172:
		var p := Vector2(rng.randf_range(-100,1060),rng.randf_range(-40,395))
		var value := rng.randf_range(0.17,0.61) * clampf((440-p.y)/410.0,0.1,1)
		draw_circle(p,rng.randf_range(0.36,1.22),Color(brass,value),true,-1,true)
		if i%26 == 0:
			draw_line(p-Vector2(2.9,0),p+Vector2(2.9,0),Color(brass,value),0.7,true)
			draw_line(p-Vector2(0,4),p+Vector2(0,4),Color(brass,value),0.7,true)
	for start in [Vector2(52,34),Vector2(401,30),Vector2(830,120)]:
		var p:Vector2 = start
		for i in 6:
			var q := p+Vector2(rng.randf_range(9,27),rng.randf_range(-15,21))
			draw_line(p,q,Color(brass,0.20),0.75,true)
			draw_circle(p,1.45,Color(brass,0.71),true,-1,true)
			p=q

func _moon(p:Vector2,r:float) -> void:
	for i in range(13,0,-1):
		draw_circle(p,r+i*2.7,Color(0.88,0.78,0.50,0.013),true,-1,true)
	draw_circle(p,r,Color("#d1c99e"),true,-1,true)
	draw_arc(p,r+8,0,TAU,135,Color(brass,0.41),0.8,true)
	draw_arc(p,r+12,-2.38,-0.3,60,Color(brass,0.32),0.7,true)
	for i in 330:
		var q := Vector2.from_angle(rng.randf()*TAU)*sqrt(rng.randf())*r*0.97
		var a := rng.randf_range(0.05,0.23)
		draw_line(p+q,p+q+Vector2(rng.randf_range(0.4,2.1),0),Color(0.28,0.38,0.34,a),0.7)
	draw_arc(p,r-1,0.35,3.9,96,Color("#e8ddb0"),1.5,true)

func _landscape(offset:Vector2,compress:float) -> void:
	draw_set_transform(offset,0,Vector2(1,compress))
	# The skyline is composed as an ink landscape. Broad saddles, isolated needles
	# and broken ledges give each range its own contour.
	_range([-120,155,-40,131,19,141,58,105,78,112,103,91,132,104,161,146,214,165,261,159,301,138,340,143,384,119,405,133,446,139,482,121,504,99,525,106,552,145,581,151,609,137,639,152,670,159,714,191,755,177,781,157,810,137,849,98,867,103,897,73,932,87,957,120,1002,133,1080,98],Color("#547170"),Color("#2d494b"),0)
	_range([-120,195,-45,139,-9,147,36,118,53,127,68,116,71,155,94,165,121,179,149,159,180,175,230,192,284,204,312,182,338,192,372,181,390,156,409,158,422,128,441,134,453,167,476,169,495,188,545,211,604,194,625,174,644,185,678,162,698,167,729,193,783,184,808,161,858,176,882,143,920,137,933,122,952,125,981,158,1080,142],Color("#395a5b"),Color("#203a40"),1)
	_range([-120,202,-55,174,-27,181,8,146,29,149,49,160,67,163,89,195,120,202,142,194,160,214,181,215,213,232,236,225,271,243,326,237,361,254,405,253,441,233,486,239,505,229,552,236,579,222,606,225,627,210,659,214,683,188,705,182,721,200,744,204,757,190,784,194,800,180,817,178,830,180,840,205,870,196,891,164,912,162,933,144,954,149,976,132,1010,145,1080,125],Color("#254348"),Color("#19343b"),2)
	_pagoda(offset+Vector2(814,180*compress),0.79*compress,Color("#122c32"))
	_pagoda(offset+Vector2(180,215*compress),0.37*compress,Color("#18363b"))
	draw_set_transform(Vector2.ZERO,0,Vector2.ONE)

func _range(profile:Array,top_col:Color,bottom_col:Color,layer:int) -> void:
	var ridge:=PackedVector2Array()
	for i in range(0,profile.size()-2,2):
		var a:=Vector2(profile[i],profile[i+1])
		var b:=Vector2(profile[i+2],profile[i+3])
		ridge.append(a)
		var steps:=maxi(1,ceili(a.distance_to(b)/7.0))
		for j in range(1,steps):
			var middle:=a.lerp(b,float(j)/steps)
			middle.y+=rng.randf_range(-2.8,2.8)
			ridge.append(middle)
	ridge.append(Vector2(profile[-2],profile[-1]))
	var floor_y:=305.0+layer*36
	for j in range(ridge.size()-1):
		var a:=ridge[j]
		var b:=ridge[j+1]
		draw_polygon(PackedVector2Array([a,b,Vector2(b.x,floor_y),Vector2(a.x,floor_y)]),PackedColorArray([top_col,top_col,bottom_col,bottom_col]))
		if b.y<a.y and j%3!=0:
			var delta:=Vector2(rng.randf_range(-9,2),rng.randf_range(6,19))
			draw_line(a+Vector2(0,1),a+delta,Color(0.67,0.73,0.61,0.08+layer*0.018),0.75,true)
			if j%5==0: draw_line(a,b,Color(0.78,0.80,0.64,0.21),0.8,true)
	# Broken vertical faces, talus and washes follow the folds of each mountain.
	for i in range(2,profile.size()-3,2):
		var tip:=Vector2(profile[i],profile[i+1])
		var left:=Vector2(profile[i-2],profile[i-1])
		var right:=Vector2(profile[i+2],profile[i+3])
		if tip.y>=left.y or tip.y>=right.y: continue
		var h:=minf(62,(floor_y-tip.y)*0.65)
		var foot:=tip+Vector2(-rng.randf_range(6,19),h)
		var ledge:=tip.lerp(left,0.67)
		var ridge_half:=tip+Vector2(1,h*0.38)
		var silhouette:=PackedVector2Array([tip,ridge_half,foot,ledge+Vector2(-3,12),ledge])
		draw_colored_polygon(silhouette,Color(0.61,0.68,0.58,0.075))
		var spine:=PackedVector2Array([tip,ridge_half,foot])
		draw_polyline(spine,Color(0.08,0.19,0.21,0.35),0.8,true)
		for k in 5:
			var start:=ledge.lerp(tip,0.1+k*0.16)+Vector2(0,3)
			draw_line(start,start+Vector2(-3,h*(0.15+k*0.035)),Color(0.11,0.23,0.24,0.29),0.7,true)
	if layer==2:
		_gradient_rect(Rect2(-120,floor_y,1200,780),bottom_col,Color("#0c2229"))
	for i in 12:
		var p:=Vector2(rng.randf_range(-30,970),rng.randf_range(232,280)+layer*15)
		var width:=rng.randf_range(35,108)
		var wash:=PackedVector2Array([p-Vector2(width,0),p+Vector2(-width*0.35,-2),p+Vector2(width*0.35,0),p+Vector2(width,0.7),p+Vector2(width*0.24,2.4),p+Vector2(-width*0.35,1)])
		draw_colored_polygon(wash,Color(0.64,0.76,0.7,0.038))

func _pagoda(base:Vector2,s:float,c:Color) -> void:
	draw_set_transform(base,0,Vector2(s,s))
	draw_colored_polygon(PackedVector2Array([Vector2(-39,8),Vector2(-27,1),Vector2(-14,-2),Vector2(11,-3),Vector2(31,2),Vector2(47,11),Vector2(9,14)]),c)
	draw_rect(Rect2(-12,-26,24,28),c)
	for j in 3:
		var y := -14.0-j*16
		var w := 24.0-j*4.6
		draw_rect(Rect2(-w*0.35,y-14,w*0.70,14),c)
		var roof := PackedVector2Array([Vector2(-w,y-3),Vector2(-w*0.72,y-3),Vector2(-5,y-9),Vector2(0,y-13),Vector2(5,y-9),Vector2(w*0.72,y-3),Vector2(w,y-5),Vector2(w*0.85,y),Vector2(0,y+1.5),Vector2(-w*0.87,y)])
		draw_colored_polygon(roof,c)
		draw_line(Vector2(-w*0.72,y-3),Vector2(-4,y-9),Color(brass,0.59),0.9,true)
		draw_rect(Rect2(-2.2,y+3,4.4,4),Color(brass,0.84))
	draw_line(Vector2(0,-55),Vector2(0,-70),c,2.0,true)
	draw_circle(Vector2(0,-65),2,c,true,-1,true)

func _stone() -> void:
	for i in 82:
		var p:=Vector2(rng.randf_range(-30,990),rng.randf_range(212 if not in_battle else 105,625))
		var d:=rng.randf_range(2,13)
		draw_polyline(PackedVector2Array([p,p+Vector2(d,1),p+Vector2(d*1.7,5),p+Vector2(d*2.1,5.2)]),Color(0.39,0.54,0.52,rng.randf_range(0.06,0.16)),0.75,true)
	for base in [Vector2(140,420),Vector2(792,477),Vector2(287,220)]:
		for n in 6:
			var a := Vector2.from_angle(n*TAU/6)*13
			draw_line(base+a,base+a*1.7,Color(jade,0.11),0.7,true)

func _astrarium(p:Vector2,r:float,opacity:float) -> void:
	var c:=Color(brass,opacity*0.64)
	var g:=Color(jade,opacity*0.42)
	draw_set_transform(p,0,Vector2(1,0.65 if not in_battle else 0.88))
	draw_circle(Vector2.ZERO,r+5,Color(0.045,0.091,0.105,0.28),true,-1,true)
	for v in [0.16,0.21,0.39,0.64,0.71,0.91,0.96,1.0,1.024]:
		draw_arc(Vector2.ZERO,r*v,0,TAU,180,g if v<0.8 else c,0.8,true)
	for k in 120:
		var v:=Vector2.from_angle(k*TAU/120)
		var tick:=7 if k%5==0 else 2
		draw_line(v*(r-tick),v*r,c,0.85,true)
	for k in 8:
		var a:=TAU*k/8
		var ray:=Vector2.from_angle(a)
		var side:=ray.orthogonal()
		draw_line(ray*(r*0.22),ray*(r*0.91),Color(jade,0.12),0.7,true)
		draw_line(ray*(r*0.64),Vector2.from_angle(a+TAU*3/8)*(r*0.64),g,0.8,true)
		var anchor:=ray*r*0.826
		for n in 3:
			var center:=anchor+ray*((n-1)*4.5)
			if (k & (1<<n)) != 0:
				draw_line(center-side*8,center+side*8,c,1.8,true)
			else:
				draw_line(center-side*8,center-side*1.75,c,1.8,true)
				draw_line(center+side*1.75,center+side*8,c,1.8,true)
		if k%2==0:
			draw_colored_polygon(PackedVector2Array([ray*(r+11),ray*(r+3)+side*3.4,ray*(r-8),ray*(r+3)-side*3.4]),Color(brass,0.61))
	draw_set_transform(Vector2.ZERO,0,Vector2.ONE)

func _front_islands() -> void:
	# Ink strokes and clusters of needles stay at the margins of the fighting space.
	var base := Color("#091e25")
	var left := PackedVector2Array([Vector2(-40,338),Vector2(-13,350),Vector2(2,370),Vector2(25,372),Vector2(16,387),Vector2(42,399),Vector2(56,405),Vector2(71,427),Vector2(52,425),Vector2(78,451),Vector2(43,458),Vector2(26,491),Vector2(-40,509)])
	draw_colored_polygon(left,base)
	draw_polyline(PackedVector2Array([Vector2(-8,355),Vector2(1,373),Vector2(23,374),Vector2(15,387),Vector2(40,400),Vector2(55,406)]),Color("#46605b"),1.0,true)
	_pine(Vector2(23,382),0.71,-1)
	_pine(Vector2(48,408),0.37,1)
	_pine(Vector2(948,470),0.83,1)
	var right:=PackedVector2Array([Vector2(993,428),Vector2(966,440),Vector2(950,465),Vector2(933,470),Vector2(920,489),Vector2(888,502),Vector2(906,509),Vector2(881,524),Vector2(850,532),Vector2(879,537),Vector2(929,532),Vector2(946,546),Vector2(983,554)])
	draw_colored_polygon(right,base)
	draw_polyline(PackedVector2Array([Vector2(967,447),Vector2(951,466),Vector2(935,471),Vector2(924,488),Vector2(890,501)]),Color("#516b61"),0.85,true)

func _pine(base:Vector2,s:float,mirror:float) -> void:
	draw_set_transform(base,0,Vector2(s*mirror,s))
	var bark:=Color("#10292d")
	draw_polyline(PackedVector2Array([Vector2(0,4),Vector2(-2,-14),Vector2(8,-32),Vector2(6,-41),Vector2(12,-51)]),bark,4.3,true)
	for j in 7:
		var y:float=-14-j*5.3
		var signum:=1.0 if j%2==0 else -1.0
		var x:=6.0+j*0.53
		var length:=23.0-j*1.6
		var end:=Vector2(x+length*signum,y-8)
		draw_line(Vector2(x-2,y+2),end,bark,2.2,true)
		var crowns:=PackedVector2Array([end+Vector2(-11,0),end+Vector2(-6,-3),end+Vector2(-3,-3),end+Vector2(1,-7),end+Vector2(4,-4),end+Vector2(9,-4),end+Vector2(15,1),end+Vector2(3,0),end+Vector2(0,2)])
		draw_colored_polygon(crowns,bark)
		draw_line(end+Vector2(-6,-3),end+Vector2(-3,-3),Color("#567669"),0.9,true)
	draw_set_transform(Vector2.ZERO,0,Vector2.ONE)

