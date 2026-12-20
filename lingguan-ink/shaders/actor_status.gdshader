shader_type canvas_item;

uniform float hit_flash : hint_range(0.0, 1.0) = 0.0;
uniform float freeze_amount : hint_range(0.0, 1.0) = 0.0;
uniform float burn_amount : hint_range(0.0, 1.0) = 0.0;
uniform float thunder_amount : hint_range(0.0, 1.0) = 0.0;
uniform vec4 rim_tint : source_color = vec4(0.86, 0.89, 0.92, 1.0);

float hash21(vec2 p) {
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

void fragment() {
    vec4 tex = texture(TEXTURE, UV);
    if (tex.a <= 0.02) {
        discard;
    }

    vec3 col = tex.rgb;

    // Subtle dark-ink wuxia atmosphere unification: xuan paper fiber + grounded shadow + moonlit upper rim
    float grain = (hash21(floor(UV * 140.0)) - 0.5) * 0.055;
    float groundShade = mix(0.84, 1.03, clamp(1.0 - UV.y, 0.0, 1.0));
    col = col * groundShade + vec3(grain);

    // Subtle cool moonlit rim on upper-right silhouette edge
    vec2 px = TEXTURE_PIXEL_SIZE * 1.5;
    float edgeTR = texture(TEXTURE, UV + vec2(px.x, -px.y)).a;
    if (edgeTR < 0.25) {
        col = mix(col, rim_tint.rgb, 0.22);
    }

    // Status overlays
    if (freeze_amount > 0.01) {
        vec3 ice = vec3(0.45, 0.78, 0.92);
        col = mix(col, ice * 1.12, freeze_amount * 0.62);
    }
    if (burn_amount > 0.01) {
        float flicker = 0.75 + 0.25 * sin(TIME * 22.0 + UV.y * 10.0);
        col = mix(col, vec3(0.95, 0.44, 0.16) * flicker, burn_amount * 0.42);
    }
    if (thunder_amount > 0.01) {
        float pulse = 0.7 + 0.3 * sin(TIME * 32.0);
        col = mix(col, vec3(0.70, 0.52, 0.96) * pulse, thunder_amount * 0.42);
    }
    if (hit_flash > 0.01) {
        col = mix(col, vec3(1.0, 0.96, 0.88), hit_flash * 0.85);
    }

    COLOR = vec4(col, tex.a) * COLOR;
}
