shader_type spatial;
uniform sampler2D stone : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform float rain : hint_range(0.,1.)=.62;
uniform vec3 bronze : source_color = vec3(.69,.45,.21);
varying vec3 pos;
void vertex(){pos=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;}
float line(float d,float width){return 1.-smoothstep(width,width+.017,abs(d));}
float inlay(vec2 p){
 float d=length(p);
 float a=atan(p.y,p.x+.0001);
 vec2 f=vec2(d*cos(mod(a+.1309,.2618)-.1309)-4.31,d*sin(mod(a+.1309,.2618)-.1309));
 float diamond=line(abs(f.x)*1.3+abs(f.y)*.45-.18,.014);
 float band=line(d-4.52,.019)+line(d-4.6,.009)+line(d-4.04,.022)+line(d-3.94,.009);
 return min(1.,band+diamond+line(f.y,.013)*step(abs(f.x),.155));
}
void fragment(){
 vec2 p=pos.xz;
 vec2 uv=(p+vec2(12.,8.))/vec2(24.,16.);
 vec3 tex=texture(stone,uv).rgb;
 float rough=texture(stone,p*.16).r;
 float low=texture(stone,uv*.42).r;
 float d=length(p*vec2(.77,1.));
 float edge=smoothstep(4.8,9.1,d);
 float ring=inlay(p)*smoothstep(.17,.42,tex.r)*.65;
 vec2 delta=vec2(.00072,0.);
 float dx=texture(stone,uv+delta).r-texture(stone,uv-delta).r;
 float dz=texture(stone,uv+delta.yx).r-texture(stone,uv-delta.yx).r;
 float wet=smoothstep(.34,.55,low*.6+tex.r*.4+rough*.12)*rain;
 NORMAL_MAP=normalize(vec3(-dx,dz,1.12+wet))*.5+.5;
 float ambient=1.-.54*edge;
 ALBEDO=mix(tex*vec3(.72,.75,.81)*(.76+rough*.55),bronze,ring)*ambient;
 ROUGHNESS=clamp(.86-wet*.77+dx,.22,1.);
 METALLIC=ring*.46;
 // Broken reflections in the hollows between slabs
 vec2 q=vec2(abs(p.x)+dx*.9+rough-.41,p.y+dz*1.5);
 float light=exp(-length((q-vec2(4.8,-4.9))*vec2(1.6,.48)))+
             exp(-length((q-vec2(10.48,1.6))*vec2(1.45,.51)))+
             exp(-length((q-vec2(7.8,7.7))*vec2(2.,.8)));
 EMISSION=wet*(vec3(.10,.14,.21)*ambient+light*vec3(1.35,.45,.09));
}
