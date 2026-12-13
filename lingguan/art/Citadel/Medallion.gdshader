shader_type canvas_item;
uniform int index:hint_range(0,3)=0;
uniform float cooldown:hint_range(0.,1.)=0.;
void fragment(){
 vec2 p=UV*2.-1.;
 vec2 origin=vec2(float(index%2),float(index/2))*.5;
 vec3 art=texture(TEXTURE,origin+UV*.48+.01).rgb;
 art=mix(art,vec3(dot(art,vec3(.26,.58,.16)))*vec3(.95,1.08,1.05),.71);
 float r=length(p);
 float a=atan(p.x,-p.y+.0001);
 float phase=fract(a/6.2831853+.9999);
 art*=phase<cooldown?.28:1.;
 vec3 gold=mix(vec3(.43,.24,.10),vec3(1.,.89,.57),.48+.5*cos(2.*a-1.6));
 vec3 ring=mix(vec3(.04,.04,.067),gold,2.-smoothstep(.005,.028,abs(r-.884))-smoothstep(.009,.033,abs(r-.947)));
 float rim=abs(max(abs(p.x),abs(p.y))-.925)+min(abs(p.x),abs(p.y))*.64;
 vec3 result=mix(art,ring,smoothstep(.823,.85,r));
 result=mix(result,vec3(1.,.85,.52),1.-smoothstep(.046,.067,rim));
 COLOR=vec4(result,max(1.-smoothstep(.96,.988,r),1.-smoothstep(.048,.074,rim)));
}
