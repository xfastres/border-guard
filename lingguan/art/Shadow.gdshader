shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never;
void fragment(){
 vec2 p=UV*2.-1.;
 float core=length(p*vec2(1.35,1.7));
 float spread=length(p-vec2(.07,-.09));
 ALBEDO=vec3(.013,.01,.034);
 ALPHA=.50*(1.-smoothstep(.2,.98,spread))+.27*(1.-smoothstep(.15,.71,core));
}
