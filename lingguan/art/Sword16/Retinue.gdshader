shader_type spatial;
render_mode cull_disabled,unshaded,depth_draw_never,depth_test_disabled;
uniform sampler2D atlas:source_color,filter_linear_mipmap;
uniform vec4 tint:source_color=vec4(1.);
uniform vec4 sheet=vec4(0.,0.,1.,1.);
uniform vec4 heels=vec4(0.);
uniform vec4 offsets=vec4(0.);
uniform float unit_kind=0.;
// Signed horizontal world-units/texel, and overscan in local texels.
// Zero for every drawing except the General on the Frost Road.
uniform vec2 tread_pad=vec2(0.);
uniform vec4 tread_lag=vec4(0.);
uniform float paw_paint=0.;
uniform vec2 bruise_center=vec2(.5);
uniform vec4 trailing=vec4(0.);
uniform vec4 hind_offsets=vec4(0.);
uniform float round_hit=0.;
uniform vec2 action=vec2(0.);
uniform vec4 wisp_hand=vec4(0.);
uniform vec4 wisp_heart=vec4(0.);
uniform vec4 wisp_fringe=vec4(0.);
uniform float wisp_air=0.;
uniform vec4 cast_body=vec4(0.);
uniform vec4 cast_limb=vec4(0.);
uniform vec2 movement=vec2(0.);
uniform vec2 bearing=vec2(0.);
uniform vec2 force=vec2(0.);
uniform float from_x=0.;
uniform float reaction=0.;
uniform sampler2D hero_page:source_color,filter_linear_mipmap,repeat_disable;
uniform vec4 hero_u=vec4(0.);
uniform vec4 hero_v=vec4(0.);
uniform vec4 hero_tile=vec4(0.);
uniform vec4 hero_motion=vec4(0.);
uniform vec4 hero_soles=vec4(0.);
uniform float hero_relief=0.;
uniform float court_ink=0.;
uniform float company_trim=0.;
uniform float counter_gap=0.;
uniform vec4 death_pose=vec4(0.);
uniform float folio_alive=0.;
uniform float folio_phase=0.;
uniform vec2 folio_border=vec2(0.);
uniform vec2 folio_size=vec2(690.,588.);
varying vec2 hero_coord;
#include "res://art/Sword16/HeroInk.gdshaderinc"
#include "res://art/Sword16/CourtLight.gdshaderinc"
#include "res://art/Sword16/RetinuePigment.gdshaderinc"
// Identify specialists at rest, not just after the first threat. Use the
// existing garment/coat pigments, independent of facing and planted feet.
vec3 company_dye(vec3 ink,vec3 source,vec2 uv,float rim){
    float value=dot(source,vec3(.25,.64,.11));
    float fabric=smoothstep(.12,.30,value)*(1.-smoothstep(.59,.80,value));
    float warm=smoothstep(.024,.108,source.r-source.b);
    vec3 indigo=vec3(.46,1.03,1.10);
    float cut=0.;
    if(unit_kind<.5){
        cut=fabric*warm; // hook guard: blue-green cloak, unchanged mask
    }else if(unit_kind<1.5){
        indigo=vec3(1.51,1.22,.80); // hunter: tawny upper coat, preserve eyes
        cut=fabric*(1.-warm);
    }else if(unit_kind<2.5){
        cut=fabric*smoothstep(.18,.32,uv.x)*smoothstep(.20,.40,uv.y);
    }else{
        cut=fabric*warm;
        if(company_trim>1.5)indigo=vec3(1.66,.63,.52);
    }
    vec3 dye=indigo*(.24+value*.63);
    return mix(ink,dye,min(1.,company_trim)*cut*.82*(1.-rim));
}

varying vec3 root;
varying vec2 local;
void vertex(){
    // Extend this drawn quad, never the body, target or atlas rectangle.
    // UV already accounts for the original left/right sheet orientation.
    if(tread_pad.y>0. && folio_alive<.5){
        vec2 cell=(UV*vec2(textureSize(atlas,0))-sheet.xy)/sheet.zw;
        vec2 border=(2.*cell-1.)*tread_pad.y;
        VERTEX.xy+=border*vec2(tread_pad.x,-abs(tread_pad.x));
    }
    root=MODEL_MATRIX[3].xyz;
    local=VERTEX.xy;
    vec4 wp=MODEL_MATRIX*vec4(VERTEX,1.);
    hero_coord=vec2(dot(hero_u,wp),dot(hero_v,wp));
}

