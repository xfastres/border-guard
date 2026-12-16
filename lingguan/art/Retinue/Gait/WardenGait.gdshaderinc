// Four painted limb cards and the cut-out matte. Pins match
// art/Retinue/Gait/prepare.py, not a duplicated or flipped boot.
uniform sampler2D boot_art:source_color,filter_linear_mipmap,repeat_disable;
uniform float boot_active=0.;
uniform float boot_depth=0.;
uniform vec4 boot_a=vec4(0.);
uniform vec4 boot_b=vec4(0.);

vec4 leg_card(vec2 p,vec2 limb0,vec2 limb1,vec2 source0,vec2 source1,vec4 source_box,vec2 tile,float level){
    vec2 axis=limb1-limb0;
    vec2 source=source1-source0;
    float dist=max(5.,length(axis));
    vec2 along=axis/dist;
    vec2 at=p-limb0;
    vec2 lateral=vec2(-along.y,along.x);
    vec2 original=(source/max(length(source),.01));
    vec2 bent=source0+(dot(at,along)/dist)*source
        +dot(at,lateral)*vec2(-original.y,original.x);
    if(any(lessThan(bent,source_box.xy+vec2(.8))) ||
        any(greaterThan(bent,source_box.zw-vec2(.8))))return vec4(0.);
    return textureLod(boot_art,(tile+bent-source_box.xy)/vec2(1024.,800.),min(level,1.7));
}

vec4 stride_art(vec2 p,vec2 original,vec2 page,float level){
    vec2 soleFootA=boot_a.zw;
    vec2 soleFootB=boot_b.zw;
    vec2 hip_a=vec2(176.,375.);
    vec2 hip_b=vec2(358.,402.);
    vec2 knee_a=vec2(118.,440.);
    vec2 knee_b=vec2(435.,465.);
    vec4 left_thigh=leg_card(p,hip_a,boot_a.xy,hip_a,knee_a,vec4(54.,342.,225.,461.),vec2(4.,4.),level);
    vec4 right_thigh=leg_card(p,hip_b,boot_b.xy,hip_b,knee_b,vec4(296.,376.,458.,501.),vec2(332.,4.),level);
    vec2 left_ankle=soleFootA+vec2(25.,-43.);
    vec2 right_ankle=soleFootB+vec2(-38.,-43.);
    vec4 left_greave=leg_card(p,boot_a.xy,left_ankle,knee_a,vec2(93.,511.),vec4(74.,417.,159.,534.),vec2(183.,4.),level);
    vec4 right_greave=leg_card(p,boot_b.xy,right_ankle,knee_b,vec2(475.,531.),vec4(390.,437.,515.,549.),vec2(502.,4.),level);
    // Toes keep the original width, no matter how far the shin bends.
    vec4 left_boot=leg_card(p,left_ankle,soleFootA,vec2(93.,511.),vec2(68.,554.),vec4(15.,501.,134.,568.),vec2(674.,4.),level);
    vec4 right_boot=leg_card(p,right_ankle,soleFootB,vec2(475.,531.),vec2(513.,574.),vec4(447.,524.,561.,585.),vec2(798.,4.),level);
    vec4 left=combine_ink(combine_ink(left_thigh,left_greave),left_boot);
    vec4 right=combine_ink(combine_ink(right_thigh,right_greave),right_boot);
    vec4 floorward=boot_depth>.5 ? combine_ink(right,left) : combine_ink(left,right);
    // Take up only the trailing front tabards over the raised greave;
    // the sweeping cloak, pauldrons, armour and axe remain untouched.
    float tabard=(1.-smoothstep(48.,111.,abs(original.x-265.)))
                *smoothstep(395.,517.,original.y);
    float swing=max(tread_lag.z,tread_lag.w);
    float far_sole=boot_depth>.5?soleFootB.x:soleFootA.x;
    float free_toe=(1.-smoothstep(16.,73.,abs(original.x-far_sole)))
        *smoothstep(432.,518.,original.y)*tabard;
    original.y+=tabard*(26.+18.*swing)+25.*free_toe;
    vec4 base=ink_patch(original,page,level);
    if(all(greaterThanEqual(original,vec2(0.))) && all(lessThan(original,vec2(690.,588.))))
        base.a*=1.-textureLod(boot_art,(vec2(4.,200.)+original)/vec2(1024.,800.),level).a;
    return combine_ink(floorward,base);
}
