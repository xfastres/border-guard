shader_type spatial;
render_mode unshaded;
varying vec3 p;
void vertex(){p=VERTEX;}
void fragment(){
 float value=smoothstep(-.4,.94,dot(NORMAL,normalize(vec3(.7,.6,.5))));
 vec3 deep=vec3(.014,.15,.47);
 vec3 mint=vec3(.19,.95,1.);
 float band=sin(34.*p.y+sin(18.*p.x)+TIME*2.);
 float glow=pow(1.-abs(dot(NORMAL,VIEW)),2.);
 ALBEDO=mix(deep,mint,value)+vec3(.51,1.,1.)*(glow+.4*smoothstep(.91,1.,band));
}
