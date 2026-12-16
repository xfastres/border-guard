// The Frost Road casts share Loom's cool ink, warm paper, and worn red
// cloth. Paint is indexed by the original pigment, never by a frame number.
// Only interior colour and coverage change; no expansion outside the card.
float body_density(float a, float kind) {
    // Thin loose ribbons keep an antialiased fringe. Swathes of existing
    // paint need not stay translucent just because they were minified.
    float solid=kind>1.5 && kind<2.5 ? .53 : kind>2.5 ? .65 : .69;
    return smoothstep(.125,solid,a);
}

// Centre lines on the bearer folio. These follow the same warped source
// coordinates as its paint; no new geometry or opacity behind the actor.
float fold_band(vec2 p,vec2 start,vec2 finish,float width_a,float width_b){
    vec2 segment=finish-start;
    float t=clamp(dot(p-start,segment)/dot(segment,segment),0.,1.);
    float d=length(p-(start+t*segment))-mix(width_a,width_b,t);
    return 1.-smoothstep(-3.,3.,d);
}

vec3 retinue_paint(vec3 raw,vec2 uv,vec2 source,float kind,float shoulder,float rim){
    float value=dot(raw,vec3(.25,.64,.11));
    float warm=smoothstep(.029,.134,raw.r-raw.b);
    float ember=smoothstep(.052,.205,raw.r-raw.g);
    vec3 carbon=vec3(.066,.063,.085);
    vec3 paper=vec3(.85,.827,.728);
    vec3 pigment;
    if(kind<.5){
        // Ragged: split blue-black lamellar from the ochre cape and keep
        // the mask bone-white, with a dark channel under the brow.
        vec3 plate=mix(carbon,vec3(.325,.387,.453),smoothstep(.128,.402,value));
        plate=mix(plate,vec3(.655,.706,.721),smoothstep(.35,.78,value));
        vec3 leather=mix(vec3(.257,.125,.112),vec3(.842,.541,.275),smoothstep(.165,.565,value));
        pigment=mix(plate,leather,warm);
        pigment=mix(pigment,paper,smoothstep(.53,.749,value));
        pigment=mix(raw,pigment,.68);
    }else if(kind<1.5){
        // Rime: broad bands of cold fur, then a few ivory teeth and mane
        // tips. The original eye is the only hot mark, never a red outline.
        // Read the muzzle from the two front paws, so an upturn does not
        // put a permanent white stripe across the other side of the pelt.
        vec2 lead=(heels.xy+heels.zw)*.5;
        vec2 spine=lead-(trailing.xy+trailing.zw)*.5;
        float snout=dot(source-lead,spine/max(1.,length(spine)));
        float detail=max(smoothstep(-5.,11.,snout),smoothstep(.51,.62,uv.y));
        vec3 coat=mix(carbon,vec3(.207,.255,.298),smoothstep(.109,.313,value));
        coat=mix(coat,vec3(.466,.514,.536),smoothstep(.32,.589,value));
        coat=mix(coat,paper,smoothstep(.57,.84,value)*(.22+.78*detail));
        pigment=mix(raw,coat,.68);
        pigment=mix(pigment,raw*vec3(1.13,.89,.78),ember);
    }else if(kind<2.5){
        // A single shoulder cape, elbow and pleated skirt. Use the source
        // panel seams and preserve the raw fingers, crown and hanging lamp.
        float sleeve=fold_band(source,vec2(226.,185.),vec2(291.,272.),29.,23.);
        float rear=fold_band(source,vec2(204.,239.),vec2(371.,405.),34.,52.);
        float front=fold_band(source,vec2(188.,260.),vec2(247.,430.),27.,55.);
        float mantle=fold_band(source,vec2(186.,172.),vec2(218.,294.),38.,42.);
        float seam=fold_band(source,vec2(207.,281.),vec2(352.,441.),2.,5.);
        float cuff=fold_band(source,vec2(146.,205.),vec2(159.,286.),14.,22.);
        float panel=max(max(mantle,front),max(rear,max(cuff,sleeve)));
        float light=smoothstep(.159,.431,value);
        vec3 robe=mix(carbon,vec3(.381,.308,.397),light);
        vec3 lining=mix(vec3(.298,.151,.159),vec3(.707,.397,.278),light);
        vec3 silk=mix(robe,lining,warm*.87);
        vec3 fold=mix(vec3(.229,.168,.292),vec3(.574,.466,.596),light);
        fold+=vec3(.086,.086,.104)*max(rear,sleeve);
        fold*=1.-.16*front;
        silk=mix(silk,fold,panel*.77);
        silk=mix(silk,vec3(.716,.502,.318),seam*.82);
        // A folded sleeve is warm on the lamp side and plum in shadow.
        // A broad value break, not line noise, describes the chest turning.
        float bodice=fold_band(source,vec2(184.,181.),vec2(208.,260.),32.,22.);
        float elbow=fold_band(source,vec2(148.,199.),vec2(167.,260.),16.,17.);
        float shoulder_line=fold_band(source,vec2(157.,182.),vec2(216.,156.),9.,14.);
        float chest=max(max(bodice,elbow),shoulder_line);
        float facet=source.x-.247*(source.y-174.);
        float side_light=1.-smoothstep(164.,193.,facet);
        vec3 upper=mix(vec3(.343,.255,.363),vec3(.712,.538,.484),side_light);
        upper+=vec3(.126,.127,.117)*shoulder_line;
        upper*=.807+.316*light;
        silk=mix(silk,upper,chest*.856);
        // Skin is a narrow mask, not a global highlight: separate cheek,
        // extended lamp arm and the open hand from the trailing ribbons.
        float cheek=fold_band(source,vec2(179.,103.),vec2(199.,158.),14.,10.);
        float arm=fold_band(source,vec2(63.,170.),vec2(148.,205.),9.,11.);
        float palm=fold_band(source,vec2(307.,252.),vec2(385.,261.),11.,13.);
        float skin=max(cheek,palm);
        skin=max(skin,fold_band(source,vec2(222.,166.),vec2(236.,194.),16.,11.));
        silk=mix(silk,vec3(.828,.733,.595),skin*smoothstep(.206,.467,value));
        float fore=1.-smoothstep(171.,181.,source.y-.378*(source.x-63.));
        vec3 reach=mix(vec3(.541,.362,.321),vec3(.867,.776,.636),fore);
        silk=mix(silk,reach,arm*(.748+.249*light));
        pigment=mix(raw,silk,.787);
        // The lamp tracks the leading hand, not the tattered rear fabric.
        float lamp=warm*smoothstep(.293,.58,value)*(1.-smoothstep(.19,.27,uv.x));
        pigment=mix(pigment,min(raw*vec3(1.06,1.025,.967),vec3(1.)),lamp);
    }else{
        // Cold iron supports the body. Bronze belongs to the crown, outer
        // epaulette and clasp only; no gilded noise across the mail or hem.
        vec3 iron=mix(carbon,vec3(.259,.294,.342),smoothstep(.101,.326,value));
        iron=mix(iron,vec3(.569,.579,.586),smoothstep(.302,.713,value));
        vec3 bronze=mix(vec3(.292,.198,.134),vec3(.832,.644,.381),smoothstep(.19,.595,value));
        vec3 sash=mix(vec3(.161,.072,.093),vec3(.525,.163,.156),smoothstep(.089,.438,value));
        float red=ember*(1.-smoothstep(.024,.129,raw.g-raw.b));
        float crest=1.-smoothstep(.15,.245,uv.y);
        float clasp=1.-smoothstep(.024,.049,length(uv-vec2(.326,.521)));
        float trim=1.-smoothstep(.063,.115,length((uv-vec2(.442,.268))*vec2(.92,1.14)));
        float filigree=max(max(crest,clasp),trim);
        pigment=mix(iron,bronze,warm*filigree);
        pigment=mix(pigment,sash,red);
        pigment=mix(pigment,paper,smoothstep(.619,.842,value));
        pigment=mix(raw,pigment,.775);
    }
    // As in Silk, matte colour is anchored to the paving at the bottom.
    float under=smoothstep(.59,.96,uv.y);
    pigment*=mix(vec3(1.035,1.,.966),vec3(.752,.774,.801),under)*(.948+.105*shoulder);
    return mix(pigment,carbon,rim*(1.-smoothstep(.28,.75,value)*.49));
}

