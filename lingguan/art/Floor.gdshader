shader_type spatial;
uniform sampler2D stone : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform vec3 rune : source_color = vec3(0.2,0.75,0.98);
uniform float pulse = 0.0;
varying vec3 pos;
void vertex(){ pos = (MODEL_MATRIX*vec4(VERTEX,1.)).xyz; }
float line(float d, float w) {return 1. - smoothstep(w,w+.018,abs(d));}
void fragment(){
 vec2 p=pos.xz;
 vec3 tex=texture(stone,p/6.0).rgb;
 float variation=texture(stone,p.yx/12.0).r;
 float d=length(p), a=atan(p.y,p.x);
 float ring=line(d-3.65,.02)+line(d-3.8,.012)+line(d-3.13,.025)
    +line(d-3.43+.22*cos(12.*a),.016)+line(d-3.43-.22*cos(12.*a),.016);
 float border=line(abs(p.x)-9.5,.02)+line(abs(p.y)-6.1,.02);
 ALBEDO=tex*vec3(.54,.62,.79)*(.68+variation)*mix(1.,.36,smoothstep(6.,13.,d));
 ROUGHNESS=.6+tex.r*.45;
 EMISSION=vec3(.21,.14,.075)*min(1.,ring+border)+rune*ring*pulse;
}
