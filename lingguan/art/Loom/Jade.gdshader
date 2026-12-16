shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, depth_test_disabled;

// Camera-space ink, local to the recipient. The two impacts cannot be
// mistaken for floor warnings: no radius, fill, progress disc or bloom.
uniform float shape;       // 0: gathering echo, 1: return, 2: riposte
uniform float phase;       // normalized from the gameplay clock
uniform float flank;
uniform float restraint;   // overlap with enemy intent
uniform float sparse;      // minimal FX: keep just the action
uniform vec2 occluder;     // center of the hero at this quad's scale

#include "res://art/Loom/JadeSignature.gdshaderinc"
void fragment() {
    vec4 stroke=jade_signature((UV-vec2(.5))*72.,shape,phase,flank,
                                restraint,sparse,occluder);
    ALBEDO=OUTPUT_IS_SRGB?stroke.rgb:pow(stroke.rgb,vec3(2.2));
    ALPHA=stroke.a;
}
