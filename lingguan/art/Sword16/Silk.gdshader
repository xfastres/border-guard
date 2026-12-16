shader_type spatial;
render_mode cull_disabled,unshaded,depth_draw_never,depth_test_disabled;
uniform sampler2D atlas : source_color,filter_linear_mipmap;
uniform vec4 tint:source_color=vec4(1.);
uniform vec4 ink_tile=vec4(0.);
uniform vec2 shoe=vec2(0.);
uniform vec2 front_shoe=vec2(0.);
uniform float impact=0.;
uniform float impact_side=0.;
uniform float follow=0.;
uniform float motion=0.;
uniform float phase=0.;
uniform float turn=0.;
uniform float court_ink=0.;
varying vec2 space;

#include "res://art/Sword16/HeroInk.gdshaderinc"
#include "res://art/Sword16/CourtLight.gdshaderinc"
void vertex(){space=MODEL_MATRIX[3].xz;}
void fragment(){
    bool frame_ink=ink_tile.z>0.;
    vec2 q=frame_ink ? (UV-ink_tile.xy)/ink_tile.zw : cloth_point(UV,vec4(motion,phase,turn,follow));
    vec4 col=frame_ink ? texture(atlas,UV) : paint_hero(atlas,q,vec4(shoe,front_shoe));
    // Pigment, not emission. Preserve the one red tie but push bright seams
    // behind a telegraph. Restrict the pass to our supplemental drawings.
    if(frame_ink){
        float edge=smoothstep(.022,.26,col.r-max(col.g,col.b));
        col.rgb=mix(col.rgb,col.rgb*vec3(.76,.80,.83),edge*.79);
    }
    float under=frame_ink ? smoothstep(.55,.71,q.y) : smoothstep(.756,.9,q.y);
    float light=.96+.1*(1.-q.x);
    vec3 cloth=col.rgb*mix(vec3(1.055,1.,.938),vec3(.75,.77,.79),under)*tint.rgb*light;
    ALBEDO=court_actor(cloth,space,court_ink*.85);
    float band=(1.-smoothstep(.13,.30,abs(q.y-.48)))*smoothstep(.46,.64,q.x);
    float side=1.-smoothstep(-.18,.20,(q.x-.50)*impact_side);
    ALBEDO+=vec3(.33,.14,.08)*impact*(.28*band+.72*side)*(1.-under);
    ALPHA=col.a*tint.a;
}
