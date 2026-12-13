shader_type spatial;
render_mode unshaded,cull_disabled,depth_draw_never;
uniform vec4 tint:source_color=vec4(.9,.7,.4,.8);
void fragment(){
 vec2 p=2.*UV-1.;
 float r=length(p),a=atan(p.y,p.x+.0001);
 float band=abs(r-.79);
 float facet=abs(fract(a*1.27324+TIME*.068)-.5);
 float bevel=min(abs(r-.64),abs(r-.88));
 float mark=abs(band+.37*facet-.107);
 float glow=exp(-band*10.);
 float stroke=1.-smoothstep(.007,.024,min(min(bevel,mark),band+.1*step(.23,facet)));
 ALBEDO=tint.rgb+vec3(.2,.16,.11)*stroke;
 ALPHA=tint.a*(stroke*.86+glow*.53);
}
