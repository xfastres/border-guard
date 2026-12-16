shader_type spatial;
render_mode unshaded,cull_disabled,depth_draw_never;
// This paint is a promise of an arrival, not a damage footprint. Keep it
// behind the vermilion danger plane. The countdown lives in Approach().
uniform float role = 0.;
uniform float remaining = .5;
uniform float salt = 0.;

float paper(vec2 p) {
    vec3 ink = fract(p.xyx * vec3(.1031,.1030,.0973));
    ink += dot(ink,ink.yzx+33.33);
    return fract((ink.x+ink.y)*ink.z);
}
float nib(vec2 p,vec2 a,vec2 b,float near_w,float far_w,float bend) {
    vec2 d = b-a;
    float t = clamp(dot(p-a,d)/dot(d,d),0.,1.);
    vec2 c = a+d*t+vec2(-d.y,d.x)*(4.*bend*t*(1.-t));
    float width = mix(near_w,far_w,t);
    return 1.-smoothstep(width-.014,width+.018,length(p-c));
}
// Ground plane coordinates, with +Z always towards the lower screen edge.
varying vec2 stone;
uniform float span = 1.8;
void vertex() { stone=VERTEX.xz*(2./span); }

void fragment() {
    vec2 p=stone;
    float along=1.-smoothstep(.0,.37,remaining);
    float rush=1.-smoothstep(.0,.13,remaining);
    float ready=.51*(1.-smoothstep(.0,.95,remaining))+.49*along;
    vec2 brush=vec2(p.x,p.y+.225*p.x);
    float grain=paper(floor(p*48.)+salt*24.);
    float fleck=paper(floor(brush*vec2(10.,27.))+salt*13.);
    float cut=sin(38.*brush.y+sin(p.x*20.+salt))*sin(26.*p.x+salt);
    float mottle=(grain-.5)*.08+(fleck-.5)*.20+.045*cut;
    float rim=length(brush*vec2(1.10,1.61))+mottle;
    float shadow=length((brush-vec2(.02,.10))*vec2(1.05,3.4))+mottle;
    float base=(1.-smoothstep(.32,.96,rim))*.51;
    base=max(base,(1.-smoothstep(.42,.94,shadow))*.92);
    float stroke=nib(brush,vec2(-.81,.15),vec2(.77,.079),.005,.042,.01);
    float chip=nib(brush,vec2(.49,.137),vec2(.73,.24),.037,.008,.07);
    stroke=max(stroke,max(chip,nib(brush,vec2(-.44,.165),vec2(-.72,.27),.039,.008,-.04)));
    float crack=nib(brush,vec2(-.65,.13),vec2(.55,.10),.014,.019,-.034);
    float splash=step(.82,fleck)*step(.7,grain)*(1.-smoothstep(.46,1.,rim));
    float open=1.-smoothstep(.0,.117,remaining);
    float settling=smoothstep(.0,.123,-remaining);
    float k=.84-.36*ready+.12*open;
    vec2 punct=vec2(abs(p.x),p.y*sign(p.x));
    float flank=nib(punct,vec2(k-.16,-.4),vec2(k+.063,.18),.001,.037,-.087);
    flank=max(flank,nib(punct,vec2(k+.025,.014),vec2(k+.12,-.15),.04,.003,-.14));
    // A new enemy is announced by its silhouette: curved blade, three
    // spoor cuts, blind hanging lamp, or the General's high twin horns.
    vec2 q=p*mix(1.14,.875,ready)+vec2(.018,.054+.118*ready+.163*open);
    float icon=0.;
    float accent=0.;
    if(role<.5) {
        vec2 brow=vec2(abs(q.x+.11),q.y+.155);
        icon=nib(brow,vec2(.177,-.16),vec2(.20,.07),.016,.043,-.226);
        icon=max(icon,nib(brow,vec2(.16,.081),vec2(.105,.169),.074,.012,.0));
        icon=max(icon,(1.-smoothstep(.185,.214,length(brow*vec2(.97,.85))))*(1.-smoothstep(-.105,-.025,brow.y)));
        icon=max(icon,nib(q,vec2(.035,.206),vec2(.45,-.264),.061,.01,.097));
        icon=max(icon,nib(q,vec2(-.15,.39),vec2(.056,.18),.031,.026,.038));
        accent=nib(brow,vec2(.050,.056),vec2(.142,.0),.023,.036,.096);
        accent=max(accent,nib(q,vec2(-.067,.103),vec2(.113,.283),.016,.024,-.01));
    } else if(role<1.5) {
        icon=nib(q,vec2(.357,-.264),vec2(.019,.394),.061,.002,.074);
        icon=max(icon,nib(q,vec2(.178,-.488),vec2(-.24,.42),.085,.011,.078));
        icon=max(icon,nib(q,vec2(-.115,-.336),vec2(-.401,.144),.053,.003,.062));
        accent=nib(q,vec2(-.09,.337),vec2(-.242,.541),.018,.002,.01);
    } else if(role<2.5) {
        vec2 bulb=vec2(abs(q.x),q.y);
        icon=nib(bulb,vec2(.027,-.29),vec2(.274,-.216),.053,.023,.054);
        icon=max(icon,nib(bulb,vec2(.177,-.176),vec2(.163,.132),.026,.049,-.057));
        icon=max(icon,nib(bulb,vec2(.18,.163),vec2(.01,.218),.035,.061,.059));
        icon=max(icon,nib(q,vec2(.025,-.457),vec2(-.016,-.303),.018,.025,-.091));
        icon=max(icon,nib(q,vec2(.012,.239),vec2(-.025,.471),.039,.013,.097));
        accent=nib(q,vec2(-.012,.05),vec2(.031,-.177),.092,.008,-.183);
    } else {
        vec2 v=vec2(abs(q.x),q.y);
        icon=nib(v,vec2(.09,.083),vec2(.345,-.42),.098,.004,.295);
        icon=max(icon,nib(v,vec2(.211,.129),vec2(.0,.398),.055,.013,-.035));
        accent=nib(v,vec2(.01,-.18),vec2(.178,-.107),.035,.017,.0);
        accent=max(accent,nib(v,vec2(.13,.11),vec2(.056,.163),.034,.006,.1));
    }
    // Fade only the emblem as the ink rises; never leave a solid unit
    // the player can see but cannot hit. The actual body arrives in ink.
    float vanish=1.-smoothstep(.0,.059,remaining);
    icon*=1.-.61*vanish;
    accent*=1.-.54*vanish;
    // On the first active tick the symbol is gone. Only the fracture
    // can remain under the feet, fading for at most seven steps.
    if(remaining<=0.) {
        icon=0.;
        accent=0.;
        flank=0.;
    }
    float fibers=clamp(.83+.21*grain+.039*cut,.63,1.);
    float detail=clamp(max(flank*(.16+.55*ready-.5*open),(.35+.42*ready-.25*open)*stroke)+.35*splash,0.,1.);
    float growth=1.-smoothstep(.03,.55,remaining);
    vec2 smoke=vec2(p.x + sin(p.y*10.+salt)*.055,p.y) + vec2(.04,.26);
    float stream=nib(smoke,vec2(-.32,.26),vec2(-.44,-.25-growth*.38),.105,.01,.114);
    stream=max(stream,nib(smoke,vec2(.20,.32),vec2(.28,-.22-growth*.13),.085,.004,.26));
    stream*=.43+.56*fleck;
    base=max(base,stream*(.47+.42*growth));
    vec2 split=vec2(abs(p.x+.015*cut),p.y);
    float rift=nib(split,vec2(.094,.082),vec2(.618,-.72+settling*.46),.16,.013,.081);
    rift=max(rift,nib(split,vec2(.34,.086),vec2(.85,-.46+settling*.34),.128,.004,-.093));
    rift+=nib(split,vec2(.004,.021),vec2(.23,-.74+settling*.41),.089,.012,.132);
    float plume=smoothstep(.0,.09,open)*open*(1.-settling);
    base=max(base,clamp(rift,0.,1.)*plume*(.57+.32*grain));
    detail=max(detail,splash*plume*.74);
    vec3 soot=vec3(.032,.040,.061);
    vec3 copper=mix(vec3(.777,.391,.292),vec3(1.,.624,.395),ready);
    vec3 bone=mix(vec3(.576,.623,.652),vec3(1.,.912,.777),ready);
    vec3 hue=mix(soot,copper*mix(.86,1.,rush),max(.44*crack,detail));
    hue=mix(hue,bone*fibers,icon);
    ALBEDO=mix(hue,copper,accent);
    ALPHA=clamp(max(base,max(detail,max(icon,accent)*.97)),0.,1.)*((1.-settling)*(1.-smoothstep(.85,.946,max(abs(p.x),abs(p.y)))));
}