// Inverse sample around each sole. The displacement is constant throughout
// the contact patch; it eases to zero before reaching knee and hip armour.
float joint(vec2 p,vec2 sole,float range_x,float range_y){
    vec2 d=p-sole;
    float w=1.-smoothstep(29.,range_x,abs(d.x));
    return w*smoothstep(-range_y,-20.,d.y);
}

// Distinct illustrated poses already contain knee/shoulder/flight.
// Correct only the small supported contact patches, not the torso.
vec2 planted_patch(vec2 p, vec2 at, vec2 shift){
    vec2 delta=p-at-shift;
    // Small shifts move the defined heel patch. At a sharp turn
    // extend the weight into the ankle and bind it back to the knee.
    return shift*(1.-smoothstep(4.5,17.5+.92*length(shift),length(delta)));
}

// Separate the painted bracer, grip and red crescent on this original
// character's page. Only the General calls these functions.
float arm_stroke(vec2 p,vec2 start_pt,vec2 end_pt,float a,float b) {
    vec2 d=end_pt-start_pt;
    float t=clamp(dot(p-start_pt,d)/dot(d,d),0.,1.);
    return length(p-start_pt-d*t)-mix(a,b,t);
}
float gauntlet(vec2 s){
    float b=arm_stroke(s,vec2(352.,237.),vec2(414.,264.),26.,37.);
    b=min(b,arm_stroke(s,vec2(413.,265.),vec2(438.,318.),35.,25.));
    b=min(b,arm_stroke(s,vec2(416.,257.),vec2(430.,231.),19.,2.));
    b=min(b,arm_stroke(s,vec2(439.,340.),vec2(455.,360.),25.,15.));
    return min(b,arm_stroke(s,vec2(440.,343.),vec2(431.,358.),21.,15.));
}
float crescent(vec2 p){
    float haft=arm_stroke(p,vec2(365.,330.),vec2(508.,372.),11.,13.);
    float x=p.x;
    float top=max(max(320.+.165*(x-540.),330.+.41*(x-581.)),
        max(342.+.60*(x-616.),max(358.+.83*(x-637.),379.+1.34*(x-660.))));
    float bottom=min(477.,min(417.+.93*(x-489.),min(451.+.46*(x-531.),473.-.16*(x-632.))));
    float crest=x>537. ? top : x>506. ? 346. : x>483. ? 348. : 401.;
    float head=max(max(crest-p.y,p.y-bottom),484.-x);
    return min(haft,head);
}
vec2 hinge_point(vec2 p,float angle){
    float a=cos(angle),b=sin(angle);
    return vec2(p.x*a-p.y*b,p.x*b+p.y*a);
}
vec4 ink_patch(vec2 s,vec2 page,float level){
    if(any(lessThan(s,vec2(1.5))) || any(greaterThan(s,sheet.zw-vec2(1.5))))return vec4(0.);
    return textureLod(atlas,(sheet.xy+s)/page,level);
}
vec4 combine_ink(vec4 back,vec4 top){
    float base=back.a*(1.-top.a);
    float total=base+top.a;
    return vec4((top.rgb*top.a+back.rgb*base)/max(total,.0001),total);
}

#include "res://art/Retinue/Gait/WardenGait.gdshaderinc"

