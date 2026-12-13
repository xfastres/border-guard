shader_type spatial;
render_mode cull_disabled, specular_disabled;
// Rest projection of the artwork. Keep fixed under camera movement and hit shake.
uniform sampler2D landscape : source_color,filter_linear_mipmap;
uniform float lightness : hint_range(0.4,1.25)=1.0;
uniform float gust : hint_range(0.0,2.0)=1.0;
varying vec3 world;
void vertex(){
 world=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
}
void fragment(){
 vec3 ray=world-vec3(0.,15.1,27.15);
 float depth=-dot(ray,vec3(0.,.422618,.906308));
 vec2 p=vec2(ray.x,-dot(ray,vec3(0.,.906308,-.422618)))/depth/vec2(.923,.519);
 // Fit the painted horizon to the visible field. Keep the central paving
 // locked to the combat plane, tapering perspective only in the wings.
 float aspect=VIEWPORT_SIZE.x/VIEWPORT_SIZE.y*9./16.;
 vec2 scale=max(vec2(1.),vec2(aspect,1./aspect));
 vec2 fringe=smoothstep(vec2(.12),.51*scale,abs(p));
 p*=mix(vec2(1.),.985/scale,fringe);
 // Keep the lunar disc circular even on ultrawide displays. The correction
 // falls away in the clouds before reaching any architecture.
 vec2 moon=p-vec2(.774-.5,.080-.5);
 float clouds=1.-smoothstep(.064,.154,length(moon*vec2(1.7778,1.)));
 p.x+=moon.x*clamp((aspect-1.)*1.36,0.,.48)*clouds;
 p.y+=moon.y*clamp((1./aspect-1.)*1.55,0.,.35)*clouds;
 vec2 uv=clamp(p+.5,vec2(.001),vec2(.999));
 float edge=smoothstep(.31,.52,abs(p.x))*smoothstep(1.,1.55,aspect);
 float t=TIME*.84;
 float flag=smoothstep(.86,.94,uv.x)*smoothstep(.62,.71,uv.y)*(1.-smoothstep(.8,.88,uv.y));
 uv.y+=sin(t*3.+uv.x*48.)*.002*flag*gust;
 vec3 ink=texture(landscape,uv,edge*1.2).rgb;
 float flame=exp(-length((uv-vec2(.233,.281))*vec2(56.,29.)))+exp(-length((uv-vec2(.378,.288))*vec2(56.,29.)));
 ink+=vec3(.14,.083,.021)*flame*(.72+.3*sin(t*9.)+.18*cos(t*13.));
 float cloud=smoothstep(.5,.83,uv.x)*(1.-smoothstep(.25,.46,uv.y));
 ink=mix(ink,vec3(.52,.6,.63),cloud*.092*(1.+sin(uv.x*19.+t+sin(uv.y*37.+t*.61))));
 ink=mix(ink,vec3(.047,.08,.09),edge*.50)*lightness;
 float pathway=exp(-dot((uv-vec2(.46,.65))*vec2(2.2,4.),(uv-vec2(.46,.65))*vec2(2.2,4.)));
 ink*=.80+.14*pathway;
 ink+=vec3(.025,.034,.036)*smoothstep(.29,.41,uv.y)*(1.-smoothstep(.42,.57,uv.y));
 EMISSION=ink;
 ALBEDO=ink*.14;
 ROUGHNESS=.94;
}
