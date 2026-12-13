shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never;
uniform float heading;
uniform float half_arc;
uniform float radius;
varying vec2 ground;
void vertex() {
    ground = VERTEX.xz / radius;
}

void fragment() {
    float r = length(ground);
    float t = atan(ground.y, ground.x + .00001) - heading;
    float a = atan(sin(t),cos(t));
    float outside = max(r - 1., (abs(a) - half_arc) * r);
    float brush = sin(77.*a + 41.*r)*sin(39.*a - r*99.);
    float rim = smoothstep(-.041, -.013, outside + .009*brush);
    float stroke = abs(fract((a/half_arc + 1.) * 6. + .13*sin(12.*r)) - .5);
    float tip = .75 + stroke*.42 + .042*sin(35.*r + t*5.);
    float soot = smoothstep(.05,.8,abs(sin(16.*a + r*6. + brush*.21)));
    float tail = (1.-smoothstep(.0,.075,abs(tip-r))) * smoothstep(.72,.93,r);
    float mark = 1. - smoothstep(.008, .025, abs(r - tip + .008*brush));
    float detail = max(rim,mix(mark*.66 + tail*.43,0.,soot*.76));
    ALBEDO = mix(vec3(.65,.045,.018),vec3(1.,.35,.19),detail);
    ALPHA = (.075 + .36*smoothstep(.14,1.,r) + .072*brush + .53*detail + .09*(1.-soot)) * (1.-smoothstep(-.01,.004,outside));
}