// The pin is the existing hand, not the middle of the lantern or a light.
float lantern_shape(vec2 s) {
    float clip=mix(79.,111.,smoothstep(184.,226.,s.y));
    return smoothstep(177.5,181.5,s.y)*(1.-smoothstep(clip-3.,clip+3.,s.x));
}
vec2 lantern_rig(vec2 p) {
    vec2 chest=wisp_heart.xy;
    vec2 here=p-chest;
    vec2 uv=here/sheet.zw;
    // Head leads; hair and the two torn panels oppose the trailing hand.
    float crown=1.-smoothstep(.36,.82,uv.y);
    float arm=1.-smoothstep(95.+wisp_hand.x,191.+chest.x,p.x);
    arm*=1.-smoothstep(193.+wisp_hand.y,363.,p.y);
    vec2 shift=mix(chest*crown,wisp_hand.xy,arm);
    float spare=smoothstep(236.,342.,here.x)*(1.-smoothstep(410.,485.,here.x));
    float wrist=1.-smoothstep(22.,112.,abs(here.y-265.-wisp_heart.z));
    shift.y+=spare*wrist*wisp_heart.z;
    float fringe=smoothstep(.35,.86,uv.x);
    float upper=fringe*smoothstep(-.07,.14,uv.y)*(1.-smoothstep(.26,.49,uv.y));
    shift.y+=upper*wisp_heart.w;
    float skirt=smoothstep(.42,.82,uv.y)*smoothstep(.21,.48,uv.x);
    shift.x+=skirt*(1.-smoothstep(.57,.98,uv.x))*wisp_fringe.x;
    shift.y+=skirt*fringe*wisp_fringe.y*.86;
    return shift;
}
vec2 lantern_source(vec2 p) {
    vec2 pivot=vec2(64.,180.);
    vec2 s=pivot+hinge_point(p-pivot-wisp_hand.xy,-wisp_hand.z);
    s.x-=wisp_fringe.w*smoothstep(338.,407.,s.y);
    return s;
}
vec4 lantern_ink(vec2 s,vec2 page,float level) {
    vec4 lit=ink_patch(s,page,level);
    lit.a*=lantern_shape(s);
    float wick=(1.-smoothstep(.68,1.33,length((s-vec2(65.,278.))/vec2(51.,53.))));
    float ember=wick*smoothstep(.18,.77,lit.r-lit.g*.68);
    vec3 amber=vec3(lit.r*.87,lit.g*.72+lit.r*.31,lit.b*.72+lit.r*.08);
    lit.rgb=mix(lit.rgb,amber,ember);
    lit.rgb+=ember*wisp_fringe.z*vec3(.15,.27,.11);
    float core=(1.-smoothstep(.12,.96,length((s-vec2(61.,282.))/vec2(41.,53.))));
    lit.rgb+=court_ink*core*vec3(.24,.159,.063)*smoothstep(.16,.79,lit.a);
    return lit;
}

