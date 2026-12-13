shader_type canvas_item;
uniform vec2 origin;
uniform vec2 extent;
void fragment(){
 vec2 p=(UV-origin)/extent-.5;
 vec4 portrait=texture(TEXTURE,UV);
 COLOR=vec4(portrait.rgb,portrait.a*(1.-smoothstep(.447,.48,length(p))));
}
