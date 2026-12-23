shader_type canvas_item;
render_mode blend_add, unshaded;

uniform float intensity : hint_range(0.2, 4.0) = 1.0;

void fragment() {
    vec4 tex = texture(TEXTURE, UV);
    COLOR = vec4(tex.rgb * intensity, tex.a);
}