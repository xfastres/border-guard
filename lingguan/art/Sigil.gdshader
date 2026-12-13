shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never;
uniform vec4 tint:source_color=vec4(.9,.7,.4,.8);
void fragment(){
 vec2 p=2.*UV-1.;
 float r=length(p), a=atan(p.y,p.x);
 float f=abs(r-.76+.08*sin(6.*a+TIME));
 float k=min(abs(r-.91), min(f,abs(r-.58)));
 ALBEDO=tint.rgb;
 ALPHA=tint.a*(.16*(1.-smoothstep(.75,1.,r))+.84*(1.-smoothstep(.012,.044,k)));
}
