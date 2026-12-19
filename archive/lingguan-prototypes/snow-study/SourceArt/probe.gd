extends SceneTree
func _initialize():
 var count=0
 for n in ["Jian","Bell"]:
  var a=load("res://"+n+".tscn").instantiate()
  root.add_child(a)
  var bones=a.find_children("*","Bone2D",true,false)
  var sprites=a.find_children("Paint","Sprite2D",true,false)
  assert(bones.size()==11 and sprites.size()==11)
  for s in sprites: assert(s.texture!=null and s.texture.get_width()>0)
  print(n," ",bones.size()," bones, ",sprites.size()," textures")
  count+=1
 for n in ["slice","break","hit","step","fall","bell"]:
  var a=load("res://Art/"+n+".wav")
  assert(a.get_length()>0)
  count+=1
 assert(load("res://Art/DejaVuSans.ttf")!=null)
 assert(load("res://Art/Court.png").get_width()==1536)
 print("PASS ",count," rig/audio resources + font + floor")
 quit()
