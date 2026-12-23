shader_type canvas_item;
render_mode unshaded;

void fragment() {
    // Rectify the painted rows before mirroring so the seams don't form chevrons.
    vec2 tile = abs(fract(UV * 0.5) * 2.0 - 1.0);
    float row = tile.y / (2.0 - tile.y);
    float span = mix(0.47, 0.98, row);
    vec2 stone = vec2(0.5 + (tile.x - 0.5) * span, 0.05 + row * 0.90);
    vec3 paint = texture(TEXTURE, stone).rgb;
    // Subdue the lightest ink blooms behind projectile trails.
    COLOR = vec4(mix(vec3(0.31, 0.38, 0.42), paint * 0.75, 0.68), 1.0);
}
