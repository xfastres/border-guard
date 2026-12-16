// A tapered, slightly bowed cut with a narrow soot backing.
vec2 reed(vec2 p, vec2 a, vec2 b, float thick, float bend) {
    vec2 d = b-a;
    float span = max(length(d), 0.01);
    d /= span;
    float t = clamp(dot(p-a, d)/span, 0.0, 1.0);
    vec2 axis = vec2(-d.y,d.x);
    float pull = 4.0*t*(1.0-t);
    float bias = sqrt(pull) * (1.21-0.47*t);
    float dist = length(p - mix(a,b,t) - axis*(bend*pull));
    float rim = thick*bias - dist;
    return smoothstep(vec2(-0.75,-1.95),vec2(0.45,-0.5),vec2(rim));
}

// The merchant proof and the combat stroke must remain the same silhouette.
vec4 jade_signature(vec2 p, float seal_shape, float seal_phase, float seal_flank,
                    float seal_restraint, float seal_sparse, vec2 seal_occluder) {
    vec2 q=vec2(p.x*seal_flank,p.y);
    float t=clamp(seal_phase,0.0,1.0);
    float fine=1.0-seal_sparse;
    float fan=1.0-0.25*seal_restraint-0.09*seal_sparse;
    vec2 mark=vec2(0.);
    vec2 silk=vec2(0.);
    float force=1.;
    if(seal_shape<0.5) {
        // The notched back of the hook closes at the target before the return.
        float draw=1.0-smoothstep(0.,1.,t);
        float gap=1.0+draw*6.5;
        vec2 hinge=vec2(4.,-2.);
        mark=reed(q,hinge+vec2(-8.-gap,-12.),hinge+vec2(3.,-gap),1.75,-2.);
        mark=max(mark,reed(q,hinge+vec2(3.,gap),hinge+vec2(-7.-gap,9.+gap),1.55,-1.5));
        silk=reed(q,hinge+vec2(-12.-gap,-10.),hinge+vec2(-2.,-gap-3.),.7,-1.65)*fine;
        force=.76+.24*t;
    } else if(seal_shape<1.5) {
        // Hook back through the struck shoulder, not down from the sky.
        float retreat=t*(1.5-.5*t);
        vec2 curl=vec2(7.-retreat*14.,-1.+retreat*3.);
        mark=reed(q,curl+vec2(-10.,-14.),curl,2.22,-3.);
        mark=max(mark,reed(q,curl,curl+vec2(-34.+retreat*12.,6.),2.12,-2.6));
        silk=reed(q,curl+vec2(5.,0.),curl+vec2(-20.,13.),.93,-3.2)*fine;
        force=1.-smoothstep(.22,.98,t);
    } else {
        // Split two high points past the guard. The lower point stays short.
        float breakaway=t*(1.86-.86*t);
        vec2 push=vec2(7.,-6.)*breakaway;
        mark=reed(q,push+vec2(-21.,13.),push+vec2(14.,-22.),1.86,1.3);
        mark=max(mark,reed(q,push+vec2(-12.,-5.),push+vec2(12.,8.),1.52,-2.));
        silk=reed(q,push+vec2(0.,-10.),push+vec2(7.,-25.),1.09,-.84)*fine;
        force=1.-smoothstep(.2,1.,t);
    }
    mark=max(mark,silk*.80);
    vec3 edge=seal_shape<1.5?vec3(.97,.80,.56):vec3(.65,.84,.89);
    vec3 tone=mix(edge,vec3(.99,.98,.88),.38*(1.-smoothstep(0.,15.,abs(q.y))));
    float guard=smoothstep(16.,24.,length((p-seal_occluder)*vec2(1.,.51)));
    float opacity=clamp(mark.x+(mark.y-mark.x)*.74,0.,1.);
    vec3 pigment=mix(vec3(.045,.065,.09),tone,mark.x/max(opacity,.001));
    pigment*=1.-.23*smoothstep(.09,.90,mark.x)*(1.-smoothstep(.08,.8,abs(.82*q.x+.53*q.y+9.)));
    return vec4(pigment,opacity*force*guard*fan);
}