// Put the identifying mark on the existing ink of a foreground actor.
// The knot centres the search; the *current* heroic canvas owns every
// painted pixel. Feet, blade light and the open torso never get a trace.
uniform vec2 hero_knot=vec2(.5,.316);
vec4 hidden_silk(vec2 p){
    if(any(lessThan(p,vec2(0.))) || any(greaterThan(p,vec2(1.))))return vec4(0.);
    if(hero_tile.z>0.)return textureLod(hero_page,hero_tile.xy+p*hero_tile.zw,0.);
    return paint_hero(hero_page,cloth_point(p,hero_motion),hero_soles);
}
vec3 edge_of_silk(vec3 ink,vec2 p,vec2 texel){
    vec2 point=p-hero_knot;
    float cap=1.-smoothstep(.67,1.,length(point/vec2(.071,.074)));
    float shoulder=1.-smoothstep(.55,1.,length((point-vec2(0.,.094))/vec2(.102,.051)));
    float head=max(cap,shoulder);
    float knot=1.-smoothstep(.062,.137,length(point));
    if(max(head,knot)<.004)return ink;
    vec4 art=hidden_silk(p);
    if(art.a<.027)return ink;
    // The ivory stroke is only on the outside, upward edge. A narrow dark
    // reverse keeps it legible against plate or hair without a glow.
    vec2 up=vec2(0.,-texel.y);
    vec2 side=vec2(point.x>=0. ? texel.x:-texel.x,0.);
    float peek=min(hidden_silk(p+up).a,hidden_silk(p+side).a);
    float inside=smoothstep(.112,.651,art.a);
    float edge=inside*(1.-smoothstep(.087,.707,peek));
    // The skin is warm too. Reject flesh-toned and dark-red pixels.
    float scarlet=(art.r-max(art.g,art.b))/max(.04,art.r);
    float ribbon=smoothstep(.347,.524,scarlet)*smoothstep(.273,.497,art.r)*inside*knot;
    vec3 matte=mix(ink,ink*vec3(.381,.411,.45),head*inside*.917);
    vec3 ivory=mix(matte,vec3(.926,.882,.746),head*edge*.914);
    return mix(ivory,vec3(.921,.289,.146),ribbon*.937);
}
