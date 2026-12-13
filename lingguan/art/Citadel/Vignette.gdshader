shader_type canvas_item;
void fragment(){
 vec2 d=abs(2.*UV-1.);
 float corner=smoothstep(.77,1.41,length(d*vec2(1.02,.98)));
 float lip=smoothstep(.72,1.,d.y);
 COLOR=vec4(.021,.022,.062,corner*.51+lip*.25);
}
