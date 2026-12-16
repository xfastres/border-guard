shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never;
uniform float heading;
uniform float half_arc;
uniform float radius;
uniform float progress=0.;
uniform float tactic=0.;
uniform float rift_half=0.;
uniform float bank=0.;
uniform float dry_line=0.;
uniform vec2 legal_half=vec2(0.);
varying vec2 ground;
varying vec2 world;

void vertex() {
    ground=VERTEX.xz/radius;
    world=(MODEL_MATRIX*vec4(VERTEX,1.)).xz;
}
// Only short pieces of ink *inside* the one locked warning. No second
// perimeter, no unmarked hits, no silhouette outside the damage support.
float attack_sign(float r,float a) {
    float x=r*cos(a), y=abs(r*sin(a));
    float taper=smoothstep(.46,.66,r)*(1.-smoothstep(.85,.98,r));
    if(tactic>4.5){
        // Foretold pool: four inward-moving paired chevrons.
        float tip=max(abs(x),y)+.74*min(abs(x),y);
        return (1.-smoothstep(.014,.048,abs(tip-(.78-.39*progress))))*
            (1.-smoothstep(.12,.22,min(abs(x),y)));
    }
    if(tactic>3.5){
        // The hooked return: offset strokes curling in from either side.
        float curl=abs(abs(a)-(.43+(r-.77)*.94));
        return taper*(1.-smoothstep(.016,.067,curl));
    }
    if(tactic>2.5){
        float block=abs(abs(x)-y)+abs(r-.77)*.86;
        return 1.-smoothstep(.038,.116,block);
    }
    if(tactic>1.5){
        // Two tapered fang marks on the line of approach.
        float tooth=abs(y-(.28-.22*x));
        return taper*(1.-smoothstep(.017,.075-.04*x,tooth))*step(.2,x);
    }
    return taper*(1.-smoothstep(.024,.071,abs(r-.77+.10*a)))*
        (1.-smoothstep(.29,.64,abs(a)));
}

void fragment() {
    float r=length(ground);
    float t=r<.000001 ? 0. : atan(ground.y,ground.x)-heading;
    float a=atan(sin(t),cos(t));
    // The one committed footprint remains identical to Danger.Contains.
    // The soft inner edge never moves the support or changes the angle.
    float outside=half_arc>3.1415 ? r-1. : max(r-1.,(abs(a)-half_arc)*r);
    float along=0., flank=0.;
    if(rift_half>0.){
        // Same world-space capsule as the locked paw strike. The centre
        // line and the two endcaps never follow a dodging player.
        vec2 axis=vec2(cos(heading),sin(heading));
        vec2 delta=ground*radius;
        along=dot(delta,axis);
        flank=abs(dot(delta,vec2(-axis.y,axis.x)));
        vec2 pick=axis*clamp(along,rift_half,radius-rift_half);
        outside=(length(delta-pick)-rift_half)/radius;
        r=along/radius;
    }else if(abs(bank)>.5){
        float signed_z=world.y*bank-dry_line;
        if(signed_z>=0.){discard;}
        outside=max(outside,signed_z/radius);
    }
    if(outside>0.){discard;}
    // One perimeter. A tint advances across the low-alpha bed; it is
    // deliberately not another hard circle that looks like a safe pocket.
    float grain=.5+.5*sin(21.*r+13.*a)*sin(37.*r-11.*a);
    float rim=rift_half>0.?1.-smoothstep(.021,.115,-outside*radius):
        1.-smoothstep(.010,.041,-outside);
    float passby=smoothstep(r-.105,r+.05,progress);
    float field=.104+.070*passby+.037*grain;
    float crest=.72+.14*smoothstep(.62,1.,progress);
    vec2 edge=abs(world)-legal_half;
    float legal=legal_half.x<=0. ? 1. : 1.-smoothstep(.006,.19,max(edge.x,edge.y));
    field*=.27+.73*legal;
    crest*=.45+.55*legal;
    vec3 pigment=mix(vec3(.739,.116,.057),vec3(.825,.183,.095),passby*.65+grain*.24);
    if(rift_half>0.){
        // Pale grooves left by the three leading claws. Their shafts
        // lengthen across the ice; their tips follow the moving crest.
        float gap=(.18+.69*progress)*radius-along;
        float u=clamp(gap*.88,0.,1.);
        float width=.014+.085*u;
        float bend=.116+u*(.73-.32*u)+.018*sin(9.*along+5.*progress);
        float gouge=1.-smoothstep(width*.3,width+.028,abs(flank-bend));
        float flank_ink=gouge*smoothstep(.0,.16,gap)*(1.-smoothstep(.76,1.3,gap));
        float core=1.-smoothstep(.022,.107,flank);
        float main_ink=core*smoothstep(-.36,-.15,gap)*(1.-smoothstep(.27,.85,gap));
        float claw=max(main_ink,flank_ink)*legal*(.73+.27*grain);
        field+=.46*claw;
        pigment=mix(pigment,vec3(.98,.79,.55),claw);
    }else if(abs(bank)>.5){
        // Two short foaming crests on the wet side, never another peril ring.
        float x=ground.x;
        float row=(dry_line-bank*world.y)/(dry_line+radius);
        float rise=row+.026*sin(14.*x+progress*3.)-progress*.66;
        float wake=min(abs(rise-.08),abs(rise-.24));
        float foam=(1.-smoothstep(.007,.036,wake))*(1.-smoothstep(.50,.84,abs(x)))*legal;
        field+=.26*foam;
        pigment=mix(pigment,vec3(.99,.59,.35),foam);
    }else if(tactic>.5){
        float sign_ink=attack_sign(r,a)*(.64+.36*progress)*legal;
        field+=.32*sign_ink;
        pigment=mix(pigment,vec3(1.,.59,.32),sign_ink);
    }
    ALBEDO=mix(pigment,vec3(1.,.478,.302),rim);
    ALPHA=max(field,crest*rim)*(1.-smoothstep(-.004,.003,outside));
}
