shader_type canvas_item;
render_mode unshaded;
// Same ink as the shoulder cut. The original lotus remains on the results card.
uniform int seal : hint_range(0,8)=0;
#include "res://art/Loom/JadeSignature.gdshaderinc"
void fragment(){
    bool setting=seal==1 || seal==3;
    vec2 cell=vec2(float(seal%3),float(seal/3));
    vec2 offset=setting ? vec2(.45,.42) : vec2(.5);
    vec2 local=(UV-offset)/(setting ? .86 : 1.)+vec2(.5);
    vec3 art=texture(TEXTURE,(cell+.023+clamp(local,vec2(0.),vec2(1.))*.951)/3.).rgb;
    float inside=1.-step(.5,max(abs(local.x-.5),abs(local.y-.5)));
    float alpha=smoothstep(.025,.245,art.r)*inside;
    vec4 ink=vec4(0.);
    if(setting) {
        bool echo=seal==1;
        // Use the same stamp as the first real hit, not a generic rune.
        vec2 center=echo?vec2(.743,.785):vec2(.34,.53);
        ink=jade_signature((UV-center)*(echo ? 89. : 76.),echo?1.:2.,0.,1.,0.,0.,vec2(-96.));
        ink.a*=.94-.57*smoothstep(.26,.9,art.r);
        if(!echo){
            float luminance=dot(art,vec3(.33,.55,.12));
            art=mix(art,luminance*vec3(.78,1.,1.13),.75);
        }
    }
    float total=alpha*(1.-ink.a)+ink.a;
    vec3 rgb=(art*alpha*(1.-ink.a)+ink.rgb*ink.a)/max(.001,total);
    COLOR=vec4(rgb,total);
}
