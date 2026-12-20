shader_type canvas_item;
render_mode blend_add;

uniform vec4 glow_tint : source_color = vec4(1.0, 1.0, 1.0, 1.0);
uniform float intensity : hint_range(0.5, 4.0) = 1.65;

void fragment() {
    vec4 tex = texture(TEXTURE, UV);
    COLOR = vec4(tex.rgb * glow_tint.rgb * COLOR.rgb * intensity, tex.a * glow_tint.a * COLOR.a);
}
