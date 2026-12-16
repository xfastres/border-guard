shader_type spatial;
render_mode unshaded,cull_disabled;
uniform sampler2D flagstone : source_color,repeat_enable,filter_linear_mipmap_anisotropic;
uniform sampler2D pine : repeat_disable,filter_linear_mipmap;
uniform int treatment=1;
varying vec2 world;
void vertex(){world=(MODEL_MATRIX*vec4(VERTEX,1.)).xz;}
// All details are part of the masonry. No collision or threat silhouettes.
float ink_seam(float d,float width){
    return 1.-smoothstep(width-.014,width+.016,abs(d));
}
float ink_cut(float d,float width){
    return 1.-smoothstep(.0,width,max(d,0.));
}
float ink_bough(vec2 p){
    // Only the alpha of the project's existing pine is cast onto stone.
    // Its base and cliff stay off the playable ground. A constant soft
    // penumbra avoids a second, bright tree fighting the actors.
    vec2 uv=vec2((p.x+16.68-.47*p.y)/11.65,(p.y+6.55)/10.55);
    float branch=textureLod(pine,uv,3.16).a;
    return branch*(1.-smoothstep(.47,.66,uv.y))
        *smoothstep(.0,.047,uv.y)*(1.-smoothstep(.91,1.,uv.x));
}
vec3 pass_stone(vec2 p){
    // Worn gate flags lie across the route. The narrow side gutters use the
    // same stone as the walk, but at a different laying angle and scale.
    float lane=abs(p.x+.24)-7.08;
    float run=abs(lane);
    float pad=1.-smoothstep(.34,.37,run);
    float span=abs(fract(p.y*.1542857+.485+.179*step(0.,p.x))-.5);
    float gap=1.-smoothstep(.18,.188,span);
    float side=smoothstep(.33,.38,lane)*(1.-gap);
    vec2 q=p*.108;
    vec2 mortar=q.yx*vec2(.89,1.4)+vec2(.19,.67);
    vec3 pavement=texture(flagstone,q).rgb;
    vec3 courses=texture(flagstone,mortar).rgb;
    float cut=dot(mix(pavement,courses,side*.94),vec3(.24,.64,.12));
    float grain=texture(flagstone,p*.57+vec2(.51,.17)).r;
    float pale=texture(flagstone,p*.183+vec2(.71,.29)).g;
    // Slant of the eaves and irregular merlon gaps across two corners. Shade
    // lives in world space so it cannot scroll when the camera coasts.
    float skew=p.x-.48*p.y;
    float crenel=abs(fract((p.y+.59*p.x)/3.68)-.5);
    float notch=smoothstep(.16,.23,crenel);
    float roof=smoothstep(6.8,7.6,abs(skew+.84)+notch*1.59+.46*grain);
    float cold=1.-smoothstep(1.,9.5,abs(skew+2.1));
    float gleam=1.-smoothstep(.05,.86,abs(skew-2.7));
    float light=(.92+.21*cold)*(1.-roof*.25);
    float rain=cut*(.91+.46*pale+.64*grain);
    vec3 base=vec3(.202,.315,.397)*rain+vec3(.011,.018,.025);
    base*=light;
    base+=vec3(.010,.014,.018)*cold;
    base+=vec3(.017,.021,.025)*gleam*(pale+.18);
    float winter=smoothstep(5.8,9.8,abs(skew+.46)+grain*1.6);
    base+=vec3(.029,.041,.046)*winter*smoothstep(0.,.45,cut);
    // Side insets: dark frame, broken fret, frost at one edge, not a fence.
    float bed=dot(courses,vec3(.3,.6,.1));
    float soot=ink_seam(run-.37,.030)+ink_seam(run-.277,.012)*.56;
    vec2 key=vec2(lane*1.87,(fract((p.y+1.24)*1.16)-.5));
    float wall=max(abs(key.x)-.332,abs(key.y)-.405);
    float bar=max(abs(key.x)-.15,abs(key.y+.02)-.206);
    float fret=ink_seam(wall,.025)+ink_seam(bar,.026);
    float patina=clamp((grain*.79+pale*.61)*2.1,0.,1.);
    base=mix(base,vec3(.195,.262,.293)*(bed+.094)*light,pad*.46*(1.-gap));
    base*=1.-.38*soot*(1.-gap);
    base+=vec3(.126,.117,.095)*(fret*.64+ink_seam(lane+.353,.014))*patina*light*(1.-gap);
    // Fouled bronze at foot of a lamp, not an area marker.
    vec2 post=vec2(abs(p.x)-6.8,abs(p.y)-9.29);
    float amber=ink_cut(dot(post,post*vec2(.19,.057)),1.);
    base+=vec3(.271,.131,.051)*amber*(grain+pale+.11)*light;
    float pine_shade=ink_bough(p);
    base*=1.-pine_shade*.535;
    return base;
}
vec3 main_stone(vec2 p){
    vec2 q=p*.128;
    vec3 large=texture(flagstone,q).rgb;
    vec3 grain=texture(flagstone,world.yx*.029+vec2(.29,.43)).rgb;
    float v=dot(large,vec3(.21,.68,.11));
    float rain=(.71+grain.r*2.5)*v;
    float path=1.-smoothstep(1.2,6.8,abs(world.x*.56+world.y*.25));
    vec3 tone=vec3(.15,.31,.48)*rain+vec3(.010,.017,.024);
    tone+=path*vec3(.006,.009,.010);
    return tone;
}
void fragment(){
    vec3 tone=treatment==0?main_stone(world):pass_stone(world);
    // The darker drain and paired worn seams lie OUTSIDE the actual foot clamp.
    vec2 rim=abs(world)-vec2(15.5,9.);
    float edge=max(rim.x,rim.y);
    float seam=1.-smoothstep(.035,.078,abs(edge-.13));
    float border=1.-smoothstep(.007,.035,abs(edge+.045));
    float dust=texture(flagstone,world*.38).r;
    vec3 dry=mix(tone,vec3(.012,.017,.024),smoothstep(.02,1.5,edge)*.94);
    dry=mix(dry,vec3(.007,.01,.015),seam*.66);
    ALBEDO=dry+border*vec3(.084,.081,.067)*(.41+dust*5.);
}
