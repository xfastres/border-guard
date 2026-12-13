shader_type spatial;
render_mode cull_disabled, diffuse_lambert, specular_schlick_ggx;
uniform sampler2D grain: source_color,repeat_enable,filter_linear_mipmap;
uniform float wind:hint_range(0.,1.)=0.;
uniform float patina:hint_range(0.,2.)=1.;
varying vec3 world;
varying vec3 axis;
void vertex() {
 world=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
 axis=abs(MODEL_NORMAL_MATRIX*NORMAL);
 float breeze=sin(TIME*2.8+world.y*2.5+world.x*1.5)+.32*sin(TIME*5.+world.x*6.);
 VERTEX.z+=wind*clamp((5.4-VERTEX.y)*.33,0.,1.)*breeze;
 VERTEX.x+=wind*.24*breeze;
}
void fragment() {
 vec2 uv=axis.y>.64?world.xz:axis.x>axis.z?world.zy:world.xy;
 float rock=texture(grain,uv*.23).r;
 float dirt=texture(grain,uv*.67).g;
 float grain_value=(rock-.38)*1.5+(dirt-.4)*1.3;
 vec3 base=COLOR.rgb;
 float occlusion=mix(.47,1.,smoothstep(.0,.84,world.y)+.25*axis.y);
 ALBEDO=base*vec3(.58,.55,.56)*clamp(1.+grain_value*patina,.38,1.58)*occlusion;
 EMISSION=base*vec3(1.,.88,.67)*(1.-COLOR.a)*(.54+.06*sin(TIME*2.+world.x));
 float haze=smoothstep(8.2,16.,-world.z)*.64;
 ALBEDO*=1.-haze;
 EMISSION=mix(EMISSION,vec3(.24,.26,.37),haze);
 ROUGHNESS=clamp(.77+grain_value*.31,.36,.95);
 METALLIC=.24*step(.15,base.r-base.b);
}
