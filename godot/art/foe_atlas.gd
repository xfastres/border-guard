extends Node2D
## Paint each fixed silhouette once at triple resolution for the shared atlas.
const KINDS := ["slime","wolf","bomber","mage","brute","pillar"]
const CELL := 48
const ZOOM := 3
const INK := Color("#10232a")

static func index_for(kind: String) -> int:
	match kind:
		"wolf","runner","hound": return 1
		"bomber": return 2
		"shaman","mage": return 3
		"brute","guard","tank": return 4
		"totem","pillar": return 5
	return 0

func _draw() -> void:
	for i in KINDS.size():
		var mid := Vector2(i+0.5,0.5)*CELL*ZOOM
		draw_set_transform(mid,0,Vector2(ZOOM,ZOOM*.45))
		draw_circle(Vector2(0,8),13,Color("#030d12ab"),true,-1,true)
		draw_set_transform(mid,0,Vector2.ONE*ZOOM)
		_draw_kind(KINDS[i],Color(["#ddb395","#f6af84","#97dfaa","#cfaae7","#d9b477","#cfaae7"][i]))

func _draw_kind(kind:String,rim:Color) -> void:
	if kind in ["wolf","runner","hound"]:
		_shape([-18,-9,-10,-7,-5,-4,4,-8,8,-13,9,-9,13,-10,12,-5,17,-2,12,2,7,2,3,7,4,11,0,9,-1,4,-6,5,-12,10,-10,4,-14,1],Color("#805458"))
		_shape([-15,-8,-7,-4,1,-6,7,-10,6,-6,12,-6,7,-4,-3,-2],Color("#c39680"))
		draw_line(Vector2(8,-4),Vector2(11,-5),Color("#ffdfad"),1.3,true)
	elif kind=="bomber":
		for j in 3:
			var x:=j*5-7
			draw_polyline(PackedVector2Array([Vector2(x,-2),Vector2(x-3,-7),Vector2(x-1,-10)]),rim.darkened(0.23),1.35,true)
			draw_polyline(PackedVector2Array([Vector2(x,2),Vector2(x-2,7),Vector2(x+1,10)]),rim.darkened(0.23),1.35,true)
		_shape([-11,-1,-8,-7,0,-8,5,-4,9,-4,13,-1,10,3,6,4,2,7,-7,6],Color("#517667"))
		_shape([-7,-4,-1,-6,4,-2,0,2,-6,3],rim)
		draw_circle(Vector2(9,-1),1.3,Color("#fff4bf"),true,-1,true)
	elif kind in ["pillar","totem"]:
		_shape([-10,9,0,4,10,9,0,13],Color("#526567"))
		_shape([0,-18,7,-5,4,5,0,9,-5,4,-7,-5],Color("#977ea9"))
		_shape([0,-18,1,4,-5,4,-7,-5],Color("#dfbaf1"))
		draw_arc(Vector2(0,-3),10,0,4.7,36,rim,0.9,true)
	elif kind in ["mage","shaman"]:
		_shape([-2,-14,6,-6,4,-3,8,3,11,10,4,7,0,11,-3,7,-10,10,-6,1,-7,-4],Color("#654e72"))
		_shape([-2,-13,6,-6,0,-7,-6,-3],Color("#c5a4c6"))
		_shape([-4,-4,3,-6,1,-1,-2,1],Color("#edc5e7"))
		draw_line(Vector2(8,9),Vector2(12,-9),Color("#c1a5ba"),1.3,true)
		_shape([12,-14,15,-10,12,-7,9,-10],rim)
	elif kind in ["brute","guard","tank"]:
		_shape([-12,-7,-8,-9,-7,-13,-1,-13,3,-11,7,-10,12,-6,11,3,7,5,9,10,4,11,0,6,-4,7,-5,11,-10,10,-9,4,-14,1],Color("#815e51"))
		_shape([-12,-6,-8,-8,-5,-6,-5,2,-9,6,-13,2],Color("#ccb690"))
		_shape([-6,-11,-3,-15,3,-15,6,-10,4,-5,-3,-4],Color("#aea28b"))
		draw_line(Vector2(-2,-8),Vector2(4,-9),INK,1.6,true)
	else:
		_shape([-8,-7,-6,-12,-1,-10,3,-12,7,-9,8,-4,12,2,10,5,6,3,8,9,3,8,0,11,-4,7,-10,9,-7,3,-12,4,-11,0],Color("#75545b"))
		_shape([-6,-10,0,-8,5,-11,7,-7,4,-2,0,0,-5,-3,-7,-6],Color("#c4b2a0"))
		_shape([-6,-7,-2,-6,-1,-4,-4,-5],INK)
		_shape([2,-6,6,-8,4,-4,1,-3],INK)
		draw_line(Vector2(6,4),Vector2(14,-4),rim,1.4,true)

func _shape(coords:Array,color:Color) -> void:
	var points:=PackedVector2Array()
	points.resize(coords.size()>>1)
	for i in points.size():
		points[i]=Vector2(coords[i*2],coords[i*2+1])
	draw_colored_polygon(points,color)


