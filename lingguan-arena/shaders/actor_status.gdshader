shader_type canvas_item;

uniform float flash_strength : hint_range(0.0, 1.0) = 0.8;
uniform float hit_flash : hint_range(0.0, 1.0) = 0.0;
uniform float freeze_amount : hint_range(0.0, 1.0) = 0.0;
uniform float burn_amount : hint_range(0.0, 1.0) = 0.0;
uniform float thunder_amount : hint_range(0.0, 1.0) = 0.0;
uniform vec4 rim_tint : source_color = vec4(0.86, 0.92, 0.95, 1.0);
uniform float rim_strength : hint_range(0.0, 1.0) = 0.35;
uniform float brighten : hint_range(0.5, 2.0) = 1.0;

// Preserve the actor's spawn fade, recovery and E exposure tint.
varying vec4 actor_modulate;

void vertex() {
    actor_modulate = COLOR;
}

void fragment() {
    vec4 tex = texture(TEXTURE, UV);
    vec3 col = tex.rgb * brighten;

    vec2 px = TEXTURE_PIXEL_SIZE * 3.0;
    float open = 1.0 - min(texture(TEXTURE, UV + vec2(px.x, -px.y)).a, texture(TEXTURE, UV + vec2(0.0, -px.y)).a);
    col = mix(col, rim_tint.rgb, open * rim_strength);

    if (freeze_amount > 0.01) {
        float l = dot(col, vec3(0.3, 0.6, 0.1));
        col = mix(col, vec3(0.42, 0.74, 0.92) * (0.55 + l * 1.3), freeze_amount * 0.8);
    }
    if (burn_amount > 0.01) {
        float flicker = 0.75 + 0.25 * sin(TIME * 22.0 + UV.y * 10.0);
        col = mix(col, vec3(1.0, 0.46, 0.14) * flicker, burn_amount * (0.2 + 0.4 * UV.y));
    }
    if (thunder_amount > 0.01) {
        col = mix(col, vec3(0.70, 0.52, 0.96), thunder_amount * (0.22 + 0.12 * sin(TIME * 32.0)));
    }
    col = mix(col, vec3(1.0, 0.96, 0.88), hit_flash * flash_strength);
    COLOR = vec4(col, tex.a) * actor_modulate;
}