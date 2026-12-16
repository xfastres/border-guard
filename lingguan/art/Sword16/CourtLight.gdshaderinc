// Warm anchor light and cool voids are world-space marks shared by the
// paving, articulated hero and living retinue. Do not grade the HUD or VFX.
float court_pool(vec2 p,vec2 at,vec2 radius){
    vec2 q=(p-at)/radius;
    return 1.-smoothstep(.0,1.,dot(q,q));
}
vec2 court_values(vec2 p){
    // Each pool originates at a real lantern, gate or threshold. The
    // narrow figure in the middle still owns the highest value contrast.
    float hall=court_pool(p,vec2(-2.40,-5.78),vec2(4.85,5.95));
    float ember=court_pool(p,vec2(17.92,-6.08),vec2(4.50,5.65));
    ember=max(ember,court_pool(p,vec2(18.55,6.57),vec2(3.55,4.3)));
    float sentry=court_pool(p,vec2(-10.92,6.14),vec2(4.21,4.66));
    sentry=max(sentry,.87*court_pool(p,vec2(-17.75,-6.2),vec2(3.71,4.5)));
    float gate=court_pool(vec2(abs(p.x),p.y),vec2(20.55,-.5),vec2(4.20,4.8));
    float dusk=court_pool(p,vec2(6.49,1.94),vec2(6.2,4.9));
    return vec2(max(max(hall,ember*.93),max(sentry*.83,gate*.76)),dusk);
}
vec3 court_actor(vec3 ink,vec2 p,float proportion){
    vec2 light=court_values(p);
    vec3 focus=mix(vec3(.937,.987,1.036),vec3(1.14,1.023,.83),light.x*.8);
    focus*=1.-light.y*.045;
    ink*=mix(vec3(1.),focus,proportion);
    float matte=smoothstep(.11,.51,dot(ink,vec3(.24,.63,.13)));
    return ink+vec3(.092,.057,.030)*matte*light.x*proportion;
}
