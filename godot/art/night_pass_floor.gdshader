shader_type canvas_item;
render_mode unshaded;

uniform sampler2D flagstone : source_color, filter_linear_mipmap, repeat_enable;
uniform vec2 field_size;
uniform vec4 camera_geometry;
uniform vec2 east_lamp;
uniform vec2 west_lamp;
uniform vec2 near_lamp;
varying vec2 stage_point;

void vertex() {
	stage_point = VERTEX;
}

float lamp_falloff(vec2 center, vec2 position, float radius) {
	vec2 offset = (position - center) * vec2(1.0, 1.55) / radius;
	return exp(-dot(offset, offset) * 2.4);
}

void fragment() {
	float top = camera_geometry.x;
	float height = camera_geometry.y;
	float far_depth = camera_geometry.z;
	float near_depth = camera_geometry.w;
	float ratio = (stage_point.y - top) / height;
	float y = ratio * far_depth / (near_depth + ratio * (far_depth - near_depth));
	float depth = mix(far_depth, near_depth, y);
	float x = (stage_point.x - field_size.x * 0.5) * depth + field_size.x * 0.5;
	vec2 ground = vec2(x, y * field_size.y);

	vec3 stone = texture(flagstone, ground / vec2(401.0, 355.0)).rgb;
	vec3 mottling = texture(flagstone, ground.yx / vec2(768.0, 940.0) + vec2(0.38, 0.16)).rgb;
	stone *= 0.84 + 0.38 * dot(mottling, vec3(0.21, 0.72, 0.07));
	float moon = 0.21 + 0.52 * lamp_falloff(vec2(449.0, 339.0), stage_point, 480.0);
	float amber = 0.38 * lamp_falloff(east_lamp, stage_point, 174.0);
	amber += 0.34 * lamp_falloff(west_lamp, stage_point, 165.0);
	amber += 0.39 * lamp_falloff(near_lamp, stage_point, 213.0);
	vec3 light = vec3(0.44, 0.54, 0.66) + moon * vec3(0.28, 0.30, 0.33);
	light += amber * vec3(1.02, 0.48, -0.04);
	float edge = min(min(ground.x + 14.0, field_size.x + 14.0 - ground.x),
		min(ground.y + 18.0, field_size.y + 10.0 - ground.y));
	float border = 0.58 + 0.42 * smoothstep(-10.0, 64.0, edge);
	float wall_shadow = 0.82 + 0.18 * smoothstep(12.0, 144.0, ground.y);
	COLOR = vec4(stone * light * border * wall_shadow, 1.0);
}
