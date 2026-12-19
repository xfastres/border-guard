extends SceneTree
var actor
var screen
var layers=[]
func part(parent,n,i,x,y,w,h,u,v,z,angle=0,flip=false):
 var b=Bone2D.new()
 b.name=n
 parent.add_child(b)
 b.owner=actor
 b.set_autocalculate_length_and_angle(false)
 b.length=20
 b.bone_angle=PI/2
 b.position=Vector2(x,y)
 b.rotation_degrees=angle
 b.rest=b.transform
 var s=Sprite2D.new()
 b.add_child(s)
 s.owner=actor
 s.name="Paint"
 s.texture=load("res://Art/%s.png"%i)
 s.centered=false
 s.scale=Vector2(w,h)/s.texture.get_size()
 s.position=Vector2(-w*u,-h*v)
 s.flip_h=flip
 s.z_as_relative=false
 s.z_index=z
 layers.append([s,i])
 return b
func rig(enemy,at):
 actor=Node2D.new()
 actor.name="Bell" if enemy else "Jian"
 root.add_child(actor)
 var rigging=Skeleton2D.new()
 rigging.name="Rig"
 actor.add_child(rigging)
 rigging.owner=actor
 var body
 var arm
 var grip
 if !enemy:
  part(rigging,"FarLeg",6,7,-54,17,53,.48,0,0,-18)
  part(rigging,"NearLeg",6,-4,-54,19,57,.48,0,1,20)
  body=part(rigging,"Spine",2,0,-55,39,48,.63,.78,4,8)
  part(body,"Hem",3,0,-3,65,43,.78,.04,2,10)
  var far=part(body,"FarArm",4,10,-30,15,30,.65,.1,1,-55)
  part(far,"Left",5,-4,21,10,23,.5,.12,1,-40)
  arm=part(body,"Arm",4,-16,-22,20,34,.65,.12,5,-21)
  grip=part(arm,"Hand",5,-5,24,12,26,.5,.12,6,-52)
  part(grip,"Blade",7,0,19,114,19,.16,.5,5,50)
  var head=part(body,"Head",0,4,-32,36,39,.46,.72,9,-6)
  part(head,"Tail",1,-6,-21,74,54,.94,.18,8,15)
 else:
  part(rigging,"FarLeg",14,10,-51,31,52,.6,.05,0,-27)
  part(rigging,"NearLeg",14,-9,-51,32,57,.6,.05,1,12)
  body=part(rigging,"Spine",10,0,-51,78,68,.57,.78,4,11)
  part(body,"Hem",11,0,-6,74,45,.65,.1,2,3)
  var far=part(body,"FarArm",12,23,-34,34,45,.75,.15,1,-60)
  part(far,"Left",13,-14,31,22,35,.5,.12,1,-16)
  arm=part(body,"Arm",12,-24,-32,38,54,.73,.12,5,-25)
  grip=part(arm,"Hand",13,-16,39,24,40,.5,.15,6,-52)
  part(grip,"Blade",15,0,26,112,43,.15,.16,5,80,true)
  part(body,"Head",8,15,-38,60,62,.47,.65,9,-6)
  part(body,"Tail",9,-36,-32,27,42,.5,.1,8,22)
 var packed=PackedScene.new()
 packed.pack(actor)
 ResourceSaver.save(packed,"res://"+str(actor.name)+".tscn")
 actor.position=at
 if enemy: actor.scale.x=-1
 layers.sort_custom(func(a,b):return a[0].z_index<b[0].z_index)
 for y in range(-20,21):
  for x in range(-65,66):
   var a=exp(-pow(x/37.0,2)-pow(y/10.0,2))*.84
   var pos=Vector2i(at)+Vector2i(x,y)
   screen.set_pixelv(pos,screen.get_pixelv(pos).blend(Color(0,0,.03,a)))
 for l in layers:
  var s=l[0]
  var img=Image.load_from_file("res://Art/%s.png"%l[1])
  if s.flip_h: img.flip_x()
  img.resize(round(img.get_width()*abs(s.scale.x)*2),round(img.get_height()*abs(s.scale.y)*2),Image.INTERPOLATE_LANCZOS)
  var inv=s.global_transform.affine_inverse()
  for y in range(at.y-180,at.y+60):
   for x in range(at.x-170,at.x+170):
    var p=Vector2i((inv*Vector2(x,y))*s.scale*2)
    if p.x>=0 and p.y>=0 and p.x<img.get_width() and p.y<img.get_height():
     screen.set_pixel(x,y,screen.get_pixel(x,y).blend(img.get_pixelv(p)))
 layers.clear()
func _initialize():
 screen=Image.load_from_file("res://Art/Court.png")
 screen.resize(1600,1066)
 screen=screen.get_region(Rect2i(0,83,1600,900))
 rig(false,Vector2(636,531))
 rig(true,Vector2(964,486))
 screen.save_png("res://../P3-Snow.png")
 quit()
