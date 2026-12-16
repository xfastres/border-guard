// Three crossings on the same walkable flagstones. All marks are world-anchored,
// below the dedicated waypoint and warning passes. No spare interact glyphs.

// In the west the retaining wall has fallen away into a windward bank.
// A narrow shadow and broken edge separate snow from stone, not a hard
// contour that could be read as the edge of an attack.
vec3 broken_parapet(vec3 stone,vec2 p,float grain,float dust){
    if(p.x< -18.9 || p.x> -5.2 || p.y> -2.08)return stone;
    float section=smoothstep(-18.86,-15.81,p.x)*(1.-smoothstep(-8.15,-5.23,p.x));
    float wind=.37*sin(p.x*1.32)+.19*sin(p.x*2.84)+.46*sin(p.x*.64);
    float d=-p.y-5.38+section*(1.31+wind)+1.72*(grain-.325)+.70*(dust-.299);
    float rim=1.-smoothstep(.022,.252,abs(d+.04));
    float drift=smoothstep(-.124,.133,d);
    float ice=smoothstep(.05,1.03,d);
    vec3 snow=mix(vec3(.286,.385,.448),vec3(.537,.633,.647),ice);
    snow*=.633+.76*grain+.40*dust;
    float layer=1.-smoothstep(.06,.15,abs(d-.71+.15*sin(p.x*2.3)));
    snow+=vec3(.064,.077,.079)*layer;
    float depth=1.-smoothstep(6.,8.86,-p.y);
    snow*=.41+.59*depth;
    return mix(stone*(1.-.33*rim*section),snow,drift*section);
}

// Between the raised cutwaters a different paving bond and two banks of
// bronze weep holes span the canal; the whole deck remains walkable.
vec3 canal_bridge(vec3 stone,vec2 p,float grain,float dust){
    float width=abs(p.x-12.);
    if(width>4.27)return stone;
    float edge=abs(p.y);
    float phase=(p.x-8.)*1.377+.053*(grain-.31);
    float slat=abs(fract(phase)-.5);
    float gap=1.-smoothstep(.003,.076,.5-slat);
    float side=.5+.5*fract(floor(phase)*.615);
    float glow=max(.0,1.-.18*edge);
    float shade=.57+.51*grain+.46*dust+.16*side;
    vec3 deck=vec3(.217,.197,.167)*shade;
    deck+=glow*vec3(.069,.056,.045);
    deck*=1.-.39*gap;
    deck+=vec3(.044,.040,.034)*line(slat-.413,.032);
    if(edge>3.94){
        float toe=abs(edge-4.92);
        float grille=abs(fract((p.x-8.)*4.13)-.5);
        float slot=(1.-smoothstep(.221,.334,grille))*(1.-smoothstep(.29,.38,toe));
        float lips=line(toe-.412,.045)+line(toe-.51,.021);
        deck*=1.-.51*slot-.14*(1.-smoothstep(.34,.47,toe));
        deck+=vec3(.223,.163,.075)*shade*lips;
        float stud=line(slat-.008,.060)*line(toe-.568,.035);
        deck+=vec3(.334,.216,.107)*stud;
    }
    float step_lip=line(width-3.91,.032)+line(width-4.08,.053);
    deck=mix(deck,vec3(.238,.198,.144)*shade,smoothstep(3.82,3.96,width));
    return mix(stone,deck,1.-smoothstep(4.09,4.25,width))+vec3(.131,.093,.049)*step_lip;
}

