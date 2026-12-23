shader_type canvas_item;
render_mode unshaded;

uniform vec4 tint : source_color = vec4(1.0);
uniform float opacity : hint_range(0.0, 1.0) = 1.0;
uniform float core : hint_range(0.0, 1.0) = 0.75;
uniform float sweep = 0.0;
uniform float progress = 1.0;

void fragment() {
    float a = texture(TEXTURE, UV).a;
    if (abs(sweep) > 0.5) {
        vec2 p = UV - vec2(0.5);
        float s = clamp(atan(p.y, p.x) / 3.0 + 0.5, 0.0, 1.0);
        s = sweep > 0.0 ? s : 1.0 - s;
        float head = progress * 2.1;
        a *= smoothstep(head, head - 0.14, s) * smoothstep(head - 1.25, head - 0.6, s);
    }
    COLOR = vec4(mix(tint.rgb, vec3(1.0, 0.99, 0.96), a * a * core), a * opacity);
}