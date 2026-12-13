shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never;
uniform sampler2D atlas : source_color,filter_linear_mipmap;
uniform sampler2D stone : source_color,repeat_enable,filter_linear_mipmap;
varying vec2 ground;
varying float height;
void vertex(){
 height=max(0.,VERTEX.y);
 VERTEX.z=height*.81;
 VERTEX.y=.021;
 ground=(MODEL_MATRIX*vec4(VERTEX,1.)).xz;
}
void fragment(){
 vec2 st=(ground+vec2(12.,8.))/vec2(24.,16.);
 float s=texture(stone,st).r;
 vec4 actor=texture(atlas,UV+vec2(s-.38,0.)*.093*min(height,1.));
 float fade=1.-smoothstep(.01,2.4,height);
 ALBEDO=actor.rgb*vec3(.55,.62,.76);
 ALPHA=actor.a*fade*(.26+.31*smoothstep(.27,.61,s));
}
