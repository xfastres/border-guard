shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_add;
uniform sampler2D atlas : source_color,filter_linear_mipmap;
void fragment(){
 ALBEDO = vec3(1.0);
 ALPHA = texture(atlas,UV).a * 0.65;
}