vec3 canal_water(vec3 bank,vec2 p,float grain,float dust){
    float width=abs(p.x-12.);
    if(width>4.42 || abs(p.y)<5.74)return bank;
    float depth=abs(p.y)-5.75;
    // Scroll the old mineral texture as a ripple field, not a new bitmap.
    // Fixed mip level: the water occupies a clipped strip outside the sill.
    vec2 flow=p*vec2(.15,.395)+vec2(.0,TIME*.019);
    float waves=textureLod(slate,flow,1.).g;
    float sheen=smoothstep(.306,.438,waves+.09*grain);
    vec3 water=mix(vec3(.048,.094,.111),vec3(.113,.202,.207),sheen);
    float glint=smoothstep(.42,.56,waves+grain*.20);
    water+=glint*vec3(.135,.189,.188);
    float bridge_shade=1.-smoothstep(.40,1.56,depth);
    water*=1.-bridge_shade*.50;
    float arch=abs(fract((p.x-8.)*.25)-.5);
    float lip=max(depth-.20,arch-.346);
    float hole=1.-smoothstep(.278,.37,arch);
    vec3 stone=vec3(.232,.193,.171)*(.62+grain+.26*dust);
    float beam=1.-smoothstep(.41,.55,depth+hole*.26);
    stone*=1.-.43*hole;
    water=mix(water,stone,beam);
    water+=vec3(.236,.168,.092)*line(lip,.034)*(1.-smoothstep(.14,.34,depth));
    return mix(bank,water,1.-smoothstep(3.87,4.35,width));
}

// Processional causeway into a single, worn octagonal dais under the
// throne. Keep it matte, open in the west, broken at the joints; no red
// ring and no ceremonial decal at the hero's feet.
vec3 altar_path(vec3 base,vec2 p,float grain,float dust){
    vec2 q=p-vec2(13.5,.66);
    vec2 a=abs(q);
    float wear=smoothstep(.16,.54,grain+.69*dust-.10);
    float axis=abs(a.y-1.80);
    float first=smoothstep(-16.38,-13.33,p.x);
    // The processional rails turn onto the dais with a broad opening,
    // never encircling the boss. A worn threshold is not another attack.
    float lane=first*(1.-smoothstep(9.34,9.67,p.x));
    float border=1.-smoothstep(.061,.244,axis);
    float tangent=abs(fract((p.x+1.)*.43)-.5);
    float iron=line(axis-.114,.036)+line(axis-.047,.012);
    float engrave=(1.-smoothstep(.081,.12,tangent))*line(axis-.032,.035);
    vec3 brass=vec3(.187,.126,.060)*(.29+.67*wear);
    vec3 road=mix(base,base*vec3(1.18,1.01,.982),1.-smoothstep(1.46,1.9,a.y));
    road=road*(1.-.30*border)+brass*(iron+engrave);
    base=mix(base,road,lane);
    if(a.x>5.26)return base;
    float wearline=(grain-.34)*.092+(dust-.34)*.035;
    float border8=max(max(a.x*.884,a.y),(a.x*.884+a.y)*.711)+wearline;
    float slab=1.-smoothstep(3.77,4.14,border8);
    float rim=abs(border8-3.72);
    float wear_lip=line(rim-.035,.019)+line(rim-.192,.041);
    float inlay=1.-smoothstep(.23,.365,rim);
    float mouth=(1.-smoothstep(1.54,1.88,a.y))*(1.-smoothstep(-3.46,-2.93,q.x));
    float broken=1.-smoothstep(.058,.283,abs(q.x+.46*q.y-.89));
    float split=1.-smoothstep(.06,.195,abs(q.y-.36*q.x-.44));
    float intact=(1.-mouth)*(1.-.91*max(broken,split));
    // Veins of basalt through pale mortar at the missing bronze joints.
    float fault=abs(q.x+.46*q.y-.89+.245*sin(q.y*3.26)+wearline*3.);
    float seam=line(fault,.019)*smoothstep(1.06,3.61,a.y);
    float marble=smoothstep(.21,.47,grain+.8*dust-.216);
    vec3 slab_color=mix(vec3(.182,.168,.193),vec3(.224,.196,.182),marble);
    slab_color*=.727+.47*grain+.298*dust;
    vec3 stage=mix(base,slab_color,.61*slab*(1.-mouth));
    stage*=1.-.224*inlay*intact-.266*seam;
    stage+=brass*wear_lip*(.37+wear*.57)*intact;
    return stage;
}
