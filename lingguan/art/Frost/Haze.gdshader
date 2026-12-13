shader_type canvas_item;
void fragment(){
 vec2 p=abs(UV*2.-1.);
 float corners=smoothstep(.76,1.38,length(p));
 float edge=smoothstep(.72,1.,p.y);
 COLOR=vec4(.016,.028,.032,.5*corners+.32*edge);
}
