shader_type spatial;
render_mode unshaded,blend_mix,cull_disabled,depth_draw_never,depth_test_disabled;

// Caster: upright open gate, locked to the skill ward.
// Recipient: three falling needles all at contact, never seeking or falling late.
uniform float phase;
uniform float shape;
uniform float flank;
uniform float restraint;
uniform float sparse;
uniform vec2 occluder;
uniform vec2 palm;

float quill(vec2 p,vec2 root,vec2 end,float belly,float bias) {
    vec2 stroke=end-root;
    float span=length(stroke);
    vec2 along=stroke/span;
    vec2 at=p-root;
    float t=dot(at,along)/span;
    float wing=dot(at,vec2(-along.y,along.x));
    float contour=smoothstep(-.07,bias,t)*(1.-smoothstep(bias-.02,1.02,t));
    float width=belly*(.16+.84*contour);
    float axis=max(-t,t-1.)*span;
    float dist=max(axis,abs(wing+.28*wing*abs(wing)*.021)-width);
    return 1.-smoothstep(-.48,.69,dist);
}
void fragment(){
    vec2 p=(UV-vec2(.5))*96.;
    float t=clamp(phase,0.,1.);
    float decel=t*(2.-t);
    float strength=1.-.23*restraint;
    float trim=(1.-sparse)*(1.-.76*restraint);
    float white=0.;
    float green=0.;
    float hot=0.;
    float deep=0.;
    if(shape<.5){
        // Ward, not damage. A small knot stays with the open palm.
        vec2 r=vec2(abs(p.x),p.y);
        float dominant=.5+.5*sign(p.x)*clamp(palm.x/20.,-1.,1.);
        float fan=decel*(1.-.27*t);
        float aim=clamp(palm.y*.086,-2.8,2.8);
        float lead=mix(.76,1.,dominant);
        float span=13.+3.*dominant+10.*lead*fan;
        float mid=1.-9.*fan+aim+3.5*(1.-dominant);
        float tilt=clamp((r.y-mid)/span,-1.1,1.1);
        float outer=25.+10.*fan+2.*dominant;
        // Open-sided ink held outside the shoulder line. Both broken paths
        // lean, so changing hands doesn't imply a second sword.
        r.x+=6.8*tilt*tilt+(1.7+4.2*dominant)*tilt;
        vec2 a=vec2(outer,mid+span);
        vec2 b=vec2(outer-1.8,mid-span);
        vec2 c=mix(a,b,.15+.38*fan);
        deep=quill(r,a,b,2.7,.68);
        green=quill(r,a,b,1.87,.69);
        white=quill(r,c+vec2(.74,2.),b+vec2(.63,-1.1),1.03,.60);
        hot=quill(r,c-vec2(.37,5.),c+vec2(-2.36,5.),1.28,.57);
        float hair=quill(r,a+vec2(2.83,-5.),b+vec2(3.5,7.),1.04,.45);
        float end=quill(r,b+vec2(.51,7.),b+vec2(-3.7,-1.8),1.12,.44);
        green=max(green,trim*hair);
        hot=max(hot,trim*end);
        vec2 stroke=p-palm;
        stroke.x*=flank;
        float pin=quill(stroke,vec2(0.,-4.),vec2(.34,3.),1.8,.55);
        float tick=quill(stroke,vec2(-3.,-.6),vec2(3.,.4),.92,.5);
        hot=max(hot,trim*max(pin,tick)*(1.-t));
        strength*=.92-.28*t;
    }else{
        vec2 r=vec2(p.x*flank,p.y);
        vec2 root=vec2(25.-4.*decel,-36.+18.*decel);
        vec2 end=vec2(6.,22.);
        float tail=1.-smoothstep(.02,.81,t);
        vec2 barb=vec2(6.,2.)*(1.-.28*t);
        vec2 guard=mix(root,end,.18);
        green=quill(r,root,end,2.25,.28);
        deep=quill(r,root,end,3.34,.27);
        white=quill(r,guard+vec2(.83,.48),end,.98,.19);
        hot=quill(r,guard-barb,guard+barb,1.8,.46);
        float outer=quill(r,root+vec2(12.+4.*decel,14.),end+vec2(6.,-3.),1.30,.36);
        float inner=quill(r,root+vec2(-18.-2.*decel,8.),end+vec2(-5.,-4.),1.30,.28);
        green=max(green,max(outer,inner)*trim*tail);
        vec2 fleck=vec2(7.+14.*decel,1.+12.*decel);
        hot=max(hot,quill(r,end+fleck,end+fleck*1.43,1.43,.52)*tail*trim);
        float spark=quill(r,end+vec2(-6.,-1.),end+vec2(8.,0.),1.49,.51);
        float dash=quill(r,end+vec2(1.,-4.),end+vec2(.65,5.),1.18,.35);
        white=max(white,max(spark,dash)*(1.-smoothstep(.03,.40,t)));
        strength*=smoothstep(.0,.67,1.-t);
        strength*=smoothstep(1.,1.34,length((p-occluder)/vec2(18.,38.)));
    }
    vec3 ink=mix(vec3(.068,.117,.146),vec3(.363,.671,.707),green);
    ink=mix(ink,vec3(.96,.955,.852),white);
    ink=mix(ink,vec3(.88,.82,.633),hot);
    ALBEDO=OUTPUT_IS_SRGB?ink:pow(ink,vec3(2.2));
    ALPHA=max(max(max(green,hot),white),.54*deep)*strength;
}
