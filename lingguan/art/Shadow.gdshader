shader_type spatial;
render_mode unshaded,cull_disabled,depth_draw_never;
void fragment(){
 vec2 k=UV*2.-1.;
 float d=length(k);
 ALBEDO=vec3(.025,.034,.041);
 ALPHA=.58*pow(1.-smoothstep(.02,.99,d),1.38);
}
