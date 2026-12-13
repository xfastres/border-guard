shader_type spatial;
render_mode unshaded,cull_disabled,depth_draw_never;
uniform sampler2D atlas:source_color,filter_linear_mipmap;
uniform float length_scale=.74;
varying float height;
void vertex(){
 height=max(0.,VERTEX.y);
 VERTEX=vec3(VERTEX.x+height*.49,.012,max(-.29,VERTEX.y)*length_scale);
}
void fragment(){
 float s=textureLod(atlas,UV,2.65+height*.89).a;
 ALBEDO=vec3(.027,.045,.053);
 ALPHA=s*.39*(1.-smoothstep(0.,4.3,height));
}
