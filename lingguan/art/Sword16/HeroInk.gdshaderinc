// Shared by the hero and foreground figures. Keep the projected alpha in
// registration with the cloth and planted feet when the body leans or rolls.
// Restrict the deformation to the two actual boot islands in frame01,
// independently of the sword, trousers and split coat. Inverse-sample from
// ankle to sole so a foot remains a single piece even on lateral reversals.
float cutout(vec2 p,vec2 gate,float start){
    return step(gate.x,p.x)*step(p.x,gate.y)*step(start,p.y);
}
vec4 boot(sampler2D source,vec2 p,vec2 delta,vec2 gate,float knee,float toe){
    float along=clamp((p.y-knee)/max(12.,toe-knee+delta.y),0.,1.);
    vec2 sample_px=p-delta*along;
    vec4 leather=texture(source,sample_px/512.);
    leather.a*=cutout(sample_px,gate,knee);
    return leather;
}
vec2 cloth_point(vec2 q,vec4 cloth){
    // This frame set has one standing view. Move only the two boot windows,
    // never mirror the sheet (which would swap hands) or bend its sword tip.
    float thread=(1.-smoothstep(.18,.42,q.y))*smoothstep(.065,.20,abs(q.x-.48));
    q.x+=thread*(.019*cloth.w+.011*(.24+cloth.x)*sin(cloth.y-1.1+q.x*5.));
    // Shoulders counter-rotate after the hip. Fade deformation before the
    // ankle; a rotating sprite must not move either sole through the floor.
    q.x+=.012*cloth.z*(.15+cloth.x)*(q.y-.72)*(1.-smoothstep(.55,.72,q.y));
    return q;
}
vec4 paint_hero(sampler2D source,vec2 q,vec4 soles){
    vec2 left_delta=soles.xy;
    vec2 right_delta=soles.zw;
    vec4 col=texture(source,q);
    if(dot(left_delta,left_delta)+dot(right_delta,right_delta)>.00000001){
        vec2 p=q*512.;
        vec2 left=vec2(158.,216.);
        vec2 right=vec2(294.,345.);
        float old=max(cutout(p,left,373.),cutout(p,right,395.));
        vec4 rear=boot(source,p,left_delta*512.,left,373.,405.);
        vec4 front=boot(source,p,right_delta*512.,right,395.,442.);
        vec4 feet=rear.a>front.a?rear:front;
        float cover=col.a*(1.-old);
        col.rgb=mix(feet.rgb,col.rgb,cover);
        col.a=cover+feet.a*(1.-cover);
    }
    return col;
}
