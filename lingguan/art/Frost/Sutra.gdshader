shader_type canvas_item;
uniform int seal : hint_range(0,8)=0;
void fragment(){
 vec2 cell=vec2(float(seal%3),float(seal/3));
 vec3 ink=texture(TEXTURE,(cell+.023+UV*.951)/3.).rgb;
 COLOR=vec4(ink, smoothstep(.025,.245,ink.r));
}
