shader_type spatial;
render_mode unshaded, cull_disabled;
varying vec3 albedo;

void vertex() {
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
    vec3 tone = mix(vec3(0.59, 0.63, 0.73), vec3(1.06, 1.02, 0.97), lit);
    float edge = 1.0 - smoothstep(0.08, 0.31, facing);
    vec3 color = albedo * tone + 0.075 * max(n.y, 0.0) * (1.0 - facing);
    ALBEDO = mix(color, vec3(0.077, 0.065, 0.094), edge * 0.62);
}
