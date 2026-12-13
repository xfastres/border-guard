shader_type spatial;
render_mode unshaded,cull_disabled,depth_draw_never;
void fragment(){
 float d=length(UV*2.-1.);
 ALBEDO=vec3(.024,.038,.049);
 ALPHA=.87*(1.-smoothstep(.09,.91,d));
}
