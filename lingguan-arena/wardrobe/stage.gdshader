shader_type canvas_item;
render_mode unshaded;

void fragment() {
    vec2 uv = UV;
    vec2 d = (uv-vec2(0.43, 0.47))*vec2(1.2, 0.9);
    vec3 stone = texture(TEXTURE, uv).rgb;
    float falloff = 1.0 - smoothstep(0.12, 0.79, length(d));
    vec3 ground = mix(vec3(0.075,0.11,0.15), stone, 0.37);
    vec3 mist = vec3(0.68,0.76,0.75);
    float haze = 0.56*(1.0-smoothstep(0.22,0.80,uv.y));
    COLOR = vec4(mix(vec3(0.024,0.054,0.079),mix(ground,mist,haze),falloff),1.0);
}
