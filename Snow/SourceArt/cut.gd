extends SceneTree
func _initialize():
 var src=Image.load_from_file("res://SourceArt/Atlas.png")
 src.convert(Image.FORMAT_RGBA8)
 for y in src.get_height():
  for x in src.get_width():
   var c=src.get_pixel(x,y)
   var spill=max(0.0,c.g-max(c.r,c.b)-0.025)
   c.a=clamp(1.0-spill*1.35,0,1)
   if c.a<0.16: c.a=0
   c.g-=spill
   src.set_pixel(x,y,c)
 var xs=[0,314,625,932,1254]
 var ys=[0,316,628,941,1254]
 for i in 16:
  var x=i%4
  var y=i/4
  var a=src.get_region(Rect2i(xs[x],ys[y],xs[x+1]-xs[x],ys[y+1]-ys[y]))
  var r=a.get_used_rect()
  print(i,r)
  a.get_region(r).save_png("res://Art/%s.png"%i)
 quit()
