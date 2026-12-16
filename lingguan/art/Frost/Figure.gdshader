shader_type spatial;
render_mode cull_disabled,unshaded,depth_draw_never,depth_test_disabled;
uniform sampler2D atlas : source_color, filter_linear_mipmap;
uniform vec4 tint:source_color=vec4(1.);
uniform float weather:hint_range(0.,1.)=.4;
uniform float gust:hint_range(0.,1.)=0.;
uniform float reaction=0.;
uniform float from_x=0.;
uniform float walk=0.;
varying vec3 root;
varying vec2 local;
void vertex(){
 root=MODEL_MATRIX[3].xyz;
 local=VERTEX.xy;
 float t=TIME*3.5+root.x*4.;
 float flutter=smoothstep(.27,1.5,local.y)*smoothstep(.17,1.2,abs(local.x));
 VERTEX.x+=flutter*(.022+gust*.055)*sin(t+local.x*4.);
 VERTEX.y+=flutter*(.033+gust*.063)*sin(t*1.3+local.x*7.+local.y);
}
void fragment(){
 vec2 uv=UV;
 float toe=(1.-smoothstep(.05,.57,local.y))*smoothstep(-.23,.0,local.y);
 uv.x+=walk*.006*toe*sin(local.x*5.);
 vec4 c=texture(atlas,uv);
 float value=dot(c.rgb,vec3(.26,.62,.12));
 vec3 base=mix(c.rgb,value*vec3(.93,1.,1.05),weather);
 float key=smoothstep(-1.25,2.5,local.y*.72-local.x*.68);
 float room=smoothstep(4.,10.,length(root.xz));
 float contact=smoothstep(-.15,.47,local.y);
 vec3 shade=mix(vec3(.68,.76,.81),vec3(1.12,1.11,1.075),key);
 vec3 ink=base*shade*mix(.66,1.,contact);
 float edge=texture(atlas,UV+vec2(-.002,-.002)).a;
 ink+=vec3(.17,.2,.2)*(1.-edge)*key*smoothstep(.18,.92,c.a);
 ALBEDO=mix(ink,vec3(.16,.21,.245),room*.17)*tint.rgb;
 float side=1.-smoothstep(-.42,.59,local.x*from_x);
 float blow=(.17+.83*side)*smoothstep(.05,.48,local.y)*(1.-smoothstep(1.40,2.9,local.y));
 ALBEDO+=vec3(.40,.27,.18)*reaction*blow;
 ALPHA=smoothstep(.085,.91,c.a)*tint.a;
}
