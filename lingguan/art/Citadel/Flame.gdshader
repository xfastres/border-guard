shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never,cull_disabled;
uniform float phase=0.;
uniform bool lantern=false;
float hash(vec2 p) {
 vec3 q=fract(vec3(p.xyx)*.1031);
 q+=dot(q,q.yzx+33.33);
 return fract((q.x+q.y)*q.z);
}
float fog(vec2 p){
 vec2 f=fract(p),i=floor(p);
 f=f*f*(3.-2.*f);
 return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1)),f.x),f.y);
}
void fragment(){
 float t=TIME+phase;
 vec2 p=(UV-.5)*2.;
 float halo=pow(max(0.,1.-length(p)),3.);
 vec3 fire=vec3(1.,.33,.052)*halo*(.91+.12*sin(10.*t));
 if(!lantern){
  float h=-p.y*2.52;
  vec2 drift=vec2(p.x*9.-sin(h*6.-t*10.)*.23+h*.9,h*2.-t*4.);
  float w=fog(drift)+fog(drift*2.)*.53+fog(drift*4.)*.24;
  float f=w-length(vec2(p.x*3.+h*.26,h))-.04;
  f*=smoothstep(-.26,-.01,h);
  fire+=vec3(1.,.31,.028)*smoothstep(.01,.17,f)+vec3(.92,.75,.39)*smoothstep(.29,.62,f);
 }
 ALBEDO=fire;
 ALPHA=1.;
}