void fragment(){
    if(folio_alive>.5){
        // The assembled 2D parts are already on this one page. This branch
        // only lights their actual color and coverage; it does not bend it.
        vec4 c=texture(atlas,UV);
        vec2 p=UV*vec2(textureSize(atlas,0))-folio_border;
        vec2 u=p/folio_size;
        float rim=smoothstep(.075,.672,fwidth(c.a))*.73;
        float key=smoothstep(-1.25,2.5,local.y*.72-local.x*.68);
        vec3 ink=retinue_paint(c.rgb,u,p,unit_kind,key,rim);
        vec3 pigment=court_actor(ink*tint.rgb,root.xz,court_ink);
        float crest=(1.-smoothstep(.07,.43,abs(u.x-.43)))*(1.-smoothstep(.64,.90,u.y));
        pigment+=vec3(.122,.052,.026)*crest*rim*folio_phase;
        if(counter_gap>.5)
            pigment=mix(pigment,vec3(1.,.76,.37),.52*rim*(1.-smoothstep(.47,.78,u.y)));
        vec2 pulse=(u-vec2(.42-.12*force.x,.43-.10*force.y))*vec2(1.07,1.);
        float blow=(1.-smoothstep(.064,.231,length(pulse)));
        pigment+=vec3(.29,.235,.18)*reaction*blow;
        float density=body_density(c.a,unit_kind);
        vec2 stride=fwidth(hero_coord)*1.23;
        if(hero_relief>.001 && density>.29 && all(greaterThan(hero_coord,vec2(0.))) &&
           all(lessThan(hero_coord,vec2(1.))))
            pigment=mix(pigment,edge_of_silk(pigment,hero_coord,stride),hero_relief);
        ALBEDO=pigment;
        ALPHA=density*tint.a;
    }else{
    vec2 page=vec2(textureSize(atlas,0));
    vec2 p=UV*page-sheet.xy;
    if(tread_pad.y>0. && folio_alive<.5)p+=(2.*p/sheet.zw-1.)*tread_pad.y;
    vec2 u=p/sheet.zw;
    float mip=clamp(log2(max(1.,length(dFdx(p)))),0.,3.);
    vec2 q=p;
    float charge=action.x;
    float hit=action.y;
    bool wolf=unit_kind>.5 && unit_kind<1.5;
    bool lantern=unit_kind>1.5 && unit_kind<2.5;
    bool general=unit_kind>2.5;
    bool wisp=lantern && wisp_hand.w>.5;
    float thorax=1.-smoothstep(.47,.73,u.y);
    float inside=smoothstep(.00,.09,u.x)*(1.-smoothstep(.91,1.,u.x));
    vec2 pose=vec2(0.);
    // Upper body leads. The base point of a committed danger never moves.
    pose.x+=inside*thorax*(8.*bearing.x-6.*movement.x);
    pose.y+=thorax*(3.*bearing.y-7.*movement.y);
    pose+=force*vec2(17.,11.)*thorax;
    float belt=1.-smoothstep(.05,.25,abs(u.y-.52));
    // Counter-swing the loose shoulder against the leading leg. The belt
    // turns later than the chest; the planted lower leg never shares this warp.
    pose.x+=inside*belt*(6.*movement.x+charge*5.);
    if(general && tread_pad.y>0.){
        // The independent thigh and greave art is composited below; do
        // not drag the old wide standing pose across the floor. The torso
        // still carries the same upper-body cadence and visible weight.
        // Chest countertwist, a lower shoulder on the receiving side and
        // the free end of the red silk catching up a little later.
        vec2 brace=vec2(-5.5*movement.x,-4.1*movement.y);
        float across=clamp((346.-p.x)/180.,-1.,1.);
        pose+=(brace+vec2(0.,6.7*across*movement.x))*inside*thorax;
        pose.x-=inside*belt*8.5*movement.x;
        float mantle=smoothstep(385.,600.,p.x)*(1.-smoothstep(202.,295.,p.y));
        float mane=smoothstep(157.,354.,p.x)*(1.-smoothstep(79.,189.,p.y));
        pose+=vec2(5.7*tread_lag.x,-13.*tread_lag.x+5.*tread_lag.y)*mantle;
        pose+=vec2(7.*tread_lag.x,-6.*tread_lag.x)*mane;
    }else if(!lantern){
        pose+=offsets.xy*joint(p,heels.xy,general?136.:98.,wolf?100.:122.);
        pose+=offsets.zw*joint(p,heels.zw,general?115.:95.,wolf?96.:105.);
    }
    if(general && cast_body.w>.5){
        float coil=cast_body.x,follow=cast_body.y;
        float claw=1.-smoothstep(.095,.33,length((u-vec2(.147,.51))*vec2(1.,1.04)));
        float high=1.-smoothstep(.41,.73,u.y);
        vec2 lead=vec2(mix(22.,11.,round_hit)*coil-mix(30.,18.,round_hit)*follow,
            mix(9.,-19.,round_hit)*coil+mix(12.,21.,round_hit)*follow+cast_body.z*36.);
        pose.y+=claw*(9.*movement.x+mix(-18.,20.,round_hit)*coil+mix(14.,-11.,round_hit)*follow);
        pose.x+=claw*inside*(coil*12.-follow*16.);
        pose+=lead*high*vec2(inside,1.);
    }else if(general){
        // Only the raised shoulder, hand and outer head of the axe lead the
        // swing. A sweep draws outward; the disc preparation lifts instead.
        float haft=smoothstep(.50,.80,u.x)*smoothstep(.32,.56,u.y)
            *(1.-smoothstep(.79,.91,u.y));
        float hand=1.-smoothstep(.12,.31,length((u-vec2(.18,.50))*vec2(1.,1.1)));
        pose.y+=hand*(9.*movement.x+7.*charge);
        pose.y+=haft*(hit*27.-charge*mix(16.,51.,round_hit));
        pose.x+=inside*haft*(charge*mix(23.,6.,round_hit)-hit*20.);
        pose.y+=thorax*(charge*mix(8.,-12.,round_hit)+hit*13.)+hand*(charge*8.-hit*10.);
        pose.x+=thorax*inside*(charge*14.-hit*17.);
    }else if(wolf){
        float muzzle=(1.-smoothstep(.13,.51,length(u-vec2(.19,.47))))*(1.-smoothstep(.69,.87,u.y));
        pose.x+=inside*thorax*(charge*18.-hit*16.);
        pose.y+=muzzle*(charge*25.-hit*10.-5.*movement.x);
    }else if(wisp){
        pose=lantern_rig(p+vec2(0.,wisp_air))-vec2(0.,wisp_air);
    }else if(lantern){
        float lamp=(1.-smoothstep(.15,.31,u.x))*smoothstep(.21,.37,u.y);
        pose.y+=lamp*(-24.*charge+14.*hit+7.*movement.x);
        pose.x+=smoothstep(.49,.94,u.y)*(11.*movement.x+7.*bearing.x)*inside;
    }else{
        float blade=(1.-smoothstep(.15,.43,u.x))*smoothstep(.35,.51,u.y)
            *(1.-smoothstep(.61,.76,u.y));
        pose.y+=blade*(-12.*movement.x);
        pose.y+=blade*(18.*hit-13.*charge-7.*movement.x);
        pose.x+=inside*thorax*(charge*12.-14.*hit);
        pose.y+=thorax*(7.*charge+6.*hit);
    }
    if(paw_paint>1.5){
        // Overlapping shoes use the closest patch. A double correction can
        // tear the planted knee when the two supports cross in projection.
        float a=length(p-heels.xy-offsets.xy);
        float b=length(p-heels.zw-offsets.zw);
        pose=a<=b?planted_patch(p,heels.xy,offsets.xy):planted_patch(p,heels.zw,offsets.zw);
    }else if(paw_paint>.5){
        float left_distance=length(p-heels.xy-offsets.xy);
        float right_distance=length(p-heels.zw-offsets.zw);
        float hind_left_distance=length(p-trailing.xy-hind_offsets.xy);
        float hind_right_distance=length(p-trailing.zw-hind_offsets.zw);
        float nearest=min(min(left_distance,right_distance),min(hind_left_distance,hind_right_distance));
        if(nearest==left_distance)pose=planted_patch(p,heels.xy,offsets.xy);
        else if(nearest==right_distance)pose=planted_patch(p,heels.zw,offsets.zw);
        else if(nearest==hind_left_distance)pose=planted_patch(p,trailing.xy,hind_offsets.xy);
        else pose=planted_patch(p,trailing.zw,hind_offsets.zw);
    }
    if(death_pose.x>0.){
        float knee=death_pose.x,down=death_pose.y,side=death_pose.z,weight=death_pose.w;
        float chin=(1.-smoothstep(.58,.96,u.y))*inside;
        float cloth=smoothstep(.34,.72,u.x);
        pose.x+=side*(weight*24.*chin*down+(1.-weight)*27.*cloth*down);
        pose.y+=mix(27.,53.,weight)*chin*knee+mix(43.,16.,weight)*cloth*down;
    }
    q-=pose;
    // The source atlas has no gutter. Discard pixels belonging to neighbouring
    // cells instead of pulling a bright sliver of the axe onto the soldier.
    float margin=unit_kind<.5 && paw_paint<.5?12.5:1.5;
    if(!wisp && boot_active<.5 && (q.x<margin || q.y<1.5 || q.x>sheet.z-1.5 || q.y>sheet.w-1.5)){ discard; }
    vec2 uv=(sheet.xy+q)/page;
    vec4 c;
    if(wisp){
        c=ink_patch(q,page,mip);
        c.a*=(1.-lantern_shape(q))*smoothstep(5.,12.,q.x);
        vec2 lamp=lantern_source(p+vec2(0.,wisp_air));
        vec4 flame=lantern_ink(lamp,page,mip);
        c=combine_ink(c,flame);
    }else if(general && boot_active>.5){
        c=stride_art(p,q,page,mip);
    }else{
        c=texture(atlas,uv);
    }
    // The forward arm must cover the body, not the foreground player.
    // Compose on this actor's ink *before* the existing hero contour pass.
    if(general && cast_limb.w>.001){
        vec2 base_centre=vec2(346.,237.);
        vec2 base_grip=vec2(445.,351.);
        vec2 fore=vec2(8.*bearing.x-6.*movement.x,3.*bearing.y-7.*movement.y)
            +force*vec2(17.,11.);
        fore+=vec2(mix(22.,11.,round_hit)*cast_body.x-mix(30.,18.,round_hit)*cast_body.y,
            mix(9.,-19.,round_hit)*cast_body.x+mix(12.,21.,round_hit)*cast_body.y+cast_body.z*36.);
        if(tread_pad.y>0. && folio_alive<.5)fore+=vec2(-5.5*movement.x,-4.1*movement.y);
        vec2 hinge=base_centre+fore;
        vec2 grip=hinge+hinge_point(base_grip-base_centre,cast_limb.x);
        vec2 arm=base_centre+hinge_point(p-hinge,-cast_limb.x);
        vec2 loose=hinge_point(p-grip,-cast_limb.y);
        loose.x/=max(cast_limb.z,.43);
        vec2 edge=base_grip+loose;
        float erase=1.-smoothstep(-.6,3.,min(gauntlet(q),crescent(q)));
        vec4 lower=c;
        if(erase>0.){
            vec4 lining=vec4(0.);
            if(q.x<466. && q.y<317.){
                lining=ink_patch(vec2(509.+.42*(q.x-390.),184.+.67*(q.y-237.)),page,mip);
                lining.rgb*=.53;
                lining.a*=1.-smoothstep(264.,314.,q.y);
            }
            lower=mix(c,lining,erase);
        }
        vec4 elbow=ink_patch(arm,page,mip);
        elbow.a*=1.-smoothstep(-.6,1.8,gauntlet(arm));
        vec4 metal=ink_patch(edge,page,mip);
        metal.a*=1.-smoothstep(-.6,1.8,crescent(edge));
        vec4 combined=combine_ink(combine_ink(lower,metal),elbow);
        c=mix(c,combined,cast_limb.w);
    }
    float luma=dot(c.rgb,vec3(.26,.62,.12));
    vec3 base=mix(c.rgb,luma*vec3(.93,1.,1.05),.19);
    float key=smoothstep(-1.25,2.5,local.y*.72-local.x*.68);
    vec3 room=mix(vec3(.68,.76,.81),vec3(1.12,1.11,1.075),key);
    vec3 ink=base*room*mix(.66,1.,smoothstep(-.15,.47,local.y));
    float side=1.-smoothstep(-.42,.59,local.x*from_x);
    // One shoulder or a small part of the breastplate, never head-to-toe.
    vec2 pressure=(u-vec2(.42-.12*force.x,.43-.10*force.y))*vec2(1.07,1.);
    if(paw_paint>1.5)pressure=(u-bruise_center)*sheet.zw/vec2(83.,96.);
    float blow=(.29+.71*side)*(1.-smoothstep(.064,.231,length(pressure)));
    // Screen-space differentials are evaluated unconditionally; no atlas
    // neighbour outside the actor is sampled to invent an outer halo.
    vec2 stride=fwidth(hero_coord)*1.23;
    float rim=smoothstep(.075,.672,fwidth(c.a))*.73;
    float density=smoothstep(.085,.91,c.a);
    if(court_ink>.5){
        ink=retinue_paint(c.rgb,u,q,unit_kind,key,rim);
        if(company_trim>.5)ink=company_dye(ink,c.rgb,u,rim);
        // A clean miss exposes only the upper edge of the mantle. Do this
        // before the hero relief pass, never by changing opacity or feet.
        if(counter_gap>.5){
            float shoulder=(1.-smoothstep(.52,.79,u.y))*smoothstep(.01,.12,u.y);
            ink=mix(ink,vec3(1.,.76,.37),shoulder*rim);
        }
        density=body_density(c.a,unit_kind);
    }else{
        float vapor=smoothstep(4.,10.,length(root.xz))*.12;
        ink=mix(ink,vec3(.16,.21,.245),vapor);
    }
    vec3 pigment=court_actor(ink*tint.rgb,root.xz,court_ink);
    pigment+=mix(vec3(.43,.28,.16),vec3(.29,.235,.18),court_ink)*reaction*blow;
    if(hero_relief>.001 && density>.29 && hero_coord.x>0. && hero_coord.y>0.
            && hero_coord.x<1. && hero_coord.y<1.)
        pigment=mix(pigment,edge_of_silk(pigment,hero_coord,stride),hero_relief);
    ALBEDO=pigment;
    ALPHA=density*tint.a;
    }
}
