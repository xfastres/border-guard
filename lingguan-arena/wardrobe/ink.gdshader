shader_type spatial;
render_mode unshaded, cull_disabled;
varying vec3 albedo;
uniform float stride = 0.0;

void vertex() {
    // The front of each skirt panel lifts over the advancing thigh.
    float sway = smoothstep(0.0, 0.74, -VERTEX.y);
    float leg = stride * smoothstep(-0.09, 0.09, VERTEX.x) * 2.0 - stride;
    VERTEX.z += 0.39 * leg * sway;
    VERTEX.x *= 1.0 + 0.21 * abs(stride) * sway;
    VERTEX.y += 0.065 * abs(stride) * sway;
    // Imported glTF vertex colours are linear. Compatibility outputs sRGB.
    albedo = OUTPUT_IS_SRGB ? pow(max(COLOR.rgb, vec3(0.0)), vec3(0.45455)) : COLOR.rgb;
}

void fragment() {
    vec3 n = normalize(NORMAL);
    if (!FRONT_FACING) n = -n;
    float facing = abs(n.z);
    float sun = dot(n, normalize(vec3(-0.58, 0.85, 0.48)));
    float lit = 0.25 * smoothstep(-0.40, -0.32, sun)
              + 0.50 * smoothstep(0.12, 0.21, sun)
              + 0.25 * smoothstep(0.63, 0.77, sun);
    // Blend first, then use the result in the palette. Warm reflected light
    // softens the form on skin without washing out the dark eye details.
    float skin = smoothstep(0.40,0.78,albedo.r) * smoothstep(.04,.104,albedo.r-albedo.b);
    lit = mix(lit, smoothstep(-0.71, 0.92, sun), mix(0.46, 0.90, skin));
    vec3 shade = mix(vec3(.69,.69,.74),vec3(.835,.761,.79),skin);
    vec3 tone = mix(shade, vec3(1.035,1.013,1.004), lit);
    // A softer fill below the brow and a directional key across the cheek.
    // Keep the ink palette on clothes and hair unchanged.
    vec3 key = normalize(vec3(-.69,.60,.55));
    float diffuse = dot(n,key);
    float wrap = smoothstep(-.50,.875,diffuse);
    vec3 skin_tone = mix(vec3(.738,.653,.681),vec3(1.032,1.013,1.0),wrap);
    float sheen = pow(max(0.0,dot(n,normalize(key+vec3(0.,0.,1.)))),38.);
    skin_tone += vec3(.043,.039,.035)*sheen;
    tone = mix(tone,skin_tone,skin);
    float edge = 1.0 - smoothstep(0.05, 0.21, facing);
    vec3 color = albedo * tone + 0.036 * max(n.y, 0.0) * (1.0 - facing);
    ALBEDO = mix(color, vec3(0.077, 0.065, 0.094), edge * mix(.51,.12,skin));
}
