shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never;
void fragment() {
 float a=length(2.*UV-1.);
 ALBEDO=vec3(.008,.004,.016);
 ALPHA=.87*(1.-smoothstep(.1,1.,a));
}
